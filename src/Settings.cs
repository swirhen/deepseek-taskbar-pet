using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace DeepSeekTaskbarPet;

/// <summary>settings.json の内容。</summary>
public sealed class Settings
{
    public string Language { get; set; } = "ja";
    public int Port { get; set; } = 47831;
    public double Height { get; set; } = 220;
    public double RightMargin { get; set; } = 400;
    public string Monitor { get; set; } = "primary";
    public double IdlePeek { get; set; } = 0.19;
    public double StartSeconds { get; set; } = 4;
    public double DoneSeconds { get; set; } = 7;
    public double ClickSeconds { get; set; } = 5;
    public double WorkingIntervalSeconds { get; set; } = 45;
    public double WorkingBubbleSeconds { get; set; } = 6;
    /// <summary>入力中の文字に反応させるか。</summary>
    public bool TypingEnabled { get; set; } = true;
    /// <summary>入力中になってから、最初のセリフを言うまでの秒数。</summary>
    public double TypingDelaySeconds { get; set; } = 6;
    /// <summary>入力中のセリフを言う間隔。0 なら反応させない。</summary>
    public double TypingIntervalSeconds { get; set; } = 30;
    public double TypingBubbleSeconds { get; set; } = 6;
    public double TypingPeek { get; set; } = 0.72;
    public double StaleMinutes { get; set; } = 60;
    public Dictionary<string, string[]> Lines { get; set; } = [];

    /// <summary>入力中かどうかを調べるか。</summary>
    public bool WatchesTyping => TypingEnabled && TypingIntervalSeconds > 0;

    /// <summary>おかしな値で動かなくならないよう、範囲に収める。</summary>
    public void Normalize()
    {
        if (!Texts.Languages.Any(l => l.Code == Language)) Language = "ja";
        Height = Math.Clamp(Height, 60, 1000);
        RightMargin = Math.Max(0, RightMargin);
        IdlePeek = Math.Clamp(IdlePeek, 0, 1);
        StartSeconds = Math.Clamp(StartSeconds, 0.5, 600);
        DoneSeconds = Math.Clamp(DoneSeconds, 0.5, 600);
        ClickSeconds = Math.Clamp(ClickSeconds, 0.5, 600);
        WorkingIntervalSeconds = Math.Clamp(WorkingIntervalSeconds, 2, 86400);
        WorkingBubbleSeconds = Math.Clamp(WorkingBubbleSeconds, 0.5, 86400);
        TypingDelaySeconds = Math.Clamp(TypingDelaySeconds, 0, 86400);
        TypingIntervalSeconds = TypingIntervalSeconds <= 0 ? 0 : Math.Clamp(TypingIntervalSeconds, 2, 86400);
        TypingBubbleSeconds = Math.Clamp(TypingBubbleSeconds, 0.5, 86400);
        TypingPeek = Math.Clamp(TypingPeek, 0, 1);
        StaleMinutes = Math.Clamp(StaleMinutes, 1, 1440);
        Lines ??= [];
    }
}

