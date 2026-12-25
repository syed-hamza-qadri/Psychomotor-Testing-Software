using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
namespace PsychomotorTesting.Desktop.Views.Preview;

// Short fades, loaders and skeletons for the workspace. UI only: no test screen uses this file.
internal static class Motion
{
    private static bool Enabled => SystemParameters.ClientAreaAnimation;
    private static readonly IEasingFunction Out = new CubicEase { EasingMode = EasingMode.EaseOut };
    private static readonly ConditionalWeakTable<UIElement, object> Active = new();
    private sealed record Box(object? Content, double MinWidth);
    private static readonly ConditionalWeakTable<System.Windows.Controls.Button, Box> Originals = new();

    private static object Start(UIElement element)
    {
        var token = new object();
        Active.Remove(element);
        Active.Add(element, token);
        return token;
    }
    private static bool Current(UIElement element, object token) => Active.TryGetValue(element, out var t) && ReferenceEquals(t, token);

    internal static void FadeIn(UIElement element, int milliseconds = 180)
    {
        var token = Start(element);
        if (!Enabled) { element.Opacity = 1; return; }
        var fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(milliseconds)) { EasingFunction = Out };
        fade.Completed += (_, _) => { if (Current(element, token)) { element.BeginAnimation(UIElement.OpacityProperty, null); element.Opacity = 1; } };
        element.Opacity = 0;
        element.BeginAnimation(UIElement.OpacityProperty, fade);
    }

    // A new page fades in and moves up a little. The page is drawn once into a picture while it moves, so the animation stays light.
    internal static void PageIn(FrameworkElement host)
    {
        var token = Start(host);
        if (!Enabled) { host.BeginAnimation(UIElement.OpacityProperty, null); host.Opacity = 1; host.RenderTransform = Transform.Identity; host.CacheMode = null; return; }
        var move = new TranslateTransform(0, 10);
        host.RenderTransform = move;
        host.CacheMode = new BitmapCache();
        host.Opacity = 0;
        var fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(170)) { EasingFunction = Out };
        fade.Completed += (_, _) =>
        {
            if (!Current(host, token)) return;
            host.BeginAnimation(UIElement.OpacityProperty, null);
            host.Opacity = 1; host.RenderTransform = Transform.Identity; host.CacheMode = null;
        };
        host.BeginAnimation(UIElement.OpacityProperty, fade);
        move.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(10, 0, TimeSpan.FromMilliseconds(210)) { EasingFunction = Out });
    }

    // Hides a window's content before its first frame so the later fade does not blink.
    internal static void HideUntilLoaded(UIElement content) { if (Enabled) content.Opacity = 0; }

    internal static void SlideIn(UIElement element, TranslateTransform move, double from, int milliseconds = 200)
    {
        if (!Enabled) { element.Opacity = 1; move.X = 0; return; }
        element.Opacity = 0; move.X = from;
        element.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(milliseconds)) { EasingFunction = Out });
        move.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(from, 0, TimeSpan.FromMilliseconds(milliseconds)) { EasingFunction = Out });
    }

    internal static void SlideOut(UIElement element, TranslateTransform move, double to, Action done)
    {
        if (!Enabled) { done(); return; }
        var fade = new DoubleAnimation(element.Opacity, 0, TimeSpan.FromMilliseconds(150));
        fade.Completed += (_, _) => done();
        element.BeginAnimation(UIElement.OpacityProperty, fade);
        move.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(move.X, to, TimeSpan.FromMilliseconds(150)));
    }

    // Slow soft pulse used by skeletons. Stops by itself when the element leaves the screen.
    internal static void Pulse(FrameworkElement element)
    {
        void Run()
        {
            if (!Enabled || !element.IsVisible) return;
            element.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(1, .5, TimeSpan.FromMilliseconds(850))
            { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } });
        }
        void Stop() => element.BeginAnimation(UIElement.OpacityProperty, null);
        element.Loaded += (_, _) => Run();
        element.IsVisibleChanged += (_, _) => { if (element.IsVisible) Run(); else Stop(); };
        element.Unloaded += (_, _) => Stop();
    }

    internal static FrameworkElement Spinner(double size, Brush brush)
    {
        var face = new Grid { Width = 24, Height = 24, RenderTransformOrigin = new Point(.5, .5) };
        var rotate = new RotateTransform();
        face.RenderTransform = rotate;
        face.Children.Add(new Ellipse { Width = 18, Height = 18, Stroke = brush, StrokeThickness = 3, Opacity = .25 });
        face.Children.Add(new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse("M12,3 A9,9 0 0 1 21,12"), Stroke = brush, StrokeThickness = 3,
            StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round
        });
        var box = new Viewbox { Width = size, Height = size, Child = face, VerticalAlignment = VerticalAlignment.Center };
        box.Loaded += (_, _) => { if (Enabled) rotate.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0, 360, TimeSpan.FromMilliseconds(900)) { RepeatBehavior = RepeatBehavior.Forever }); };
        box.Unloaded += (_, _) => rotate.BeginAnimation(RotateTransform.AngleProperty, null);
        return box;
    }

    // Shows a spinner and a short text inside a button while its work runs; call again with false to restore it.
    internal static void SetBusy(System.Windows.Controls.Button button, bool on, string text = "Working…", Brush? color = null)
    {
        if (on)
        {
            if (Originals.TryGetValue(button, out _)) return;
            Originals.Add(button, new Box(button.Content, button.MinWidth));
            var brush = color ?? button.Foreground;
            button.MinWidth = button.ActualWidth;
            button.Content = new StackPanel
            {
                Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center,
                Children = { Spinner(16, brush), new TextBlock { Text = text, Foreground = brush, Margin = new Thickness(9, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center } }
            };
            button.IsEnabled = false;
        }
        else
        {
            if (Originals.TryGetValue(button, out var box)) { Originals.Remove(button); button.Content = box.Content; button.MinWidth = box.MinWidth; }
            button.IsEnabled = true;
        }
    }
}

