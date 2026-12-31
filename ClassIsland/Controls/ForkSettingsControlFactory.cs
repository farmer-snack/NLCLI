using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;

namespace ClassIsland.Controls;

/// <summary>
/// 供 fork 自动化设置控件使用的轻量 UI 构建辅助。
/// </summary>
internal static class ForkSettingsControlFactory
{
    public static TextBlock Help(string text) => new()
    {
        Text = text,
        FontSize = 12,
        Opacity = 0.75,
        TextWrapping = TextWrapping.Wrap
    };

    public static TextBox TextBox(string bindingPath, string? watermark = null, bool multiline = false)
    {
        var box = new TextBox
        {
            Watermark = watermark,
            AcceptsReturn = multiline,
            TextWrapping = multiline ? TextWrapping.Wrap : TextWrapping.NoWrap
        };
        if (multiline)
        {
            box.MinHeight = 72;
            box.MaxHeight = 160;
        }

        box.Bind(Avalonia.Controls.TextBox.TextProperty, new Binding(bindingPath));
        return box;
    }

    public static ComboBox Combo(string bindingPath, params string[] items)
    {
        var combo = new ComboBox
        {
            ItemsSource = items,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        combo.Bind(ComboBox.SelectedIndexProperty, new Binding(bindingPath));
        return combo;
    }

    public static CheckBox Check(string bindingPath, string content)
    {
        var check = new CheckBox { Content = content };
        check.Bind(ToggleButton.IsCheckedProperty, new Binding(bindingPath));
        return check;
    }

    public static NumericUpDown Number(string bindingPath, decimal minimum, decimal maximum, decimal increment = 1)
    {
        var number = new NumericUpDown
        {
            Minimum = minimum,
            Maximum = maximum,
            Increment = increment,
            Width = 140,
            HorizontalAlignment = HorizontalAlignment.Left
        };
        number.Bind(NumericUpDown.ValueProperty, new Binding(bindingPath));
        return number;
    }

    public static StackPanel Row(string label, Control control)
    {
        var panel = new StackPanel { Spacing = 2 };
        panel.Children.Add(new TextBlock { Text = label, FontSize = 12, Opacity = 0.8 });
        panel.Children.Add(control);
        return panel;
    }

    public static StackPanel Root(params Control[] children)
    {
        var panel = new StackPanel { Spacing = 8 };
        foreach (var child in children)
        {
            panel.Children.Add(child);
        }

        return panel;
    }
}
