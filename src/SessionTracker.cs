using System.Text.Json;

namespace DeepSeekTaskbarPet;

/// <summary>Codex のフックと DeepSeek Harness のプラグインから届いた通知のうち、使う項目だけを取り出したもの。</summary>
/// <param name="ProcessId">送り元のプロセス番号。Codex のフックからは分からないので null</param>
/// <param name="Title">スレッドのタイトル。Codex のフックからは分からないので null</param>
public sealed record HookEvent(string Name, string SessionId, string? ToolName, int? ProcessId = null, string? Title = null)
{
    public static HookEvent? Parse(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object) return null;
        string? Get(string key) =>
            root.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

        if (Get("hook_event_name") is not { Length: > 0 } name) return null;
        int? pid = root.TryGetProperty("pid", out var p) && p.ValueKind == JsonValueKind.Number && p.TryGetInt32(out var n) ? n : null;
        return new HookEvent(name, Get("session_id") ?? "", Get("tool_name"), pid, Get("title"));
    }
}

/// <summary>通知を受けてペットがとる反応。</summary>
public enum Cue { None, Start, Permission, Resume, Done, Interrupted }

/// <summary>すべてのスレッドをまとめた状態。</summary>
public enum Overall { Idle, Working, Permission }

/// <summary>セリフの対象になるスレッド。</summary>
/// <param name="Title">通知で届いたタイトル。届いていなければ null</param>
public readonly record struct Subject(string SessionId, string? Title);

/// <summary>スレッドごとの状態を持つ。</summary>
public sealed class SessionTracker
{
    private sealed class Session
    {
        public required int? ProcessId;
        public required string? Title;
        public bool WaitingPermission;
        public string? PendingTool;
        public DateTime LastSeen;
    }

    private readonly Dictionary<string, Session> _sessions = [];

    public Cue Apply(HookEvent e, DateTime now)
    {
        var key = e.SessionId;
        var title = Describe(e).Title;
        switch (e.Name)
        {
            case "UserPromptSubmit":
                _sessions[key] = new Session { ProcessId = e.ProcessId, Title = title, LastSeen = now };
                return Cue.Start;

            case "PermissionRequest":
                _sessions[key] = new Session
                {
                    ProcessId = e.ProcessId, Title = title, LastSeen = now,
                    WaitingPermission = true, PendingTool = e.ToolName,
                };
                return Cue.Permission;

            case "PostToolUse":
                // 非同期のフックなので Stop より後に届くことがある。知らないスレッドは作業中に戻さない
                if (!_sessions.TryGetValue(key, out var s)) return Cue.None;
                s.LastSeen = now;
                if (!s.WaitingPermission || s.PendingTool != e.ToolName) return Cue.None;
                s.WaitingPermission = false;
                return Cue.Resume;

            // ここから 2 つは DeepSeek Harness だけが送る
            case "PermissionResolved":
                if (!_sessions.TryGetValue(key, out var r) || !r.WaitingPermission) return Cue.None;
                r.LastSeen = now;
                r.WaitingPermission = false;
                return Cue.Resume;

            case "Heartbeat":
                if (!_sessions.TryGetValue(key, out var h)) return Cue.None;
                h.LastSeen = now;
                h.Title = title;
                return Cue.None;

            case "Stop":
                _sessions.Remove(key);
                return Cue.Done;

            case "Interrupt":
                _sessions.Remove(key);
                return Cue.Interrupted;

            default:
                return Cue.None;
        }
    }

    public Overall Overall =>
        _sessions.Values.Any(s => s.WaitingPermission) ? Overall.Permission
        : _sessions.Count > 0 ? Overall.Working
        : Overall.Idle;

    /// <summary>通知のスレッド。タイトルが付いていない通知なら、前に届いたものを使う。</summary>
    public Subject Describe(HookEvent e) =>
        new(e.SessionId, e.Title ?? _sessions.GetValueOrDefault(e.SessionId)?.Title);

    /// <summary>まとめた状態のもとになっているスレッド。承認待ちを優先し、その中で最後に通知が来たものを選ぶ。</summary>
    public Subject? Current =>
        _sessions.OrderByDescending(p => p.Value.WaitingPermission).ThenByDescending(p => p.Value.LastSeen)
            .Select(p => (Subject?)new Subject(p.Key, p.Value.Title)).FirstOrDefault();

    /// <summary>通知が途絶えたスレッドを取り除く。取り除いたら true。</summary>
    public bool RemoveStale(DateTime now, TimeSpan limit)
    {
        var stale = _sessions.Where(p => now - p.Value.LastSeen > limit).Select(p => p.Key).ToList();
        stale.ForEach(k => _sessions.Remove(k));
        return stale.Count > 0;
    }

    /// <summary>送り元のプロセスが終わったスレッドを取り除く。取り除いたら true。</summary>
    /// <param name="alive">プロセス番号（分からなければ null）を受け取り、動いていれば true を返す</param>
    public bool RemoveDead(Func<int?, bool> alive)
    {
        var dead = _sessions.GroupBy(p => p.Value.ProcessId).Where(g => !alive(g.Key))
            .SelectMany(g => g).Select(p => p.Key).ToList();
        dead.ForEach(k => _sessions.Remove(k));
        return dead.Count > 0;
    }
}
