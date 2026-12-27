using System.Diagnostics;
using System.Net;
using System.Windows;
using Forms = System.Windows.Forms;

namespace DeepSeekTaskbarPet;

public static class Program
{
    private const string Title = "DeepSeek Taskbar Pet";

    [STAThread]
    public static int Main(string[] args)
    {
        // インストーラーから、選ばれた言語の設定ファイルを用意するために呼ばれる
        if (args is ["--language", var language]) return new SettingsStore().SetLanguage(language) ? 0 : 1;

        using var mutex = new Mutex(true, "DeepSeekTaskbarPet", out var first);
        if (!first) return 0;

        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        var store = new SettingsStore();
        using var iconStream = Application.GetResourceStream(new Uri("pack://application:,,,/assets/pet.ico")).Stream;
        using var tray = new Forms.NotifyIcon { Icon = new System.Drawing.Icon(iconStream), Text = Title };
        store.Failed += reason =>
        {
            var texts = Texts.For(store.Current.Language);
            tray.ShowBalloonTip(5000, texts.SettingsFailedTitle, texts.SettingsFailed + reason, Forms.ToolTipIcon.Warning);
        };
        tray.Visible = true;
        store.Refresh();

        var pet = new PetController(store);
        HookServer server;
        try
        {
            server = new HookServer(store.Current.Port, e => app.Dispatcher.BeginInvoke(() => pet.Handle(e)));
        }
        catch (HttpListenerException e)
        {
            MessageBox.Show(string.Format(Texts.For(store.Current.Language).PortInUse, store.Current.Port) + "\n\n" + e.Message, Title);
            return 1;
        }

        using (server)
        {
            tray.ContextMenuStrip = BuildMenu(app, store, pet);
            var petMenu = BuildMenu(app, store, pet);
            pet.MenuRequested += handle => ShowMenu(petMenu, handle);
            _ = new ComposerWatcher(() => store.Current.WatchesTyping, typing => app.Dispatcher.BeginInvoke(() => pet.SetTyping(typing)));
            app.Run();
        }
        tray.Visible = false;
        return 0;
    }

    /// <summary>トレイアイコンとキャラクターの右クリックメニュー。どちらも同じ内容にする。</summary>
    private static Forms.ContextMenuStrip BuildMenu(Application app, SettingsStore store, PetController pet)
    {
        var menu = new Forms.ContextMenuStrip();
        var displays = new Forms.ToolStripMenuItem();
        KeepOnScreen(displays);
        menu.Opening += (_, _) => FillDisplays(displays, store, pet);
        var typing = new Forms.ToolStripMenuItem();
        typing.Click += (_, _) => pet.ToggleTyping();
        menu.Opening += (_, _) =>
        {
            typing.Checked = store.Current.WatchesTyping;
            // 間隔が 0 の間は、ここで切り替えても反応しない
            typing.Enabled = store.Current.TypingIntervalSeconds > 0;
        };

        void Fill()
        {
            var texts = Texts.For(store.Current.Language);
            void Send(string name) => pet.Handle(new HookEvent(name, "menu-test", null, Title: texts.SampleTitle));

            menu.Items.Clear();
            var test = new Forms.ToolStripMenuItem(texts.Test);
            test.DropDownItems.Add(texts.TestTyping, null, (_, _) => pet.TryTyping());
            test.DropDownItems.Add(texts.TestStart, null, (_, _) => Send("UserPromptSubmit"));
            test.DropDownItems.Add(texts.TestPermission, null, (_, _) => Send("PermissionRequest"));
            test.DropDownItems.Add(texts.TestDone, null, (_, _) => Send("Stop"));
            KeepOnScreen(test);
            menu.Items.Add(test);

            displays.Text = texts.MoveDisplay;
            menu.Items.Add(displays);

            typing.Text = texts.ReactToTyping;
            menu.Items.Add(typing);

            var languages = new Forms.ToolStripMenuItem(Texts.LanguageMenu);
            foreach (var (code, name) in Texts.Languages)
            {
                var choice = new Forms.ToolStripMenuItem(name) { Checked = code == store.Current.Language };
                choice.Click += (_, _) => pet.SetLanguage(code);
                languages.DropDownItems.Add(choice);
            }
            KeepOnScreen(languages);
            menu.Items.Add(languages);

            menu.Items.Add(texts.EditSettings, null, (_, _) =>
                Process.Start(new ProcessStartInfo("notepad.exe", $"\"{SettingsStore.FilePath}\"")));
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add(texts.Exit, null, (_, _) => app.Shutdown());
        }

        Fill();
        // 選んだ項目の処理が終わってから作り直す
        store.LanguageChanged += () => app.Dispatcher.BeginInvoke(Fill);
        return menu;
    }