// Grey placeholder shapes shown while data loads. They have the same size and place as the real content.
internal static class SkeletonUi
{
    private static Border Bar(double width, double height = 12, double radius = 6) => new()
    {
        Width = width <= 0 ? double.NaN : width, Height = height, CornerRadius = new CornerRadius(radius),
        Background = PreviewUi.B("#EDE4E2"), HorizontalAlignment = width <= 0 ? HorizontalAlignment.Stretch : HorizontalAlignment.Left
    };

    internal static FrameworkElement Table(int rows = 6, bool pulse = true)
    {
        var host = new StackPanel { Margin = new Thickness(2, 6, 2, 6), IsHitTestVisible = false };
        for (int r = 0; r <= rows; r++)
        {
            var line = new Grid { Height = r == 0 ? 30 : 42 };
            var weights = new[] { 1.5, 1, 1, 1 };
            for (int c = 0; c < weights.Length; c++)
            {
                line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(weights[c], GridUnitType.Star) });
                var bar = Bar(0, r == 0 ? 10 : 12);
                bar.Margin = new Thickness(12, 0, 24 + (r * 13 + c * 7) % 46, 0);
                bar.VerticalAlignment = VerticalAlignment.Center;
                if (r == 0) bar.Background = PreviewUi.B("#E3D8D6");
                Grid.SetColumn(bar, c); line.Children.Add(bar);
            }
            host.Children.Add(line);
            if (r < rows) host.Children.Add(new Border { Height = 1, Background = PreviewUi.B("#F3ECEA") });
        }
        if (pulse) Motion.Pulse(host);
        return host;
    }

    internal static FrameworkElement DashboardPage()
    {
        var page = new StackPanel { IsHitTestVisible = false };
        page.Children.Add(Bar(280, 28, 8));
        page.Children.Add(PreviewUi.Gap(8));
        page.Children.Add(Bar(460, 12));
        page.Children.Add(PreviewUi.Gap(26));
        var metrics = new Grid();
        for (int i = 0; i < 3; i++)
        {
            metrics.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var tile = Bar(44, 44, 12);
            var text = new StackPanel { Margin = new Thickness(16, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            text.Children.Add(Bar(70, 22, 6)); text.Children.Add(PreviewUi.Gap(8)); text.Children.Add(Bar(120, 10));
            var inner = new StackPanel { Orientation = Orientation.Horizontal };
            inner.Children.Add(tile); inner.Children.Add(text);
            var card = PreviewUi.Card(inner);
            card.Margin = new Thickness(0, 0, i < 2 ? 16 : 0, 16);
            Grid.SetColumn(card, i); metrics.Children.Add(card);
        }
        page.Children.Add(metrics);
        var list = new StackPanel();
        list.Children.Add(Bar(190, 16, 6)); list.Children.Add(PreviewUi.Gap(12)); list.Children.Add(Table(5, false));
        page.Children.Add(PreviewUi.Card(list));
        Motion.Pulse(page);
        return page;
    }
}
