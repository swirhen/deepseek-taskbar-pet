using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace DeepSeekTaskbarPet;

/// <summary>キャラクターの上に出す吹き出し。大きさはセリフに合わせて変わる。</summary>
public partial class BubbleWindow : Window
{
    private const double TailWidth = 22, EdgeGap = 8;
    private int _version;

    public BubbleWindow()
    {
        InitializeComponent();
        Native.MakeGhost(this, clickThrough: true);
    }

    /// <param name="font">言語に合ったフォント</param>
    /// <param name="centerX">しっぽの先を向ける横位置（実ピクセル）</param>
    /// <param name="bottomY">しっぽの先の高さ（実ピクセル）</param>
    /// <param name="delay">キャラクターが出てくるのを待つ時間</param>
    public void Say(string text, string font, double centerX, double bottomY, Desk desk, TimeSpan delay)
    {
        _version++;
        if (Message.FontFamily.Source != font) Message.FontFamily = new FontFamily(font);
        Message.Text = text;
        BalanceLines();
        BeginAnimation(OpacityProperty, null);
        Opacity = 0;
        if (!IsVisible) Show();
        // 先に表示先の画面へ移し、その画面の拡大率で大きさを測る
        Native.Place(this, centerX, bottomY - 100 * desk.Scale);
        UpdateLayout();
        PointAt(centerX, bottomY, desk);

        var time = TimeSpan.FromMilliseconds(200);
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        DoubleAnimation Enter(double from, double to) => new(from, to, time) { BeginTime = delay, EasingFunction = ease };
        BeginAnimation(OpacityProperty, Enter(0, 1));
        if (!SystemParameters.ClientAreaAnimation) return;
        Slide.BeginAnimation(TranslateTransform.YProperty, Enter(8, 0));
        Zoom.BeginAnimation(ScaleTransform.ScaleXProperty, Enter(0.96, 1));
        Zoom.BeginAnimation(ScaleTransform.ScaleYProperty, Enter(0.96, 1));
    }

    /// <summary>しっぽの先を合わせて置く。画面の端では、吹き出しだけを内側に寄せる。</summary>
    public void PointAt(double centerX, double bottomY, Desk desk)
    {
        double width = ActualWidth * desk.Scale, height = ActualHeight * desk.Scale, gap = EdgeGap * desk.Scale;
        var left = Math.Max(desk.Left + gap, Math.Min(centerX - width / 2, desk.Right - gap - width));
        var top = Math.Max(desk.Top + gap, bottomY - height);
        var edge = 18 + TailWidth / 2;
        var tail = Math.Clamp((centerX - left) / desk.Scale, edge, Math.Max(edge, ActualWidth - edge));
        Tail.Margin = new Thickness(tail - TailWidth / 2, 0, 0, 0);
        Root.RenderTransformOrigin = new Point(tail / ActualWidth, 1);
        Native.Place(this, left, top);
    }

    public void Suppress(bool suppressed) =>
        Root.Visibility = suppressed ? Visibility.Hidden : Visibility.Visible;

    /// <summary>行数が増えない範囲で幅を狭め、最後の行に 1 文字だけ残るのを防ぐ。</summary>
    private void BalanceLines()
    {
        const double widest = 240, narrowest = 90, step = 4;
        var unlimited = new Size(double.PositiveInfinity, double.PositiveInfinity);
        Message.MaxWidth = widest;
        Message.Measure(unlimited);
        var height = Message.DesiredSize.Height;
        if (height < Message.LineHeight * 1.5) return;
        for (var width = widest - step; width >= narrowest; width -= step)
        {
            Message.MaxWidth = width;
            Message.Measure(unlimited);
            if (Message.DesiredSize.Height <= height) continue;
            Message.MaxWidth = width + step;
            break;
        }
    }

    public void Dismiss()
    {
        if (!IsVisible) return;
        var version = ++_version;
        var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(150));
        fade.Completed += (_, _) => { if (version == _version) Hide(); };
        BeginAnimation(OpacityProperty, fade);
    }
}