    /// <summary>移動先のディスプレイを並べる。開くたびに作り直し、画面が 1 つなら選べなくする。</summary>
    private static void FillDisplays(Forms.ToolStripMenuItem item, SettingsStore store, PetController pet)
    {
        var texts = Texts.For(store.Current.Language);
        var screens = Forms.Screen.AllScreens.OrderBy(s => s.DeviceName.Length).ThenBy(s => s.DeviceName).ToArray();
        var current = Desk.FindScreen(store.Current.Monitor).DeviceName;
        item.Enabled = screens.Length > 1;
        item.DropDownItems.Clear();
        if (!item.Enabled) return;
        foreach (var s in screens)
        {
            var label = string.Format(s.Primary ? texts.PrimaryDisplay : texts.Display,
                s.DeviceName.Replace(@"\\.\DISPLAY", ""), s.Bounds.Width, s.Bounds.Height);
            var choice = new Forms.ToolStripMenuItem(label) { Checked = s.DeviceName == current };
            choice.Click += (_, _) => pet.MoveToMonitor(s.Primary ? "primary" : s.DeviceName);
            item.DropDownItems.Add(choice);
        }
    }

    /// <summary>サブメニューが右隣の画面にまたがるときは、左に出す。</summary>
    private static void KeepOnScreen(Forms.ToolStripMenuItem item)
    {
        item.DropDownOpening += (_, _) =>
        {
            var menu = item.Owner!.Bounds;
            var screen = Forms.Screen.FromRectangle(menu).WorkingArea;
            var width = item.DropDown.PreferredSize.Width;
            var toLeft = menu.Right + width > screen.Right && menu.Left - width >= screen.Left;
            item.DropDownDirection = toLeft ? Forms.ToolStripDropDownDirection.Left : Forms.ToolStripDropDownDirection.Right;
        };
    }

    /// <summary>メニューを出す。外側をクリックして閉じられるよう一時的に前面になり、閉じたら元のウインドウに戻す。</summary>
    private static void ShowMenu(Forms.ContextMenuStrip menu, IntPtr owner)
    {
        var previous = Native.GetForegroundWindow();
        void Restore(object? sender, Forms.ToolStripDropDownClosedEventArgs e)
        {
            menu.Closed -= Restore;
            if (e.CloseReason != Forms.ToolStripDropDownCloseReason.AppFocusChange) Native.SetForegroundWindow(previous);
        }
        menu.Closed += Restore;
        Native.SetForegroundWindow(owner);
        ShowAt(menu, Forms.Cursor.Position);
    }

    /// <summary>指した位置のある画面に収まるようにメニューを出す。任せきりにすると、右端では隣の画面に出ることがある。</summary>
    private static void ShowAt(Forms.ContextMenuStrip menu, System.Drawing.Point point)
    {
        var screen = Forms.Screen.FromPoint(point).WorkingArea;
        System.Drawing.Point Fit() => new(
            Math.Max(screen.Left, Math.Min(point.X, screen.Right - menu.Width)),
            Math.Max(screen.Top, Math.Min(point.Y, screen.Bottom - menu.Height)));

        menu.Size = menu.PreferredSize;
        menu.Show(Fit());
        // 拡大率の違う画面に出ると大きさが変わるので、もう一度合わせる
        if (menu.Location != Fit()) menu.Location = Fit();
    }
}
