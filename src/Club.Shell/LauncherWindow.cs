using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Club.Shared;

namespace Club.Shell;

/// <summary>
/// Вітрина дозволених програм: адміністратор задає каталог у панелі,
/// клієнт запускає програми звідси однією кнопкою. Плитки показують справжні значки
/// програм (з .exe); якщо програм багато, є пошук за назвою.
/// </summary>
public class LauncherWindow : Window
{
    private static LauncherWindow? _instance;
    private static List<AppInfo> _apps = [];
    private static readonly Dictionary<string, ImageSource?> IconCache = new(StringComparer.OrdinalIgnoreCase);

    private readonly WrapPanel _tiles = new() { Margin = new Thickness(12) };
    private readonly TextBox _search = Ui.Input(new TextBox { FontSize = 14, Padding = new Thickness(8, 5, 8, 5), Width = 240 });

    private LauncherWindow()
    {
        Title = "Програми клубу";
        Width = 760;
        Height = 520;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = Ui.Bg;
        Ui.DarkTitleBar(this);

        var title = new TextBlock { Text = "Програми", FontSize = 22, FontWeight = FontWeights.SemiBold, Foreground = Ui.Text, VerticalAlignment = VerticalAlignment.Center };
        var searchHint = new TextBlock { Text = "Пошук…", Foreground = Ui.Muted, FontSize = 14, Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
        var searchBox = new Grid { HorizontalAlignment = HorizontalAlignment.Right };
        searchBox.Children.Add(_search);
        searchBox.Children.Add(searchHint);
        _search.TextChanged += (_, _) =>
        {
            searchHint.Visibility = _search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            Render();
        };

        var header = new DockPanel { Margin = new Thickness(24, 18, 24, 4) };
        DockPanel.SetDock(searchBox, Dock.Right);
        header.Children.Add(searchBox);
        header.Children.Add(title);

        var root = new DockPanel();
        DockPanel.SetDock(header, Dock.Top);
        root.Children.Add(header);
        root.Children.Add(new ScrollViewer { Content = _tiles, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Margin = new Thickness(12, 0, 12, 12) });
        Content = root;

        // Esc ховає вітрину; Enter запускає першу знайдену програму
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) Hide();
            if (e.Key == Key.Enter && Filtered().FirstOrDefault() is { } first) Launch(first);
        };
        Render();
    }

    public static void SetApps(List<AppInfo> apps)
    {
        _apps = apps;
        _instance?.Render();
    }

    public static void ShowLauncher()
    {
        _instance ??= new LauncherWindow();
        _instance._search.Text = "";
        _instance.Render();
        _instance.Show();
        _instance.Activate();
        _instance._search.Focus();
    }

    public static void HideIfOpen() => _instance?.Hide();

    private IEnumerable<AppInfo> Filtered()
    {
        var q = _search.Text.Trim();
        return _apps
            .Where(a => q.Length == 0 || a.Name.Contains(q, StringComparison.CurrentCultureIgnoreCase))
            .OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase);
    }

    private void Render()
    {
        _tiles.Children.Clear();
        if (_apps.Count == 0)
        {
            _tiles.Children.Add(Note("Адміністратор ще не додав жодної програми"));
            return;
        }

        var list = Filtered().ToList();
        if (list.Count == 0) _tiles.Children.Add(Note("Нічого не знайдено"));

        foreach (var app in list)
        {
            var content = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            var icon = AppIcon(app.Path);
            if (icon != null)
                content.Children.Add(new Image { Source = icon, Width = 40, Height = 40, Margin = new Thickness(0, 0, 0, 8) });
            else
                content.Children.Add(new Border
                {
                    Width = 40, Height = 40, CornerRadius = new CornerRadius(10), Background = Ui.Accent, Margin = new Thickness(0, 0, 0, 8),
                    Child = new TextBlock { Text = app.Name.Length > 0 ? app.Name[..1].ToUpperInvariant() : "?", Foreground = Brushes.White, FontSize = 20, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
                });
            content.Children.Add(new TextBlock { Text = app.Name, FontSize = 14, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, MaxWidth = 140 });

            var tile = Ui.Button("", Ui.Kind.Normal, 14);
            tile.Content = content;
            tile.Width = 160;
            tile.Height = 120;
            tile.Margin = new Thickness(8);
            tile.ToolTip = app.Path;
            tile.Click += (_, _) => Launch(app);
            _tiles.Children.Add(tile);
        }
    }

    private static TextBlock Note(string text) =>
        new() { Text = text, Foreground = Ui.Muted, FontSize = 16, Margin = new Thickness(12) };

    private void Launch(AppInfo app)
    {
        try
        {
            Process.Start(new ProcessStartInfo(app.Path)
            {
                UseShellExecute = true,
                WorkingDirectory = Path.GetDirectoryName(app.Path) ?? ""
            });
            Hide();
            Toasts.Notify($"Запускається «{app.Name}»", "Великі програми й ігри можуть відкриватися до хвилини.", Toasts.Kind.Ok, 5);
        }
        catch (Exception ex)
        {
            Toasts.Notify($"Не вдалося запустити «{app.Name}»", ex.Message + " Зверніться до адміністратора.", Toasts.Kind.Error, 12);
        }
    }

    // ---------- Значок програми з .exe ----------

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SHFILEINFO
    {
        public IntPtr hIcon;
        public int iIcon;
        public uint dwAttributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szDisplayName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string szTypeName;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SHGetFileInfo(string path, uint attributes, ref SHFILEINFO info, uint size, uint flags);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr icon);

    private static ImageSource? AppIcon(string path)
    {
        if (IconCache.TryGetValue(path, out var cached)) return cached;
        ImageSource? result = null;
        try
        {
            if (File.Exists(path))
            {
                var info = new SHFILEINFO();
                const uint SHGFI_ICON = 0x100, SHGFI_LARGEICON = 0x0;
                SHGetFileInfo(path, 0, ref info, (uint)Marshal.SizeOf<SHFILEINFO>(), SHGFI_ICON | SHGFI_LARGEICON);
                if (info.hIcon != IntPtr.Zero)
                {
                    var bitmap = Imaging.CreateBitmapSourceFromHIcon(info.hIcon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                    bitmap.Freeze();
                    DestroyIcon(info.hIcon);
                    result = bitmap;
                }
            }
        }
        catch { /* немає значка — буде літера */ }
        IconCache[path] = result;
        return result;
    }

    // Закриття вікна лише ховає його — вітрину можна відкрити знову кнопкою «Програми»
    protected override void OnClosing(CancelEventArgs e)
    {
        e.Cancel = true;
        Hide();
        base.OnClosing(e);
    }
}
