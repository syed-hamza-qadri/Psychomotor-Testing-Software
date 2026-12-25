using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Data;
using System.Windows.Threading;

namespace PsychomotorTesting.Desktop.Views.Preview;

// Design-only controls share one central palette and font. No storage or device I/O.
internal static class PreviewUi
{
    internal static Brush B(string hex) => (Brush)new BrushConverter().ConvertFromString(hex)!;
    // Inter is bundled with the software (Assets/Fonts). If it cannot load, Windows falls back to its default font.
    internal static readonly FontFamily UiFont = LoadUiFont();
    private static FontFamily LoadUiFont()
    {
        try
        {
            var family = new FontFamily(new Uri("pack://application:,,,/Assets/Fonts/"), "./#Inter");
            var face = new Typeface(family, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
            if (face.TryGetGlyphTypeface(out var glyphs) &&
                (glyphs.Win32FamilyNames.Values.FirstOrDefault() ?? "").StartsWith("Inter", StringComparison.OrdinalIgnoreCase))
                return family;
        }
        catch(Exception ex){DiagnosticLog.Fault("ui-font",ex);}
        return new FontFamily("Segoe UI");
    }
    internal static readonly Brush Red = B("#B3162D"), Ink = B("#1F1416"), Muted = B("#6F5F62"),
        BorderBrush = B("#EBE3E1"), White = Brushes.White, Canvas = B("#F5F2F1"), Tint = B("#FCEDED");

    internal static TextBlock Text(string text, double size = 14, bool bold = false, Brush? color = null) =>
        new() { Text = text, FontSize = size, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
            Foreground = color ?? Ink, TextWrapping = TextWrapping.Wrap, LineHeight = size * 1.45 };

    internal static StackPanel Stack(params UIElement[] items)
    {
        var stack = new StackPanel();
        foreach (var item in items) stack.Children.Add(item);
        return stack;
    }
    internal static WrapPanel Row(params UIElement[] items)
    {
        var row = new WrapPanel { Orientation = Orientation.Horizontal };
        foreach (var item in items) { if (item is FrameworkElement e) e.Margin = new Thickness(0,0,10,8); row.Children.Add(item); }
        return row;
    }
    internal static Border Card(UIElement child, double padding = 20) => new()
    {
        Child = child, Padding = new Thickness(padding), Background = White, BorderBrush = BorderBrush,
        BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(16), Margin = new Thickness(0,0,0,16),
        Effect = new System.Windows.Media.Effects.DropShadowEffect { Color = Color.FromRgb(60,20,25), BlurRadius = 24, ShadowDepth = 5, Direction = 270, Opacity = .07 }
    };
    internal static void ApplyTheme(Window window)
    {
        window.Resources.MergedDictionaries.Add(new ResourceDictionary
        { Source = new Uri("pack://application:,,,/Resources/WorkspaceTheme.xaml", UriKind.Absolute) });
        window.FontFamily = UiFont;
        window.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Send, new Action(() => { if (!window.IsLoaded && window.Content is UIElement hidden) Motion.HideUntilLoaded(hidden); }));
        window.Loaded += (_, _) => { if (window.Content is UIElement content) Motion.FadeIn(content, 170); };
    }

    internal static TextBlock Icon(string glyph, double size = 17, Brush? color = null) => new()
    {
        Text = glyph, FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = size,
        Foreground = color ?? Red, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center
    };

    internal static Border IconTile(string glyph) => new()
    {
        Child = GlyphIcon(glyph, 20), Width = 42, Height = 42, CornerRadius = new CornerRadius(12), Background = Tint
    };

