/**
 * DeepSeek Harness の作業の様子を、タスクバーのペットに知らせるプラグイン。
 * 送るのは通知の種類・セッションの番号とタイトル・プロセスの番号だけ。タイトルには依頼文の一部が入ることがある。
 */
import http from 'node:http'

export const name = 'deepseek-taskbar-pet'

const TIMEOUT_MS = 1000
/** 承認がすぐ自動で決まったときに、承認待ちの表示がちらつくのを防ぐ */
const WAIT_DELAY_MS = 500
const HEARTBEAT_MS = 60_000

export function apply(ctx, config) {
  const port = config?.port ?? 47831
  /** 子エージェントのセッション → 親のセッション */
  const parents = new Map()
  /** セッション → 続いている待ちと、表示を遅らせているタイマー */
  const waits = new Map()
  const lastHeartbeat = new Map()
  // プロキシの設定に影響されないよう、専用の接続を使う
  const agent = new http.Agent()
  let queue = Promise.resolve()

  const post = body => new Promise((resolve) => {
    const request = http.request({
      host: '127.0.0.1', port, path: '/hook', method: 'POST', agent, timeout: TIMEOUT_MS,
      headers: { 'content-type': 'application/json', 'content-length': Buffer.byteLength(body) },
    }, (response) => {
      response.resume()
      response.on('close', resolve)
    })
    request.on('timeout', () => request.destroy())
    // ペットが動いていなくても、dsh の動作には影響させない
    request.on('error', () => resolve())
    request.end(body)
  })

  const titleOf = (session) => {
    try {
      return ctx.get('sessionTitle')?.get(session)?.title
    } catch {
      return undefined
    }
  }

  /** 順番が入れ替わらないよう、1 つずつ送る */
  const send = (event, session, root) => {
    const body = JSON.stringify({
      hook_event_name: event, pid: process.pid, session_id: root,
      // 子エージェントのタイトルは送らない。ペットは親のタイトルを覚えている
      title: session.id === root ? titleOf(session) : undefined,
    })
    queue = queue.then(() => post(body))
  }

  /** 子エージェントなら、おおもとのセッションの番号を返す */
  const rootOf = (session) => {
    if (session.header.origin === 'subagent' && session.header.parentSession) {
      parents.set(session.id, session.header.parentSession)
    }
    let id = session.id
    while (parents.has(id)) id = parents.get(id)
    return id
  }

  ctx.on('session/event', (session, event) => {
    const root = rootOf(session)
    if (event.type === 'tool/result') {
      const now = Date.now()
      if (now - (lastHeartbeat.get(root) ?? 0) < HEARTBEAT_MS) return
      lastHeartbeat.set(root, now)
      send('Heartbeat', session, root)
      return
    }
    // 子エージェントの開始と終了は、親の作業の一部なので知らせない
    if (root !== session.id) return
    if (event.type === 'session/title') {
      // タイトルは開始の後に付くので、付いたらすぐに知らせる
      send('Heartbeat', session, root)
    } else if (event.type === 'turn/start') {
      send('UserPromptSubmit', session, root)
    } else if (event.type === 'turn/end') {
      lastHeartbeat.delete(root)
      const kind = event.data.reason.kind
      // interrupted と forked は、前回の続きを開いたときに後から書き足される印
      if (kind === 'interrupted' || kind === 'forked') return
      send(kind === 'aborted' || kind === 'error' ? 'Interrupt' : 'Stop', session, root)
    }
  })

  ctx.on('session/disposed', (session) => {
    parents.delete(session.id)
    lastHeartbeat.delete(session.id)
  })

  /** 承認や質問への回答を待つ間だけ、承認待ちとして知らせる。回答そのものには関わらない */
  const watchWait = async (request, next) => {
    const session = request.agent?.session
    if (!session) return next()
    const root = rootOf(session)
    const id = Symbol('wait')
    const wait = waits.get(root) ?? { ids: new Set(), shown: false, timer: undefined }
    if (wait.ids.size === 0) {
      waits.set(root, wait)
      wait.timer = setTimeout(() => {
        wait.shown = true
        send('PermissionRequest', session, root)
      }, WAIT_DELAY_MS)
    }
    wait.ids.add(id)

    const finish = () => {
      if (!wait.ids.delete(id) || wait.ids.size > 0) return
      clearTimeout(wait.timer)
      waits.delete(root)
      if (wait.shown) send('PermissionResolved', session, root)
    }
    // 中断されると、回答が来ないまま待ちが終わる
    request.signal?.addEventListener('abort', finish, { once: true })
    try {
      return await next()
    } finally {
      request.signal?.removeEventListener('abort', finish)
      finish()
    }
  }
  // 回答する側より先に呼ばれるよう、先頭に入れる
  ctx.on('approval/request', watchWait, { prepend: true })
  ctx.on('user-questions/request', watchWait, { prepend: true })

  // 終了するときは、送りかけの通知を送り終える
  ctx.effect(() => async () => {
    for (const { timer } of waits.values()) clearTimeout(timer)
    await queue
    agent.destroy()
  })
}
