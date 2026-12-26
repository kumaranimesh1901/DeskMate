using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using DeskMate.Core;

namespace DeskMate.App.Panel;

/// <summary>Small building blocks, so that every page looks the same.</summary>
internal static class Ui
{
    public static T Styled<T>(this T e, string key) where T : FrameworkElement { e.SetResourceReference(FrameworkElement.StyleProperty, key); return e; }
    public static T Named<T>(this T e, string name) where T : DependencyObject { AutomationProperties.SetName(e, name); return e; }
    public static T With<T>(this T e, Action<T> change) { change(e); return e; }

    public static TextBlock Text(string s, string style = "Body") => new TextBlock { Text = s }.Styled(style);
    public static TextBlock Glyph(string s, double size = 16) => new TextBlock { Text = s, FontSize = size }.Styled("Glyph");
    public static SolidColorBrush Brush(Rgb c, double opacity = 1) { var b = new SolidColorBrush(Color.FromRgb((byte)(c.R * 255 + 0.5), (byte)(c.G * 255 + 0.5), (byte)(c.B * 255 + 0.5))) { Opacity = opacity }; b.Freeze(); return b; }
    public static Rgb Accent(DeskCharacter c) => Rgb.Parse(c.AccentHex) ?? new(0.5, 0.5, 0.6);

    public static StackPanel Column(double gap, params IEnumerable<UIElement?> children) => Stack(Orientation.Vertical, gap, children);
    public static StackPanel Line(double gap, params IEnumerable<UIElement?> children) => Stack(Orientation.Horizontal, gap, children);
    private static StackPanel Stack(Orientation o, double gap, IEnumerable<UIElement?> children)
    {
        var p = new StackPanel { Orientation = o };
        foreach (var c in children.OfType<FrameworkElement>())
        {
            if (p.Children.Count > 0) { var m = c.Margin; if (o == Orientation.Vertical) m.Top += gap; else m.Left += gap; c.Margin = m; }
            if (o == Orientation.Horizontal && c.ReadLocalValue(FrameworkElement.VerticalAlignmentProperty) == DependencyProperty.UnsetValue) c.VerticalAlignment = VerticalAlignment.Center;
            p.Children.Add(c);
        }
        return p;
    }

    /// <summary>Something on the left, something on the right.</summary>
    public static Grid Sides(FrameworkElement left, FrameworkElement right)
    {
        var g = new Grid { ColumnDefinitions = { new(), new() { Width = GridLength.Auto } } };
        left.VerticalAlignment = right.VerticalAlignment = VerticalAlignment.Center;
        right.Margin = new(16, 0, 0, 0);
        Grid.SetColumn(right, 1);
        g.Children.Add(left); g.Children.Add(right);
        return g;
    }

    public static Button Button(string title, Action click, bool primary = false)
    {
        var b = new Button { Content = title, Padding = new(14, 6, 14, 6) };
        if (primary) b.SetResourceReference(FrameworkElement.StyleProperty, "AccentButtonStyle");
        b.Click += (_, _) => click();
        return b;
    }

    /// <summary>A titled card with a thin line between its rows.</summary>
    public static StackPanel Section(string title, params IEnumerable<FrameworkElement?> rows)
    {
        var inside = new StackPanel();
        FrameworkElement? before = null;
        foreach (var r in rows.OfType<FrameworkElement>())
        {
            if (before is not null)
            {
                var line = new Border { Height = 1 };
                line.SetResourceReference(Border.BackgroundProperty, "DividerStrokeColorDefaultBrush");
                // A row that is hidden takes its line along.
                line.SetBinding(UIElement.VisibilityProperty, new Binding(nameof(UIElement.Visibility)) { Source = r });
                inside.Children.Add(line);
            }
            r.Margin = new(0, 10, 0, 10);
            inside.Children.Add(before = r);
        }
        return Column(8, title.Length > 0 ? Text(title, "Subheading") : null, new Border { Child = inside }.Styled("Card"));
    }

    public static FrameworkElement Row(string title, string? explanation, FrameworkElement control)
    {
        control.Named(title);
        if (explanation is not null) AutomationProperties.SetHelpText(control, explanation);
        return Sides(Column(2, Text(title), explanation is null ? null : Text(explanation, "Small")), control);
    }
}

/// <summary>A page of the panel. Controls write to the model at once, and follow when something else changes it.</summary>
internal abstract class PanelPage : UserControl
{
    private readonly List<Action> syncs = [];
    protected AppModel Model { get; }

    protected PanelPage(AppModel model)
    {
        Model = model;
        Focusable = false;
        Loaded += (_, _) => { model.Changed += Sync; Sync(); };
        Unloaded += (_, _) => model.Changed -= Sync;
    }

    protected AppSettings S { get => Model.Settings; set => Model.Settings = value; }
    /// <summary>Runs now and whenever the model changes.</summary>
    protected void Follow(Action a) { syncs.Add(a); a(); }
    protected virtual void Sync() { foreach (var s in syncs) s(); }

    protected void Scroll(params IEnumerable<UIElement?> children) =>
        Content = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false, Content = Ui.Column(22, children).With(p => p.Margin = new(28, 4, 28, 28)) };

    protected CheckBox Switch(Func<bool> get, Action<bool> set)
    {
        var c = new CheckBox().Styled("Switch");
        c.Click += (_, _) => { set(c.IsChecked == true); Sync(); };
        Follow(() => c.IsChecked = get());
        return c;
    }

    protected FrameworkElement SwitchRow(string title, string? explanation, Func<bool> get, Action<bool> set) => Ui.Row(title, explanation, Switch(get, set));

    protected FrameworkElement SliderRow(string title, string? explanation, double from, double to, Func<double> get, Action<double> set, Func<double, string> label)
    {
        var slider = new Slider { Minimum = from, Maximum = to, Width = 200, SmallChange = (to - from) / 40, LargeChange = (to - from) / 8, IsMoveToPointEnabled = true };
        var value = Ui.Text("", "Quiet"); value.Width = 84; value.TextAlignment = TextAlignment.Right;
        slider.ValueChanged += (_, e) => { value.Text = label(e.NewValue); AutomationProperties.SetItemStatus(slider, value.Text); if (e.NewValue != get()) set(e.NewValue); };
        Follow(() => { slider.Value = get(); value.Text = label(get()); });
        var row = Ui.Row(title, explanation, Ui.Line(4, slider, value));
        slider.Named(title);
        return row;
    }
}
