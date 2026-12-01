using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace Club.Shell;

/// <summary>
/// Сповіщення в правому нижньому куті екрана замість вікон, які треба закривати.
/// Вікно сповіщень не забирає фокус (гра чи документ продовжують працювати), картки
/// зникають самі; поки на картку наведено мишу, вона не зникає. Клік по картці
/// виконує її дію (напр., відкриває чат), хрестик — просто закриває.
/// </summary>
public class Toasts : Window
{
    public enum Kind { Info, Ok, Warn, Chat, Error }

    private const int MaxVisible = 4;
    private static Toasts? _host;
    private readonly StackPanel _stack = new();

    private Toasts()
    {
        Title = "Club notifications";
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.WidthAndHeight;
        Topmost = true;
        ShowInTaskbar = false;
        Ui.NoActivate(this);
        Content = _stack;
        SizeChanged += (_, _) => Place();
    }

    private void Place()
    {
        var area = SystemParameters.WorkArea;
        Left = area.Right - ActualWidth - 16;
        Top = area.Bottom - ActualHeight - 16;
    }

    /// <summary>Показати сповіщення. seconds — скільки воно висить, onClick — дія по кліку.</summary>
    public static void Notify(string title, string text, Kind kind = Kind.Info, double seconds = 8, Action? onClick = null)
    {
        _host ??= new Toasts();
        _host.Add(title, text, kind, seconds, onClick);
        if (!_host.IsVisible) _host.Show();
        _host.Topmost = false;   // повторне «наверх», якщо інше topmost-вікно перекрило сповіщення
        _host.Topmost = true;
    }

    /// <summary>Прибрати всі сповіщення (кінець сеансу: наступний користувач їх не побачить).</summary>
    public static void Clear()
    {
        if (_host == null) return;
        _host._stack.Children.Clear();
        _host.Hide();
    }

    private void Add(string title, string text, Kind kind, double seconds, Action? onClick)
    {
        var (icon, color) = kind switch
        {
            Kind.Ok => ("✓", Ui.Ok),
            Kind.Warn => ("⏳", Ui.Warn),
            Kind.Chat => ("💬", Ui.Accent),
            Kind.Error => ("⚠", Ui.Danger),
            _ => ("📢", Ui.Accent)
        };

        var close = new TextBlock { Text = "✕", Foreground = Ui.Muted, FontSize = 13, Cursor = Cursors.Hand, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Top };
        var header = new DockPanel();
        DockPanel.SetDock(close, Dock.Right);
        header.Children.Add(close);
        header.Children.Add(new TextBlock { Text = title, FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = Ui.Text, TextTrimming = TextTrimming.CharacterEllipsis });

        var body = new StackPanel();
        body.Children.Add(header);
        body.Children.Add(new TextBlock { Text = text, FontSize = 13, Foreground = Ui.Muted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 0), MaxHeight = 80, TextTrimming = TextTrimming.CharacterEllipsis });
        if (onClick != null)
            body.Children.Add(new TextBlock { Text = "Натисніть, щоб відкрити", FontSize = 11, Foreground = Ui.AccentHover, Margin = new Thickness(0, 5, 0, 0) });

        var row = new DockPanel();
        var iconBlock = new TextBlock { Text = icon, FontSize = 20, Foreground = color, Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Top };
        DockPanel.SetDock(iconBlock, Dock.Left);
        row.Children.Add(iconBlock);
        row.Children.Add(body);

        var card = new Border
        {
            Width = 340,
            Margin = new Thickness(0, 8, 0, 0),
            Padding = new Thickness(14, 11, 12, 12),
            CornerRadius = new CornerRadius(10),
            Background = Ui.Brush(0x22, 0x27, 0x30, 0xF5),
            BorderBrush = color,                       // кольорова смужка зліва — вид сповіщення
            BorderThickness = new Thickness(4, 0, 0, 0),
            Child = row,
            Cursor = onClick != null ? Cursors.Hand : Cursors.Arrow,
            Opacity = 0,
            Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 16, ShadowDepth = 3, Opacity = 0.45 }
        };

        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(seconds) };
        void Remove()
        {
            timer.Stop();
            var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(250));
            fade.Completed += (_, _) =>
            {
                _stack.Children.Remove(card);
                if (_stack.Children.Count == 0) Hide();
            };
            card.BeginAnimation(OpacityProperty, fade);
        }
        timer.Tick += (_, _) => Remove();

        card.MouseEnter += (_, _) => timer.Stop();          // читає — не ховаємо
        card.MouseLeave += (_, _) => timer.Start();
        close.MouseLeftButtonUp += (_, e) => { e.Handled = true; Remove(); };
        card.MouseLeftButtonUp += (_, e) =>
        {
            if (e.Handled) return;
            Remove();
            onClick?.Invoke();
        };

        _stack.Children.Add(card);
        while (_stack.Children.Count > MaxVisible) _stack.Children.RemoveAt(0);
        card.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(200)));
        timer.Start();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        e.Cancel = true;
        Hide();
    }
}
