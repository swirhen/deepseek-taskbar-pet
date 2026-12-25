using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace DeepSeekTaskbarPet;

/// <summary>セリフに入れるスレッドのタイトルを用意する。</summary>
public static class Titles
{
    /// <summary>吹き出しが大きくなりすぎないよう、これより長いタイトルは省略する。</summary>
    private const int MaxLength = 20;

    private static readonly string CodexIndex = Path.Combine(
        Environment.GetEnvironmentVariable("CODEX_HOME") is { Length: > 0 } home
            ? home
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".codex"),
        "session_index.jsonl");

    /// <summary>Codex のフックはタイトルを知らせないので、Codex が書いている一覧から探す。なければ null。</summary>
    public static string? FindCodex(string sessionId)
    {
        if (sessionId == "") return null;
        string? title = null;
        try
        {
            // Codex が書き込んでいる途中でも読めるように開く
            using var stream = new FileStream(CodexIndex, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream);
            while (reader.ReadLine() is { } line)
            {
                // タイトルが変わると行が足されるので、最後のものを使う
                if (line.Contains(sessionId)) title = ReadTitle(line, sessionId) ?? title;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return title;
    }

    private static string? ReadTitle(string line, string sessionId)
    {
        try
        {
            using var json = JsonDocument.Parse(line);
            var root = json.RootElement;
            return root.GetProperty("id").GetString() == sessionId ? root.GetProperty("thread_name").GetString() : null;
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException) { return null; }
    }

    /// <summary>改行を空白に変え、長ければ省略する。中身がなければ null。</summary>
    public static string? Shorten(string? title)
    {
        var text = Regex.Replace(title ?? "", @"\s+", " ").Trim();
        if (text == "") return null;
        var info = new StringInfo(text);
        return info.LengthInTextElements <= MaxLength ? text : info.SubstringByTextElements(0, MaxLength - 1).TrimEnd() + "…";
    }
}
