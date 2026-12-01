using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace Club.Shell;

/// <summary>
/// Спільний вигляд оболонки: темна палітра (та сама, що в темній темі панелі адміністратора),
/// заокруглені кнопки трьох видів і темний заголовок вікон Windows.
/// </summary>
public static class Ui
{
    public static readonly Brush Bg = Brush(0x18, 0x1B, 0x21);
    public static readonly Brush Surface = Brush(0x22, 0x27, 0x30);
    public static readonly Brush SurfaceHover = Brush(0x2C, 0x32, 0x3D);
    public static readonly Brush Border = Brush(0x3A, 0x41, 0x4D);
    public static readonly Brush Text = Brush(0xE7, 0xE9, 0xEE);
    public static readonly Brush Muted = Brush(0x8B, 0x93, 0xA1);
    public static readonly Brush Accent = Brush(0x63, 0x66, 0xF1);
    public static readonly Brush AccentHover = Brush(0x81, 0x8C, 0xF8);
    public static readonly Brush Danger = Brush(0xDC, 0x26, 0x26);
    public static readonly Brush DangerHover = Brush(0xEF, 0x44, 0x44);
    public static readonly Brush Ok = Brush(0x22, 0xC5, 0x5E);
    public static readonly Brush Warn = Brush(0xF5, 0x9E, 0x0B);

    public static SolidColorBrush Brush(byte r, byte g, byte b, byte a = 0xFF)
    {
        var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
        brush.Freeze();
        return brush;
    }

    public enum Kind { Normal, Primary, Danger, Ghost }

    /// <summary>Кнопка в стилі оболонки. Шаблон без системної рамки, колір змінюється при наведенні.</summary>
    public static Button Button(string text, Kind kind = Kind.Normal, double fontSize = 13)
    {
        (Brush Bg, Brush Hover, Brush Fg) colors = kind switch
        {
            Kind.Primary => (Accent, AccentHover, Brushes.White),
            Kind.Danger => (Danger, DangerHover, Brushes.White),
            Kind.Ghost => (Brushes.Transparent, SurfaceHover, Text),
            _ => (Surface, SurfaceHover, Text)
        };
        var (bg, hover, fg) = colors;

        var border = new FrameworkElementFactory(typeof(System.Windows.Controls.Border));
        border.SetValue(System.Windows.Controls.Border.CornerRadiusProperty, new CornerRadius(7));
        border.SetValue(System.Windows.Controls.Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
        border.SetValue(System.Windows.Controls.Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
        border.SetValue(System.Windows.Controls.Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
        border.SetValue(System.Windows.Controls.Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
        var content = new FrameworkElementFactory(typeof(ContentPresenter));
        content.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        content.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        border.AppendChild(content);

        var button = new Button
        {
            Content = text,
            FontSize = fontSize,
            Foreground = fg,
            Background = bg,
            BorderBrush = kind == Kind.Normal ? Border : Brushes.Transparent,
            BorderThickness = new Thickness(kind == Kind.Normal ? 1 : 0),
            Padding = new Thickness(12, 5, 12, 5),
            Cursor = Cursors.Hand,
            Focusable = false,
            Template = new ControlTemplate(typeof(Button)) { VisualTree = border }
        };
        button.MouseEnter += (_, _) => { if (button.IsEnabled) button.Background = hover; };
        button.MouseLeave += (_, _) => button.Background = bg;
        button.IsEnabledChanged += (_, _) => button.Opacity = button.IsEnabled ? 1 : 0.45;
        return button;
    }

    /// <summary>Поле введення в темному стилі.</summary>
    public static T Input<T>(T box) where T : Control
    {
        box.Background = Surface;
        box.Foreground = Text;
        box.BorderBrush = Border;
        box.BorderThickness = new Thickness(1);
        if (box is TextBox t) t.CaretBrush = Text;
        if (box is PasswordBox p) p.CaretBrush = Text;
        return box;
    }

    // ---------- Темний заголовок вікна (Windows 10 20H1+ / Windows 11) ----------

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    public static void DarkTitleBar(Window window)
    {
        window.SourceInitialized += (_, _) =>
        {
            try
            {
                var hwnd = new WindowInteropHelper(window).Handle;
                var on = 1;
                if (DwmSetWindowAttribute(hwnd, 20, ref on, sizeof(int)) != 0)   // DWMWA_USE_IMMERSIVE_DARK_MODE
                    DwmSetWindowAttribute(hwnd, 19, ref on, sizeof(int));        // старіші збірки Windows 10
            }
            catch { /* старі Windows — залишається звичайний заголовок */ }
        };
    }

    // ---------- Вікна, що не забирають фокус у гри ----------

    [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr hwnd, int index);
    [DllImport("user32.dll")] private static extern int SetWindowLong(IntPtr hwnd, int index, int value);

    /// <summary>Вікно реагує на клік, але не стає активним і не з'являється в Alt+Tab.</summary>
    public static void NoActivate(Window window)
    {
        window.ShowActivated = false;
        window.SourceInitialized += (_, _) =>
        {
            var hwnd = new WindowInteropHelper(window).Handle;
            const int GWL_EXSTYLE = -20, WS_EX_NOACTIVATE = 0x08000000, WS_EX_TOOLWINDOW = 0x80;
            SetWindowLong(hwnd, GWL_EXSTYLE, GetWindowLong(hwnd, GWL_EXSTYLE) | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW);
        };
    }

    // ---------- Діалог підтвердження в стилі оболонки ----------

    /// <summary>Темне вікно «Так / Ні» замість системного MessageBox.</summary>
    public static bool Confirm(string title, string text, string yes = "Так", bool danger = false)
    {
        var window = new Window
        {
            Title = title,
            SizeToContent = SizeToContent.WidthAndHeight,
            ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
            WindowStyle = WindowStyle.ToolWindow,
            Topmost = true,
            ShowInTaskbar = false,
            Background = Bg
        };
        DarkTitleBar(window);

        var result = false;
        var ok = Button(yes, danger ? Kind.Danger : Kind.Primary, 14);
        var cancel = Button("Скасувати", Kind.Normal, 14);
        ok.Margin = new Thickness(8, 0, 0, 0);
        ok.Click += (_, _) => { result = true; window.Close(); };
        cancel.Click += (_, _) => window.Close();
        window.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) window.Close();
            if (e.Key == Key.Enter) { result = true; window.Close(); }
        };

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 20, 0, 0) };
        buttons.Children.Add(cancel);
        buttons.Children.Add(ok);

        var panel = new StackPanel { Margin = new Thickness(24, 20, 24, 20), MaxWidth = 420 };
        panel.Children.Add(new TextBlock { Text = title, FontSize = 17, FontWeight = FontWeights.SemiBold, Foreground = Text, Margin = new Thickness(0, 0, 0, 8) });
        panel.Children.Add(new TextBlock { Text = text, FontSize = 14, Foreground = Muted, TextWrapping = TextWrapping.Wrap });
        panel.Children.Add(buttons);
        window.Content = panel;
        window.ShowDialog();
        return result;
    }
}
