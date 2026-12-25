using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace DeepSeekTaskbarPet;

/// <summary>タスクバーから出入りするキャラクター。</summary>
public partial class CharacterWindow : Window
{
    private const double DragDistance = 5;

    private readonly double _aspect;
    // 画像の行ごとの、絵がある範囲（左端と右端。絵がない行は右端が -1）
    private readonly (int Left, int Right)[] _rows;
    private readonly int _pixelWidth;
    private int _move;
    private Native.Point? _pressed;
    private bool _dragging;

    /// <summary>いま見せている割合。</summary>
    public double Shown { get; private set; }

    public IntPtr Handle => new WindowInteropHelper(this).Handle;

    public event Action? Clicked;
    public event Action? MenuRequested;
    /// <summary>ドラッグ中に、押した位置からの横の移動量（実ピクセル）を渡して呼ばれる。</summary>
    public event Action<int>? Dragged;
    public event Action? DragStarted;
    public event Action? DragEnded;

    public CharacterWindow()
    {
        InitializeComponent();
        // settings.json と同じフォルダに pet.png を置くと、そちらを使う
        var custom = Path.Combine(Path.GetDirectoryName(SettingsStore.FilePath)!, "pet.png");
        var image = new BitmapImage();
        image.BeginInit();
        image.UriSource = new Uri(File.Exists(custom) ? custom : Path.Combine(AppContext.BaseDirectory, "assets", "pet.png"));
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.DecodePixelHeight = 1000;
        image.EndInit();
        image.Freeze();
        Picture.Source = image;
        _aspect = (double)image.PixelWidth / image.PixelHeight;
        _pixelWidth = image.PixelWidth;
        _rows = FindRows(image);
        Native.MakeGhost(this, clickThrough: false);
    }

    private static (int, int)[] FindRows(BitmapSource image)
    {
        var bitmap = new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0);
        int width = bitmap.PixelWidth, height = bitmap.PixelHeight;
        var pixels = new byte[width * height * 4];
        bitmap.CopyPixels(pixels, width * 4, 0);
        var rows = new (int, int)[height];
        for (var y = 0; y < height; y++)
        {
            int left = width, right = -1;
            for (var x = 0; x < width; x++)
            {
                if (pixels[(y * width + x) * 4 + 3] < 32) continue;
                left = Math.Min(left, x);
                right = x;
            }
            rows[y] = (left, right);
        }
        return rows;
    }

    /// <summary>設定された位置に置く。画面からはみ出すときは端に寄せる。</summary>
    public void PlaceAt(Desk desk, Settings settings)
    {
        Native.Place(this, LeftOn(desk, settings), desk.Bottom - Height * desk.Scale);
    }

    /// <summary>キャラクターの中心の横位置（実ピクセル）。</summary>
    public double CenterOn(Desk desk, Settings settings) => LeftOn(desk, settings) + Width / 2 * desk.Scale;

    private double LeftOn(Desk desk, Settings settings) =>
        desk.Right - (ClampMargin(settings.RightMargin, desk) + Width) * desk.Scale;

    public double ClampMargin(double margin, Desk desk) =>
        Math.Clamp(margin, 0, Math.Max(0, (desk.Right - desk.Left) / desk.Scale - Width));

    /// <summary>全画面表示のじゃまをしないよう、描画だけを止める。</summary>
    public void Suppress(bool suppressed) =>
        Root.Visibility = suppressed ? Visibility.Collapsed : Visibility.Visible;

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        _pressed = Native.Cursor;
        _dragging = false;
        CaptureMouse();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (_pressed is not { } from) return;
        var moved = Native.Cursor.X - from.X;
        if (!_dragging)
        {
            if (Math.Abs(moved) < DragDistance * VisualTreeHelper.GetDpi(this).DpiScaleX) return;
            _dragging = true;
            DragStarted?.Invoke();
        }
        Dragged?.Invoke(moved);
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        var clicked = _pressed != null && !_dragging;
        ReleaseMouseCapture();
        if (clicked) Clicked?.Invoke();
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        _pressed = null;
        if (!_dragging) return;
        _dragging = false;
        DragEnded?.Invoke();
    }

    protected override void OnMouseRightButtonUp(MouseButtonEventArgs e) => MenuRequested?.Invoke();

    /// <summary>少しだけ顔を出しているときに、クリックを受ける範囲を絵の幅いっぱいに広げる。</summary>
    private void UpdateHitPad(double visible)
    {
        const double margin = 6;
        var rows = _rows.Take((int)(_rows.Length * visible)).ToArray();
        var first = Array.FindIndex(rows, r => r.Right >= 0);
        if (visible > 0.4 || first < 0)
        {
            HitPad.Visibility = Visibility.Collapsed;
            return;
        }
        var scale = Width / _pixelWidth;
        var left = Math.Max(0, rows.Where(r => r.Right >= 0).Min(r => r.Left) * scale - margin);
        var right = Math.Min(Width, rows.Max(r => r.Right) * scale + margin);
        var top = Math.Max(0, Height * (1 - visible) + first * scale - margin);
        HitPad.Margin = new Thickness(left, top, 0, 0);
        HitPad.Width = right - left;
        HitPad.Height = Height - top;
        HitPad.Visibility = Visibility.Visible;
    }

    /// <summary>見せる割合を変える。0 で隠れる。</summary>
    public void MoveTo(double visible, Desk desk, Settings settings)
    {
        var move = ++_move;
        var wasHidden = !IsVisible;
        if (visible <= 0 && wasHidden) return;

        Height = settings.Height;
        Width = settings.Height * _aspect;
        if (wasHidden)
        {
            Slide.BeginAnimation(TranslateTransform.YProperty, null);
            Slide.Y = Height;
            BeginAnimation(OpacityProperty, null);
            Opacity = 1;
            Shown = 0;
            Show();
        }
        PlaceAt(desk, settings);
        UpdateHitPad(visible);

        // 出てくるときより、引っ込むときを短くする
        var duration = TimeSpan.FromMilliseconds(visible > Shown ? 450 : 300);
        Shown = visible;
        var y = Height * (1 - visible);

        if (SystemParameters.ClientAreaAnimation)
        {
            var slide = new DoubleAnimation(y, duration) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
            slide.Completed += (_, _) => HideIfDone(move);
            Slide.BeginAnimation(TranslateTransform.YProperty, slide);
            return;
        }

        // Windows でアニメーションを切っているときは、動かさずに濃さだけを変える
        if (visible > 0)
        {
            Slide.BeginAnimation(TranslateTransform.YProperty, null);
            Slide.Y = y;
        }
        var fade = wasHidden
            ? new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(200))
            : new DoubleAnimation(visible > 0 ? 1 : 0, TimeSpan.FromMilliseconds(150));
        fade.Completed += (_, _) => HideIfDone(move);
        BeginAnimation(OpacityProperty, fade);
    }

    private void HideIfDone(int move)
    {
        // 引っ込む途中で呼び戻されたときは隠さない
        if (move == _move && Shown <= 0) Hide();
    }
}
