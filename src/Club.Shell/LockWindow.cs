using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Club.Shared;

namespace Club.Shell;

/// <summary>
/// Повноекранне вікно "Робоче місце вільне" з формою входу клієнта.
/// Розташоване поверх усіх вікон; звичайним способом (Alt+F4, хрестик) не закривається.
/// </summary>
public class LockWindow : Window
{
    private readonly TextBlock _clock = new() { FontSize = 64, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 24) };
    private readonly TextBlock _note = new() { FontSize = 20, Foreground = new SolidColorBrush(Color.FromRgb(0xFA, 0xC7, 0x75)), HorizontalAlignment = HorizontalAlignment.Center, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 24, 0, 0), MaxWidth = 600 };
    private readonly TextBox _login = Ui.Input(new TextBox { FontSize = 18, Padding = new Thickness(10, 7, 10, 7) });
    private readonly PasswordBox _password = Ui.Input(new PasswordBox { FontSize = 18, Padding = new Thickness(10, 7, 10, 7) });
    private readonly Button _loginButton = Ui.Button("Увійти", Ui.Kind.Primary, 18);
    private readonly TextBlock _error = new() { FontSize = 15, Foreground = new SolidColorBrush(Color.FromRgb(0xF0, 0x95, 0x95)), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 0) };

    public LockWindow()
    {
        Title = "Club";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        WindowState = WindowState.Maximized;
        Topmost = true;
        ShowInTaskbar = false;
        Background = new LinearGradientBrush(Color.FromRgb(0x0F, 0x11, 0x15), Color.FromRgb(0x1E, 0x1B, 0x4B), 60);
        _loginButton.Padding = new Thickness(10);
        _loginButton.Margin = new Thickness(0, 18, 0, 0);
        _loginButton.IsDefault = true;
        _loginButton.Focusable = true;

        var form = new StackPanel { Width = 340 };
        var card = new Border
        {
            Child = form, Background = Ui.Brush(0x18, 0x1B, 0x21, 0xCC), CornerRadius = new CornerRadius(14),
            Padding = new Thickness(28, 18, 28, 24), BorderBrush = Ui.Border, BorderThickness = new Thickness(1),
            HorizontalAlignment = HorizontalAlignment.Center
        };
        form.Children.Add(Label("Логін"));
        form.Children.Add(_login);
        form.Children.Add(Label("Пароль"));
        form.Children.Add(_password);
        form.Children.Add(_loginButton);
        form.Children.Add(_error);

        var panel = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        panel.Children.Add(_clock);
        panel.Children.Add(new TextBlock { Text = "Робоче місце вільне", FontSize = 40, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center });
        panel.Children.Add(new TextBlock { Text = "Увійдіть у свій обліковий запис або зверніться до адміністратора", FontSize = 18, Foreground = Brushes.LightGray, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 10, 0, 28) });
        panel.Children.Add(card);
        panel.Children.Add(_note);
        Content = panel;

        _loginButton.Click += async (_, _) => await LoginAsync();

        var tick = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        tick.Tick += (_, _) => _clock.Text = DateTime.Now.ToString("HH:mm");
        tick.Start();
        _clock.Text = DateTime.Now.ToString("HH:mm");

        // Якщо користувач переключився на інше вікно — повертаємо екран блокування наверх
        Deactivated += (_, _) =>
        {
            if (IsVisible) Dispatcher.InvokeAsync(() => { Topmost = true; Activate(); });
        };
    }

    private static TextBlock Label(string text) =>
        new() { Text = text, FontSize = 14, Foreground = Brushes.LightGray, Margin = new Thickness(0, 10, 0, 4) };

    private async Task LoginAsync()
    {
        if (string.IsNullOrWhiteSpace(_login.Text) || _password.Password.Length == 0)
        {
            _error.Text = "Введіть логін і пароль";
            return;
        }

        _loginButton.IsEnabled = false;
        _error.Text = "Перевірка…";
        var result = await AgentClient.SendAsync(new ShellRequest("login", _login.Text.Trim(), _password.Password));
        _loginButton.IsEnabled = true;
        _password.Clear();

        // Якщо вхід успішний — агент надішле стан "розблоковано", і це вікно сховається само
        _error.Text = result.Ok ? "" : result.Error ?? "Помилка входу";
    }

    public void ShowLocked(string? note)
    {
        _note.Text = note ?? "";
        if (!IsVisible)
        {
            // Нове блокування — очищаємо форму від даних попереднього клієнта
            _login.Clear();
            _password.Clear();
            _error.Text = "";
            Show();
        }
        WindowState = WindowState.Maximized;
        Activate();
        Keyboard.Focus(_login);
    }

    public void Unlock() => Hide();

    // Закрити вікно не можна — тільки сховати (коли починається сеанс)
    protected override void OnClosing(CancelEventArgs e)
    {
        e.Cancel = true;
        base.OnClosing(e);
    }
}
