using System.Runtime.InteropServices;
using System.Windows.Automation;

namespace DeepSeekTaskbarPet;

/// <summary>
/// Codex と DeepSeek Harness のアプリの入力欄に、送信していない文字があるかを見張る。どちらにも入力中を知らせる
/// 仕組みがないため、Windows の UI Automation で調べる。文字があるかを決めるために先頭の数文字だけを受け取り、どこにも残さない。
/// </summary>
public sealed class ComposerWatcher
{
    private const int IntervalMilliseconds = 1000, RescanEvery = 3, PeekLength = 8;

    private static readonly Condition Edits = new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Edit);

    /// <summary>アプリの実行ファイルのパスに含まれる文字列と、入力欄の見分け方。</summary>
    private static readonly (string Path, Func<AutomationElement, bool> IsComposer)[] Apps =
    [
        // カーソルが入っている間は、クラス名の後ろに別の名前が付く
        (@"\OpenAI.Codex_", e => e.Current.ClassName.Split(' ').Contains("ProseMirror")),
        // クラス名の前半はビルドで付く記号。設定画面などの入力欄も同じ名前だが、中に段落があるのは会話の入力欄だけ
        (@"\DeepSeek Harness.exe", e => e.Current.ClassName.Split(' ').Any(name => name.EndsWith("_input"))
            && TreeWalker.RawViewWalker.GetFirstChild(e)?.Current.ControlType == ControlType.Group),
    ];

    private readonly Func<bool> _enabled;
    private readonly Action<bool> _changed;
    private List<AutomationElement> _composers = [];
    private int _untilRescan;

    /// <param name="enabled">調べるかどうか。false の間はアプリに触れない</param>
    /// <param name="changed">文字があるかどうかが変わったときに、別のスレッドで呼ばれる</param>
    public ComposerWatcher(Func<bool> enabled, Action<bool> changed)
    {
        _enabled = enabled;
        _changed = changed;
        // アプリの応答が遅いときに、ペットの動きを止めないよう別のスレッドで調べる
        new Thread(Run) { IsBackground = true, Name = nameof(ComposerWatcher) }.Start();
    }

    private void Run()
    {
        var reported = false;
        var empties = 0;
        while (true)
        {
            Thread.Sleep(IntervalMilliseconds);
            var typed = _enabled() && HasText();
            empties = typed ? 0 : empties + 1;
            // 送信してから開始の通知が届くまでの間に引っ込まないよう、2 回続けて空のときに終わったとみなす
            var now = typed || (reported && empties < 2);
            if (now == reported) continue;
            reported = now;
            _changed(now);
        }
    }

    private bool HasText()
    {
        if (_composers.Count == 0 || _untilRescan-- <= 0)
        {
            _composers = Apps.SelectMany(app => Native.FindWindows("Chrome_WidgetWin_1", app.Path)
                .SelectMany(window => Try(() => Find(window, app.IsComposer), []))).ToList();
            _untilRescan = RescanEvery;
        }
        return _composers.Any(composer => Try(() => HasText(composer), false));
    }

    /// <summary>画面が切り替わって入力欄がなくなっていたら、代わりの値を返し、次の回に探し直す。</summary>
    private T Try<T>(Func<T> read, T fallback)
    {
        try
        {
            return read();
        }
        catch (Exception e) when (e is ElementNotAvailableException or InvalidOperationException or COMException or TimeoutException or ArgumentException)
        {
            _untilRescan = 0;
            return fallback;
        }
    }

    private static List<AutomationElement> Find(IntPtr window, Func<AutomationElement, bool> isComposer) =>
        AutomationElement.FromHandle(window).FindAll(TreeScope.Descendants, Edits).Cast<AutomationElement>().Where(isComposer).ToList();

    /// <summary>空の入力欄には、改行だけが入っている。</summary>
    private static bool HasText(AutomationElement composer) =>
        composer.TryGetCurrentPattern(TextPattern.Pattern, out var pattern)
        && !string.IsNullOrWhiteSpace(((TextPattern)pattern).DocumentRange.GetText(PeekLength));
}