/// <summary>
/// アプリの 1 つ上のフォルダにある settings.json を読む。書き換えられていたら読み直す。
/// 同じフォルダの settings.json_ja と settings.json_cn は、言語を切り替えるときに入れ替える控え。
/// </summary>
public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    /// <summary>言語を切り替えても変えない項目。</summary>
    private static readonly string[] SharedKeys =
    [
        "port", "height", "rightMargin", "monitor", "idlePeek", "startSeconds", "doneSeconds", "clickSeconds",
        "workingIntervalSeconds", "workingBubbleSeconds", "typingEnabled", "typingDelaySeconds", "typingIntervalSeconds",
        "typingBubbleSeconds", "typingPeek", "staleMinutes",
    ];

    private static readonly string Home = Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory))!;

    private DateTime _readAt;

    public static string FilePath { get; } = Path.Combine(Home, "settings.json");

    public Settings Current { get; private set; } = new();

    /// <summary>読み込みに失敗したとき、理由を渡して呼ばれる。</summary>
    public event Action<string>? Failed;

    /// <summary>言語が変わったときに呼ばれる。</summary>
    public event Action? LanguageChanged;

    public SettingsStore()
    {
        if (File.Exists(FilePath)) return;
        File.Copy(FindSaved(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "zh" ? "cn" : "ja"), FilePath);
    }

    private static string SavedPath(string language) => Path.Combine(Home, "settings.json_" + language);

    /// <summary>アプリに入っている、書き換えられていない設定。</summary>
    private static string BuiltInPath(string language) => Path.Combine(AppContext.BaseDirectory, "settings.json_" + language);

    private static string FindSaved(string language) =>
        File.Exists(SavedPath(language)) ? SavedPath(language) : BuiltInPath(language);

    /// <summary>
    /// 言語を切り替える。いまの設定を控えに残してから、切り替え先の控えを settings.json にする。
    /// 位置や秒数は引き継ぐ。切り替えられなければ false。
    /// </summary>
    public bool SetLanguage(string language)
    {
        if (!Texts.Languages.Any(l => l.Code == language)) return false;
        _readAt = default;
        // 書き間違いのある設定を控えに残すと、次に戻したときに読めなくなる
        if (!Refresh()) return false;
        if (language == Current.Language) return true;
        try
        {
            var now = File.ReadAllText(FilePath);
            var next = File.ReadAllText(FindSaved(language));
            foreach (var key in SharedKeys)
            {
                if (ValuePattern(key).Match(now) is { Success: true } value) next = Replace(next, key, value.Groups[2].Value);
            }
            next = Replace(next, "language", JsonSerializer.Serialize(language));
            File.WriteAllText(SavedPath(Current.Language), now);
            File.WriteAllText(FilePath, next);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Failed?.Invoke(e.Message);
            return false;
        }
        return Refresh();
    }

    private static Settings Read(string path)
    {
        var settings = JsonSerializer.Deserialize<Settings>(File.ReadAllText(path), Options) ?? new Settings();
        settings.Normalize();
        return settings;
    }

    /// <returns>いまのファイルを読めていれば true</returns>
    public bool Refresh()
    {
        try
        {
            var written = File.GetLastWriteTimeUtc(FilePath);
            if (written == _readAt) return true;
            _readAt = written;
            var loaded = Read(FilePath);
            // あとから増えた場面が設定ファイルになければ、既定のセリフで補う
            foreach (var (kind, lines) in Read(BuiltInPath(loaded.Language)).Lines) loaded.Lines.TryAdd(kind, lines);
            var changed = loaded.Language != Current.Language;
            Current = loaded;
            if (changed) LanguageChanged?.Invoke();
            return true;
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            // 直前まで使えていた設定のまま動かし続ける
            Failed?.Invoke(e.Message);
            return false;
        }
    }

    public void SaveMonitor(string monitor)
    {
        Current.Monitor = monitor;
        Save("monitor", JsonSerializer.Serialize(monitor));
    }

    public void SaveTypingEnabled(bool enabled)
    {
        Current.TypingEnabled = enabled;
        Save("typingEnabled", JsonSerializer.Serialize(enabled));
    }

    public void SaveRightMargin(double margin)
    {
        Current.RightMargin = Math.Round(margin);
        Save("rightMargin", Current.RightMargin.ToString("0", CultureInfo.InvariantCulture));
    }

    /// <summary>コメントを残したまま、1 つの項目の値だけを書き換える。</summary>
    private void Save(string key, string json)
    {
        try
        {
            File.WriteAllText(FilePath, Replace(File.ReadAllText(FilePath), key, json));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Failed?.Invoke(e.Message);
            return;
        }
        Refresh();
    }

    /// <summary>項目の行。1 つ目のグループが値の前まで、2 つ目が値。</summary>
    private static Regex ValuePattern(string key) =>
        new("^(\\s*\"" + key + "\"\\s*:\\s*)(\"(?:[^\"\\\\]|\\\\.)*\"|[^\\s,}]+)", RegexOptions.Multiline);

    private static string Replace(string text, string key, string json)
    {
        var pattern = ValuePattern(key);
        return pattern.IsMatch(text)
            ? pattern.Replace(text, m => m.Groups[1].Value + json, 1)
            : new Regex("\\{").Replace(text, _ => "{\n  \"" + key + "\": " + json + ",", 1);
    }
}
