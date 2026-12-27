namespace DeepSeekTaskbarPet;

/// <summary>メニューとメッセージの文。セリフは設定ファイルにある。</summary>
public sealed record Texts
{
    /// <summary>どの言語を表示していても見つけられるよう、両方の言語で書く。</summary>
    public const string LanguageMenu = "言語 / 语言";

    /// <summary>選べる言語と、メニューに出す名前。</summary>
    public static readonly (string Code, string Name)[] Languages = [("ja", "日本語"), ("cn", "简体中文")];

    public required string Test { get; init; }
    public required string TestTyping { get; init; }
    public required string TestStart { get; init; }
    public required string TestPermission { get; init; }
    public required string TestDone { get; init; }
    public required string SampleTitle { get; init; }
    public required string ReactToTyping { get; init; }
    public required string MoveDisplay { get; init; }
    /// <summary>{0} は番号、{1} は幅、{2} は高さ</summary>
    public required string Display { get; init; }
    public required string PrimaryDisplay { get; init; }
    public required string EditSettings { get; init; }
    public required string Exit { get; init; }
    public required string SettingsFailedTitle { get; init; }
    public required string SettingsFailed { get; init; }
    /// <summary>{0} はポート番号</summary>
    public required string PortInUse { get; init; }
    /// <summary>吹き出しのフォント</summary>
    public required string BubbleFont { get; init; }

    private static readonly Texts Japanese = new()
    {
        Test = "表示を試す",
        TestTyping = "入力中",
        TestStart = "開始（続けて作業中）",
        TestPermission = "承認待ち",
        TestDone = "完了",
        SampleTitle = "タイトルの例",
        ReactToTyping = "入力中の文字に反応させる",
        MoveDisplay = "ディスプレイ移動",
        Display = "ディスプレイ {0}（{1}×{2}）",
        PrimaryDisplay = "ディスプレイ {0}（{1}×{2}、メイン）",
        EditSettings = "設定とセリフを編集",
        Exit = "終了",
        SettingsFailedTitle = "設定を読み込めません",
        SettingsFailed = "前の設定のまま動きます。",
        PortInUse = "ポート {0} で待ち受けできません。settings.json の port を空いている番号に変えて、install-hooks.ps1 と install-dsh.ps1 を実行し直してください。",
        BubbleFont = "Yu Gothic UI, Meiryo UI",
    };

    private static readonly Texts Chinese = new()
    {
        Test = "预览效果",
        TestTyping = "输入中",
        TestStart = "开始（随后进入工作中）",
        TestPermission = "等待批准",
        TestDone = "完成",
        SampleTitle = "标题示例",
        ReactToTyping = "对输入中的文字作出反应",
        MoveDisplay = "移动到显示器",
        Display = "显示器 {0}（{1}×{2}）",
        PrimaryDisplay = "显示器 {0}（{1}×{2}，主显示器）",
        EditSettings = "编辑设置和台词",
        Exit = "退出",
        SettingsFailedTitle = "无法读取设置",
        SettingsFailed = "将继续使用之前的设置。",
        PortInUse = "无法监听端口 {0}。请将 settings.json 中的 port 改为未被占用的端口，然后重新运行 install-hooks.ps1 和 install-dsh.ps1。",
        BubbleFont = "Microsoft YaHei UI, Yu Gothic UI",
    };

    public static Texts For(string language) => language == "cn" ? Chinese : Japanese;
}
