using System.Diagnostics;
using System.Windows.Threading;

namespace DeepSeekTaskbarPet;

/// <summary>通知に合わせて、キャラクターと吹き出しを動かす。</summary>
public sealed class PetController
{
    private readonly SettingsStore _store;
    private readonly SessionTracker _tracker = new();
    private readonly CharacterWindow _character = new();
    private readonly BubbleWindow _bubble = new();
    private readonly Dictionary<string, string> _lastLine = [];

    // 開始・完了・クリックの表示を終える、吹き出しを消す、作業中と入力中のセリフを言う、終わったスレッドを片づける
    private readonly DispatcherTimer _moment = new(), _bubbleOff = new(), _chatter = new();
    private readonly DispatcherTimer _cleanup = new() { Interval = TimeSpan.FromSeconds(5) };
    // 画面の構成と全画面表示の変化を見張る
    private readonly DispatcherTimer _watch = new() { Interval = TimeSpan.FromSeconds(1) };

    private Desk _desk;
    private double _dragFrom;
    private bool _clicked;
    private bool _typing;
    // 入力中になってから、まだセリフを言っていない
    private bool _typingUnspoken;
    private DateTime _typingSince;

    private Settings S => _store.Current;

    /// <summary>ほかに知らせることがなく、入力欄に送信していない文字があるか。</summary>
    private bool Typing => _typing && S.WatchesTyping && _tracker.Overall == Overall.Idle;

    /// <summary>入力中の最初のセリフを言うまでの、残りの秒数。</summary>
    private double TypingWait => S.TypingDelaySeconds - (DateTime.UtcNow - _typingSince).TotalSeconds;

    /// <summary>右クリックされたとき、キャラクターのウインドウを渡して呼ばれる。</summary>
    public event Action<IntPtr>? MenuRequested;

    public PetController(SettingsStore store)
    {
        _store = store;
        _desk = Desk.Find(S.Monitor);
        _moment.Tick += (_, _) => Settle(speak: !_clicked);
        _bubbleOff.Tick += (_, _) => { _bubbleOff.Stop(); _bubble.Dismiss(); };
        _chatter.Tick += (_, _) => Settle();
        _cleanup.Tick += (_, _) => Cleanup();
        _cleanup.Start();
        _watch.Tick += (_, _) => Watch();
        _watch.Start();

        _character.Clicked += Click;
        _character.MenuRequested += () => MenuRequested?.Invoke(_character.Handle);
        _character.DragStarted += () => _dragFrom = _character.ClampMargin(S.RightMargin, _desk);
        _character.Dragged += moved =>
        {
            S.RightMargin = _character.ClampMargin(_dragFrom - moved / _desk.Scale, _desk);
            Reposition();
        };
        _character.DragEnded += () => _store.SaveRightMargin(S.RightMargin);
        Settle();
    }

    /// <summary>表示する画面を変えて、すぐに移る。</summary>
    public void MoveToMonitor(string monitor)
    {
        _store.SaveMonitor(monitor);
        Reposition();
        UpdateSuppression();
    }

    /// <summary>言語を切り替える。承認待ちのセリフが出ていれば、新しい言語で言い直す。</summary>
    public void SetLanguage(string language)
    {
        if (_store.SetLanguage(language) && !_moment.IsEnabled) Settle(speak: false);
    }

    /// <summary>入力欄に、送信していない文字があるかどうかが変わった。</summary>
    public void SetTyping(bool typing)
    {
        _typing = _typingUnspoken = typing;
        _typingSince = DateTime.UtcNow;
        // ほかの表示が出ている間は、それが終わってから話す
        if (!_moment.IsEnabled && _tracker.Overall == Overall.Idle) Settle();
    }

    /// <summary>入力中の文字に反応させるかを切り替え、すぐに姿を合わせる。</summary>
    public void ToggleTyping()
    {
        _store.SaveTypingEnabled(!S.TypingEnabled);
        if (!_moment.IsEnabled && _tracker.Overall == Overall.Idle) Settle(speak: false);
    }

    /// <summary>入力中の表示を試す。</summary>
    public void TryTyping()
    {
        _store.Refresh();
        Moment("typing", null, S.TypingBubbleSeconds, S.TypingPeek);
    }

    private void Click()
    {
        _store.Refresh();
        var hidden = !_moment.IsEnabled && _tracker.Overall == Overall.Idle && !Typing;
        // 出てくるときは半分か全身のどちらか。出ている間は、引っ込むまで同じ割合のままにする
        var visible = !hidden ? _character.Shown : Random.Shared.Next(2) == 0 ? S.TypingPeek : 1;
        Moment(hidden ? "clickHidden" : "clickShown", _tracker.Current, S.ClickSeconds, visible);
        _clicked = true;
    }

    private void Reposition()
    {
        _desk = Desk.Find(S.Monitor);
        _character.PlaceAt(_desk, S);
        if (_bubble.IsVisible) _bubble.PointAt(_character.CenterOn(_desk, S), BubbleBottom(_character.Shown), _desk);
    }

    private double BubbleBottom(double visible) => _desk.Bottom - S.Height * visible * _desk.Scale;

    private void Watch()
    {
        var before = S;
        _store.Refresh();
        // 設定が書き換えられたら、話している途中でなければすぐに反映する
        if (S != before && !_moment.IsEnabled && _tracker.Overall != Overall.Permission) Settle(speak: false);
        if (Desk.Find(S.Monitor) != _desk) Reposition();
        UpdateSuppression();
    }