    // Thin line icons (24 unit grid) used in place of the old font glyphs. Unknown glyphs fall back to the font icon.
    private static readonly Dictionary<string, string> LineIcons = new()
    {
        ["\uE80F"] = "M3,3 L10,3 L10,10 L3,10 Z M14,3 L21,3 L21,10 L14,10 Z M14,14 L21,14 L21,21 L14,21 Z M3,14 L10,14 L10,21 L3,21 Z",
        ["\uE716"] = "M9,11 A4,4 0 1 0 9,3 A4,4 0 0 0 9,11 Z M2,21 L2,19 A4,4 0 0 1 6,15 L12,15 A4,4 0 0 1 16,19 L16,21 M16,3.1 A4,4 0 0 1 16,10.9 M22,21 L22,19 A4,4 0 0 0 19,15.1",
        ["\uE9D9"] = "M6,3 L20,12 L6,21 Z",
        ["\uE787"] = "M6,3 L20,12 L6,21 Z",
        ["\uE9F9"] = "M14,2 L6,2 A2,2 0 0 0 4,4 L4,20 A2,2 0 0 0 6,22 L18,22 A2,2 0 0 0 20,20 L20,8 Z M14,2 L14,8 L20,8 M9,15 L11,17 L15,13",
        ["\uE713"] = "M16,12 A4,4 0 1 1 8,12 A4,4 0 1 1 16,12 Z M12,2 L12,4 M12,20 L12,22 M4.9,4.9 L6.3,6.3 M17.7,17.7 L19.1,19.1 M2,12 L4,12 M20,12 L22,12 M4.9,19.1 L6.3,17.7 M17.7,6.3 L19.1,4.9",
        ["\uE946"] = "M22,12 A10,10 0 1 1 2,12 A10,10 0 1 1 22,12 Z M12,16 L12,12 M12,8 L12.01,8"
    };
    internal static UIElement GlyphIcon(string glyph, double size = 18, Brush? color = null, bool followForeground = false)
    {
        if (!LineIcons.TryGetValue(glyph, out var data)) return Icon(glyph, size, color);
        var path = new System.Windows.Shapes.Path { Data = Geometry.Parse(data), StrokeThickness = 1.7, Width = size, Height = size,
            Stretch = Stretch.Uniform, StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        if (followForeground)
            path.SetBinding(System.Windows.Shapes.Shape.StrokeProperty, new Binding("Foreground")
            { RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(Button), 1) });
        else path.Stroke = color ?? Red;
        return path;
    }

    internal static Border NumberBadge(int number) => new()
    {
        Width = 32, Height = 32, CornerRadius = new CornerRadius(16), Background = Tint,
        Child = new TextBlock { Text = number.ToString(), FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = Red,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
    };

    // Three step pills for the session flow: the active one is red, the others are soft grey.
    internal static StackPanel StepPills(int active)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        var names = new[] { "Session setup", "Console pre-check", "Assessment" };
        for (var i = 0; i < names.Length; i++)
        {
            var on = i + 1 == active;
            row.Children.Add(new Border
            {
                CornerRadius = new CornerRadius(17), Padding = new Thickness(14, 7, 14, 7), Margin = new Thickness(i == 0 ? 0 : 8, 0, 0, 0),
                Background = on ? Red : B("#F0E8E6"),
                Child = new TextBlock { Text = (i + 1) + " " + names[i], FontSize = 13, FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal,
                    Foreground = on ? Brushes.White : Muted }
            });
        }
        return row;
    }

    internal static Border ModuleIcon(string code)
    {
        // Original single-weight line icons. No module abbreviations displayed.
        var geometry = code switch
        {
            "DT" => "M12,2 L5,13 11,13 10,22 19,10 13,10 12,2",
            "SIGNAL" => "M12,3 A9,9 0 1 1 11.99,3 Z M12,7 A5,5 0 1 1 11.99,7 Z M12,11 A1,1 0 1 1 11.99,11 Z",
            "2HAND" => "M3,7 L8,7 L8,19 L3,19 Z M16,5 L21,5 L21,17 L16,17 Z M5.5,7 L5.5,3 M18.5,17 L18.5,21 M8,13 L16,13",
            "ZBA" => "M12,3 A9,9 0 1 1 11.99,3 Z M12,6 L12,12 16,15",
            "COG" => "M3,4 L10,4 10,11 3,11 Z M14,4 L21,4 21,11 14,11 Z M6.5,14 L10,21 3,21 Z M17.5,14 L21,17.5 17.5,21 14,17.5 Z",
            _ => "M4,4 L20,4 20,20 4,20 Z"
        };
        return new Border { Width=36, Height=36, CornerRadius=new CornerRadius(10), Background=B("#FCEDED"),
            Child=new System.Windows.Shapes.Path { Data=Geometry.Parse(geometry), Stroke=B("#B3162D"),
                StrokeThickness=1.7, StrokeLineJoin=PenLineJoin.Round, StrokeStartLineCap=PenLineCap.Round,
                StrokeEndLineCap=PenLineCap.Round, Width=19, Height=19, Stretch=Stretch.Uniform,
                HorizontalAlignment=HorizontalAlignment.Center, VerticalAlignment=VerticalAlignment.Center } };
    }

