using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Forms = System.Windows.Forms;

namespace DeepSeekTaskbarPet;

/// <summary>表示先の画面。座標は実ピクセル。</summary>
public sealed record Desk(int Left, int Top, int Right, int Bottom, double Scale)
{
    /// <summary>設定された画面。つながっていなければメインの画面。</summary>
    public static Forms.Screen FindScreen(string monitor) =>
        Forms.Screen.AllScreens.FirstOrDefault(s => s.DeviceName == monitor)
        ?? Forms.Screen.PrimaryScreen ?? Forms.Screen.AllScreens[0];

    public static Desk Find(string monitor)
    {
        var screen = FindScreen(monitor);
        var a = screen.WorkingArea;
        var handle = Native.MonitorFromPoint(new Native.Point { X = a.Left + a.Width / 2, Y = a.Top + a.Height / 2 }, 2);
        var scale = Native.GetDpiForMonitor(handle, 0, out var dpi, out _) == 0 ? dpi / 96.0 : 1.0;
        return new Desk(a.Left, a.Top, a.Right, a.Bottom, scale);
    }
}

internal static class Native
{
    private const int ExStyle = -20, Style = -16;
    private const long Caption = 0xC00000;
    private const long Transparent = 0x20, ToolWindow = 0x80, NoActivate = 0x08000000;
    private const uint NoSize = 0x1, NoActivateFlag = 0x10, QueryLimitedInformation = 0x1000;
    private static readonly IntPtr TopMost = new(-1);

    [StructLayout(LayoutKind.Sequential)]
    internal struct Point { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { public int Left, Top, Right, Bottom; }

    /// <summary>フォーカスを奪わず、Alt+Tab にも出ないウインドウにする。</summary>
    /// <param name="clickThrough">クリックをすべて後ろに通すか</param>
    public static void MakeGhost(Window window, bool clickThrough)
    {
        var handle = new WindowInteropHelper(window).EnsureHandle();
        var style = GetWindowLongPtr(handle, ExStyle).ToInt64();
        SetWindowLongPtr(handle, ExStyle, new IntPtr(style | ToolWindow | NoActivate | (clickThrough ? Transparent : 0)));
    }

    /// <summary>左上を実ピクセルで指定して最前面に置く。</summary>
    public static void Place(Window window, double x, double y)
    {
        var handle = new WindowInteropHelper(window).EnsureHandle();
        // 拡大率の違う画面へ移ると大きさが変わって位置がずれるため、2 回置く
        for (var i = 0; i < 2; i++)
            SetWindowPos(handle, TopMost, (int)Math.Round(x), (int)Math.Round(y), 0, 0, NoSize | NoActivateFlag);
    }

    /// <summary>その画面で、動画やゲームなどが全画面で表示されているか。</summary>
    public static bool IsFullScreen(Forms.Screen screen)
    {
        var window = GetForegroundWindow();
        if (window == IntPtr.Zero || window == GetShellWindow() || !GetWindowRect(window, out var r)) return false;
        var b = screen.Bounds;
        if (r.Left > b.Left || r.Top > b.Top || r.Right < b.Right || r.Bottom < b.Bottom) return false;
        // 最大化しただけのウインドウには枠がある。デスクトップ自体も画面いっぱいなので除く
        if ((GetWindowLongPtr(window, Style).ToInt64() & Caption) == Caption) return false;
        var name = new System.Text.StringBuilder(64);
        GetClassName(window, name, name.Capacity);
        return name.ToString() is not ("WorkerW" or "Progman");
    }

    /// <summary>クラス名と、実行ファイルのパスに含まれる文字列で、見えているウインドウを探す。</summary>
    public static List<IntPtr> FindWindows(string className, string pathPart)
    {
        var found = new List<IntPtr>();
        EnumWindows((window, _) =>
        {
            var name = new System.Text.StringBuilder(64);
            GetClassName(window, name, name.Capacity);
            if (IsWindowVisible(window) && name.ToString() == className
                && PathOf(window).Contains(pathPart, StringComparison.OrdinalIgnoreCase)) found.Add(window);
            return true;
        }, IntPtr.Zero);
        return found;
    }

    private static string PathOf(IntPtr window)
    {
        GetWindowThreadProcessId(window, out var id);
        var process = OpenProcess(QueryLimitedInformation, false, id);
        if (process == IntPtr.Zero) return "";
        var path = new System.Text.StringBuilder(1024);
        var length = path.Capacity;
        var ok = QueryFullProcessImageName(process, 0, path, ref length);
        CloseHandle(process);
        return ok ? path.ToString() : "";
    }

    public static Point Cursor => GetCursorPos(out var p) ? p : default;

    [DllImport("user32.dll")]
    internal static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]
    internal static extern bool SetForegroundWindow(IntPtr hwnd);
    private delegate bool WindowCallback(IntPtr hwnd, IntPtr parameter);
    [DllImport("user32.dll")]
    private static extern bool EnumWindows(WindowCallback callback, IntPtr parameter);
    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);
    [DllImport("kernel32.dll")]
    private static extern IntPtr OpenProcess(uint access, bool inherit, uint processId);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "QueryFullProcessImageNameW")]
    private static extern bool QueryFullProcessImageName(IntPtr process, uint flags, System.Text.StringBuilder path, ref int length);
    [DllImport("kernel32.dll")]
    private static extern bool CloseHandle(IntPtr handle);
    [DllImport("user32.dll")]
    private static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hwnd, out Rect rect);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr hwnd, System.Text.StringBuilder name, int max);
    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out Point point);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern IntPtr GetWindowLongPtr(IntPtr hwnd, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern IntPtr SetWindowLongPtr(IntPtr hwnd, int index, IntPtr value);
    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")]
    internal static extern IntPtr MonitorFromPoint(Point point, uint flags);
    [DllImport("shcore.dll")]
    internal static extern int GetDpiForMonitor(IntPtr monitor, int type, out uint x, out uint y);
}