    /// <summary>全画面表示の間は、待機中・入力中・作業中の姿を隠す。開始・承認待ち・完了は知らせる。</summary>
    private void UpdateSuppression()
    {
        var quiet = !_moment.IsEnabled && _tracker.Overall != Overall.Permission;
        var suppressed = quiet && Native.IsFullScreen(Desk.FindScreen(S.Monitor));
        _character.Suppress(suppressed);
        _bubble.Suppress(suppressed);
    }

    public void Handle(HookEvent e)
    {
        _store.Refresh();
        // 完了と中断ではスレッドの記録が消えるので、先に取り出しておく
        var subject = _tracker.Describe(e);
        switch (_tracker.Apply(e, DateTime.UtcNow))
        {
            case Cue.Start: Moment("start", subject, S.StartSeconds); break;
            case Cue.Done: Moment("done", subject, S.DoneSeconds); break;
            case Cue.Interrupted: Moment("interrupted", subject, S.StartSeconds); break;
            case Cue.Permission: Settle(); break;
            case Cue.Resume when !_moment.IsEnabled: Settle(); break;
        }
    }

    /// <summary>姿を出してセリフを言い、決めた秒数がたったら今の状態に戻る。</summary>
    private void Moment(string kind, Subject? subject, double seconds, double visible = 1)
    {
        _clicked = false;
        _chatter.Stop();
        Present(kind, subject, visible, null);
        Restart(_moment, seconds);
        UpdateSuppression();
    }

    /// <summary>いまの状態に合った姿に落ち着く。</summary>
    /// <param name="speak">作業中と入力中のセリフをすぐに言うか</param>
    private void Settle(bool speak = true)
    {
        _moment.Stop();
        _chatter.Stop();
        _store.Refresh();
        switch (_tracker.Overall)
        {
            case Overall.Permission:
                Present("permission", _tracker.Current, 1, null);
                break;
            case Overall.Working:
                if (speak) Present("working", _tracker.Current, 1, S.WorkingBubbleSeconds);
                else Rest(1);
                Restart(_chatter, S.WorkingIntervalSeconds);
                break;
            case Overall.Idle when Typing && _typingUnspoken && TypingWait is > 0 and var wait:
                // 顔だけを先に出し、決めた秒数がたったら話す
                Rest(S.TypingPeek);
                Restart(_chatter, wait);
                break;
            case Overall.Idle when Typing:
                if (speak || _typingUnspoken)
                {
                    Present("typing", null, S.TypingPeek, S.TypingBubbleSeconds);
                    _typingUnspoken = false;
                }
                else Rest(S.TypingPeek);
                Restart(_chatter, S.TypingIntervalSeconds);
                break;
            default:
                Rest(S.IdlePeek);
                break;
        }
        UpdateSuppression();
    }

    /// <summary>黙って、決めた割合だけ姿を見せる。</summary>
    private void Rest(double visible)
    {
        _bubbleOff.Stop();
        _bubble.Dismiss();
        _desk = Desk.Find(S.Monitor);
        _character.MoveTo(visible, _desk, S);
    }

    private void Present(string kind, Subject? subject, double visible, double? bubbleSeconds)
    {
        _desk = Desk.Find(S.Monitor);
        // 隠れていたときは、顔が出てから話し始める
        var delay = TimeSpan.FromMilliseconds(_character.Shown > S.IdlePeek ? 100 : 300);
        _character.MoveTo(visible, _desk, S);
        _bubbleOff.Stop();

        if (Pick(kind, subject) is { } line)
        {
            _bubble.Say(line, Texts.For(S.Language).BubbleFont, _character.CenterOn(_desk, S), BubbleBottom(visible), _desk, delay);
            if (bubbleSeconds is { } seconds) Restart(_bubbleOff, seconds);
        }
        else
        {
            _bubble.Dismiss();
        }
    }

    /// <summary>セリフを 1 つ選ぶ。同じものは続けて出さない。</summary>
    private string? Pick(string kind, Subject? subject)
    {
        if (!S.Lines.TryGetValue(kind, out var lines) || lines is null) return null;
        // タイトルがまだないときは、タイトルを入れるセリフを選ばない
        var title = subject is { } about && lines.Any(l => l?.Contains("{title}") == true)
            ? Titles.Shorten(about.Title ?? Titles.FindCodex(about.SessionId))
            : null;
        var choices = lines.Where(l => !string.IsNullOrWhiteSpace(l) && (title != null || !l.Contains("{title}"))).ToArray();
        if (choices.Length > 1) choices = choices.Where(l => l != _lastLine.GetValueOrDefault(kind)).ToArray();
        if (choices.Length == 0) return null;
        var line = choices[Random.Shared.Next(choices.Length)];
        _lastLine[kind] = line;
        return line.Replace("{title}", title);
    }

    /// <summary>完了の通知が来ないまま送り元のアプリが終わったときに、出たままになるのを防ぐ。</summary>
    private void Cleanup()
    {
        if (_tracker.Overall == Overall.Idle) return;
        var changed = _tracker.RemoveStale(DateTime.UtcNow, TimeSpan.FromMinutes(S.StaleMinutes));
        changed |= _tracker.RemoveDead(IsRunning);
        if (changed && !_moment.IsEnabled) Settle();
    }

    /// <summary>送り元が動いているか。プロセス番号が分からないのは Codex なので、codex.exe があるかで判断する。</summary>
    private static bool IsRunning(int? processId)
    {
        if (processId is { } id)
        {
            try
            {
                using var process = Process.GetProcessById(id);
                return true;
            }
            catch (ArgumentException) { return false; }
        }
        var running = Process.GetProcessesByName("codex");
        foreach (var p in running) p.Dispose();
        return running.Length > 0;
    }

    private static void Restart(DispatcherTimer timer, double seconds)
    {
        timer.Stop();
        timer.Interval = TimeSpan.FromSeconds(seconds);
        timer.Start();
    }
}