    internal static TextBlock Heading(string text) => Text(text, 16, true);
    internal static TextBlock Note(string text) => Text(text, 13, false, Muted);
    internal static FrameworkElement Gap(double value = 14) => new Border { Height = value };
    internal static Button Button(string title, Action? action, bool primary = false)
    {
        var button = new Button { Content = title, Padding = new Thickness(20,10,20,10), MinHeight = 44,
            FontSize = 14, FontWeight = FontWeights.SemiBold, Cursor = System.Windows.Input.Cursors.Hand };
        button.SetResourceReference(FrameworkElement.StyleProperty, primary ? "WorkspacePrimary" : "WorkspaceButton");
        button.IsEnabled = action != null;
        if (action != null) button.Click += (_,_) => action();
        return button;
    }
    internal static TextBox Input(string text = "", double width = 300) => new()
    {
        Text = text, Width = width, MinHeight = 44, FontSize = 14, VerticalContentAlignment = VerticalAlignment.Center
    };
    internal static ComboBox Select(IEnumerable<string> items, int selected = 0, double width = 300)
    {
        var box = new ComboBox { ItemsSource = items.ToArray(), Width = width, MinHeight = 44, FontSize = 14, SelectedIndex = selected };
        return box;
    }
    internal static StackPanel Field(string title, FrameworkElement control)
    {
        var label = Text(title, 13, false, Muted); label.FontWeight = FontWeights.Medium; label.Margin = new Thickness(0,0,0,7);
        System.Windows.Automation.AutomationProperties.SetName(control,title);
        control.HorizontalAlignment = HorizontalAlignment.Left;
        var panel = Stack(label, control); panel.Margin = new Thickness(0,0,14,14); return panel;
    }
    internal static CheckBox Check(string content, bool value = false) =>
        new() { Content = content, IsChecked = value, FontSize = 14, Margin = new Thickness(0,10,0,10), Foreground = Ink };
    internal static DataGrid Table<T>(IEnumerable<T> rows, params (string Label, string Property, double Weight)[] columns)
    {
        var table = new DataGrid { AutoGenerateColumns = false, ItemsSource = rows, IsReadOnly = true,
            CanUserAddRows = false, CanUserDeleteRows = false, CanUserResizeRows = false, SelectionMode = DataGridSelectionMode.Single,
            GridLinesVisibility = DataGridGridLinesVisibility.Horizontal, HorizontalGridLinesBrush = B("#F0E8E6"),
            BorderBrush = B("#EBE3E1"), BorderThickness = new Thickness(0), Background = White,
            RowHeight = 48,
            ColumnHeaderHeight = 44, HeadersVisibility = DataGridHeadersVisibility.Column, FontSize = 13,
            MinHeight = 110, MaxHeight = 420 };
        foreach (var col in columns)
            table.Columns.Add(new DataGridTextColumn { Header = col.Label.ToUpperInvariant(), Binding = new Binding(col.Property),
                Width = new DataGridLength(col.Weight, DataGridLengthUnitType.Star), MinWidth = 110 });
        table.HorizontalAlignment = HorizontalAlignment.Stretch;
        return table;
    }
    internal static Grid Columns(UIElement left, UIElement right, double l = 1, double r = 1)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(l,GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(r,GridUnitType.Star) });
        grid.Children.Add(left); Grid.SetColumn(right,2); grid.Children.Add(right); return grid;
    }
    // Status pill: green when fine, red for a problem (danger), amber for a caution (warning without danger).
    internal static Border Status(string text, bool warning = false, bool danger = false)
    {
        var tone = !warning ? ("#E1F3EA", "#14633F") : danger ? ("#FDE3E5", "#9B1226") : ("#FCEFD0", "#7A4E00");
        var long_ = text.Length > 44;
        return new Border { Background = B(tone.Item1), CornerRadius = new CornerRadius(long_ ? 10 : 13), HorizontalAlignment = HorizontalAlignment.Left,
            Padding = long_ ? new Thickness(14,10,14,10) : new Thickness(12,4,12,4), Child = Text(text, long_ ? 13 : 12, !long_, B(tone.Item2)) };
    }
}
