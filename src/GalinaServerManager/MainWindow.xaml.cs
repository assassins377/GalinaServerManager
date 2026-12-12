using System.Globalization;
using System.Windows.Media;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using System.IO;
using System.Text.Json;
using Microsoft.Win32;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace GalinaServerManager;

public partial class MainWindow : Window
{
    private readonly ObservableCollection<ItemEntry> _items = new();
    private readonly List<ItemEntry> _allItems =
    [
        new("Оружие", "АК-47", "giveself gunMGT1AK47 6 1"),
        new("Оружие", "M60", "giveself gunMGT3M60 6 1"),
        new("Оружие", "Снайперская винтовка", "giveself gunRifleT3SniperRifle 6 1"),
        new("Оружие", "Автоматический дробовик", "giveself gunShotgunT3AutoShotgun 6 1"),
        new("Инструменты", "Бензопила", "giveself meleeToolAxeT3Chainsaw 6 1"),
        new("Инструменты", "Бур", "giveself meleeToolPickT3Auger 6 1"),
        new("Ресурсы", "Дерево (1000)", "giveself resourceWood 1 1000"),
        new("Ресурсы", "Камень (1000)", "giveself resourceRockSmall 1 1000"),
        new("Ресурсы", "Сталь (100)", "giveself resourceForgedSteel 1 100"),
        new("Транспорт", "Мотоцикл", "giveself vehicleMotorcyclePlaceable 1 1"),
        new("Транспорт", "4×4", "giveself vehicle4x4TruckPlaceable 1 1"),
        new("Транспорт", "Гирокоптер", "giveself vehicleGyrocopterPlaceable 1 1")
    ];
    private readonly ObservableCollection<PoiEntry> _pois =
    [
        new("Череп 1", -981, 56, -530),
        new("Череп 2", 1385, 99, 410),
        new("Череп 3", 459, 70, -2694),
        new("Череп 4", -2899, 63, -524),
        new("Рука 1", -2043, 50, 2533),
        new("Рука 2", -1715, 47, 438),
        new("Врата хранилища", -384, 20, 1152),
        new("Вентиляционная станция", -384, 18, 896)
    ];

    public MainWindow()
    {
        InitializeComponent();
        FooterText.Text = IdleFooter;
        ItemsList.ItemsSource = _items;
        PoiList.ItemsSource = _pois;
        FilterItems();
        LoadProfile();
        _monitorTimer.Tick += async (_, _) => { if (AutoRefresh.IsChecked == true && !_busy) await RefreshDashboardAsync(); };
        _monitorTimer.Start();
        Closed += (_, _) => { _monitorTimer.Stop(); _lifetime.Cancel(); };
    }

    private void FilterItems()
    {
        if (_items is null || ItemSearch is null) return;
        var query = ItemSearch.Text.Trim();
        _items.Clear();
        foreach (var item in _allItems.Where(i => string.IsNullOrEmpty(query) ||
                 i.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                 i.Category.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                 i.Command.Contains(query, StringComparison.OrdinalIgnoreCase)))
            _items.Add(item);
    }

    private void ItemSearch_TextChanged(object sender, TextChangedEventArgs e) => FilterItems();

    private void ItemsList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (ItemsList.SelectedItem is ItemEntry item)
        {
            CopyCommand(item.Command);
        }
    }

    private void PoiList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (PoiList.SelectedItem is PoiEntry poi)
        {
            string command = $"teleport {poi.X} {poi.Y} {poi.Z}";
            CopyCommand(command);
        }
    }

    private static string IdleFooter
    {
        get
        {
            var version = typeof(MainWindow).Assembly.GetName().Version?.ToString(3) ?? "unknown";
            return $"Galina Server Manager • v{version} • Только чтение: без опасных команд остановки и удаления";
        }
    }

    private void CopyCommand(string command)
    {
        try
        {
            Clipboard.SetText(command);
            if (!_busy) FooterText.Text = $"{IdleFooter} • Скопировано";
        }
        catch (ExternalException)
        {
            MessageBox.Show(this, "Не удалось записать команду в буфер обмена. Повторите попытку.", "Буфер обмена", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private sealed record Profile(string Host, string User, string KeyPath);
    private static string ProfilePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GalinaServerManager", "profile.json");
    private void LoadProfile()
    {
        try {
            if (!File.Exists(ProfilePath)) return;
            var profile = JsonSerializer.Deserialize<Profile>(File.ReadAllText(ProfilePath));
            if (profile is null) return;
            HostBox.Text = profile.Host; UserBox.Text = profile.User; KeyBox.Text = profile.KeyPath;
        } catch (Exception ex) { SettingsResult.Text = "Ошибка чтения профиля: " + ex.Message; }
    }
    private void SaveProfile_Click(object sender, RoutedEventArgs e)
    {
        try {
            Directory.CreateDirectory(Path.GetDirectoryName(ProfilePath)!);
            File.WriteAllText(ProfilePath, JsonSerializer.Serialize(new Profile(HostBox.Text.Trim(), UserBox.Text.Trim(), KeyBox.Text.Trim())));
            SettingsResult.Text = "Профиль сохранён. Содержимое ключа не сохраняется.";
        } catch (Exception ex) { SettingsResult.Text = ex.Message; }
    }
    private void ChooseKey_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Title = "Выберите приватный SSH-ключ", CheckFileExists = true, Filter = "Все файлы|*" };
        if (dialog.ShowDialog(this) == true) KeyBox.Text = dialog.FileName;
    }
    private async void CheckPermissions_Click(object sender, RoutedEventArgs e)
    {
        await RunToAsync(SettingsResult, "id; for f in /opt/7dtd/server.log /var/log/7dtd/performance.log; do if test -r \"$f\"; then echo \"READ OK: $f\"; else echo \"NO READ ACCESS OR MISSING: $f\"; fi; done; systemctl show 7dtd -p ActiveState -p SubState; echo JOURNAL_CHECK; journalctl -u 7dtd.service -n 1 --no-pager");
    }
    private bool _busy;
    private void SetBusy(bool busy)
    {
        _busy = busy;
        foreach (var button in new Button[] { ActionButton1, ActionButton2, ActionButton3, ActionButton4, ActionButton5, ActionButton6, ActionButton7, ActionButton8, ActionButton9, ActionButton10, ActionButton11, UcInfoButton, UcConfigButton, UcLogButton })
            button.IsEnabled = !busy;
        HostBox.IsEnabled = UserBox.IsEnabled = KeyBox.IsEnabled = !busy;
        FooterText.Text = busy ? "Выполняется SSH-запрос (до 25 секунд)..." : IdleFooter;
    }
    private async Task RunToAsync(TextBox output, string command)
    {
        if (_busy) return;
        SetBusy(true);
        output.Text = "Выполняется запрос...";
        try
        {
            var result = await SshClient.RunAsync(HostBox.Text.Trim(), UserBox.Text.Trim(),
                KeyBox.Text.Trim(), command, _lifetime.Token);
            output.Text = string.Join("\n", new[] { result.Stdout, string.IsNullOrEmpty(result.Stderr) ? "" : "stderr: " + result.Stderr, result.ExitCode == 0 ? "" : $"Код завершения: {result.ExitCode}" }.Where(x => !string.IsNullOrEmpty(x)));
            if (string.IsNullOrWhiteSpace(output.Text)) output.Text = "(пустой ответ)";
            StatusText.Text = result.ExitCode == 255 ? "● Ошибка SSH" : "● SSH доступен";
            if (result.ExitCode == 255) output.Text += "\nПроверь пользователя, ключ, known_hosts и Fail2Ban.";
            ConnectionText.Text = $"{UserBox.Text}@{HostBox.Text}";
        }
        catch (Exception ex)
        {
            output.Text = ex.Message;
            StatusText.Text = "● SSH: состояние неизвестно";
            ConnectionText.Text = "Проверь пользователя, ключ и права доступа";
        }
        finally { SetBusy(false); }
    }

    private async void CheckConnection_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        await RunToAsync(SettingsResult, "printf 'SSH OK\\n'; hostname; uptime");
        ServiceText.Text = SettingsResult.Text;
    }

    private readonly DispatcherTimer _monitorTimer = new() { Interval = TimeSpan.FromSeconds(5) };
    private readonly CancellationTokenSource _lifetime = new();
    private readonly List<(double Cpu, double Ram, double Swap)> _history = new();
    private string? _monitorTarget;
    private const string MonitorCommand = """
        set -e
        export LC_ALL=C
        awk '/^cpu / {print "CPU1", $2,$3,$4,$5,$6,$7,$8,$9; exit}' /proc/stat
        sleep 1
        awk '/^cpu / {print "CPU2", $2,$3,$4,$5,$6,$7,$8,$9; exit}' /proc/stat
        awk '/^(MemTotal|MemAvailable|SwapTotal|SwapFree):/ {print $1,$2}' /proc/meminfo
        echo SERVICE
        systemctl show 7dtd.service -p LoadState -p ActiveState -p SubState -p MainPID -p ActiveEnterTimestamp
        echo DISK
        df -h /
        echo LOAD
        uptime
        """;

    private async void RefreshStats_Click(object sender, RoutedEventArgs e) => await RefreshDashboardAsync();

    private async Task RefreshDashboardAsync()
    {
        if (_busy || _lifetime.IsCancellationRequested) return;
        var host = HostBox.Text.Trim();
        var user = UserBox.Text.Trim();
        var key = KeyBox.Text.Trim();
        if (string.IsNullOrEmpty(host) || string.IsNullOrEmpty(user))
        {
            AutoRefresh.IsChecked = false;
            DashboardStatus.Text = "Заполни адрес и пользователя в настройках.";
            return;
        }
        var target = user + "@" + host + "|" + key;
        if (_monitorTarget != target)
        {
            _monitorTarget = target;
            _history.Clear();
            CpuValue.Text = RamValue.Text = SwapValue.Text = "—";
            DrawHistory();
        }
        SetBusy(true);
        try
        {
            var result = await SshClient.RunAsync(host, user, key, MonitorCommand, _lifetime.Token);
            StatusText.Text = result.ExitCode == 255 ? "● Ошибка SSH" : "● SSH доступен";
            ConnectionText.Text = user + "@" + host;
            if (result.ExitCode != 0) throw new IOException($"Код {result.ExitCode}: {result.Stderr}\n{result.Stdout}");
            var lines = result.Stdout.Split('\n').Select(s => s.Trim()).ToArray();
            double[] Cpu(string prefix) => lines.Single(s => s.StartsWith(prefix + " ")).Split(' ', StringSplitOptions.RemoveEmptyEntries).Skip(1).Select(s => double.Parse(s, CultureInfo.InvariantCulture)).ToArray();
            double Mem(string prefix) => double.Parse(lines.Single(s => s.StartsWith(prefix + ":")).Split(' ', StringSplitOptions.RemoveEmptyEntries)[1], CultureInfo.InvariantCulture);
            var a = Cpu("CPU1"); var b = Cpu("CPU2");
            var total = b.Sum() - a.Sum();
            if (total <= 0 || a.Length != 8 || b.Length != 8) throw new IOException("Некорректные счётчики CPU.");
            var cpu = Math.Clamp(100 * (1 - (b[3] + b[4] - a[3] - a[4]) / total), 0, 100);
            var ram = Math.Clamp(100 * (1 - Mem("MemAvailable") / Mem("MemTotal")), 0, 100);
            var swapTotal = Mem("SwapTotal");
            var swap = swapTotal > 0 ? Math.Clamp(100 * (1 - Mem("SwapFree") / swapTotal), 0, 100) : 0;
            CpuValue.Text = $"{cpu:F1}%";
            RamValue.Text = $"{ram:F1}%";
            SwapValue.Text = swapTotal > 0 ? $"{swap:F1}%" : "—";
            _history.Add((cpu, ram, swap));
            if (_history.Count > 60) _history.RemoveAt(0);
            DrawHistory();
            var service = Array.IndexOf(lines, "SERVICE");
            var disk = Array.IndexOf(lines, "DISK");
            if (service < 0 || disk <= service) throw new IOException("Не получен статус службы.");
            ServiceText.Text = string.Join("\n", lines.Skip(service + 1).Take(disk - service - 1));
            UpdateGameState(ServiceText.Text);
            StatsText.Text = $"CPU: {cpu:F1}%   RAM: {ram:F1}%   SWAP: {(swapTotal > 0 ? $"{swap:F1}%" : "не настроен")}\n" + string.Join("\n", lines.Skip(disk + 1));
            DashboardStatus.Text = $"Обновлено: {DateTime.Now:HH:mm:ss} • {_history.Count}/60 измерений" + (string.IsNullOrWhiteSpace(result.Stderr) ? "" : "\n" + result.Stderr);
        }
        catch (Exception ex)
        {
            AutoRefresh.IsChecked = false;
            UpdateGameState("");
            DashboardStatus.Text = "Автообновление остановлено. Данные могут быть устаревшими: " + ex.Message;
        }
        finally { SetBusy(false); }
    }

    private void UpdateGameState(string output)
    {
        var lines = output.Split('\n').Select(s => s.Trim()).ToArray();
        string Value(string key) => lines.FirstOrDefault(s => s.StartsWith(key + "=", StringComparison.Ordinal))?.Substring(key.Length + 1) ?? "";
        var state = Value("ActiveState");
        GameState.Text = Value("LoadState") == "not-found" ? "Служба не найдена" : state switch
        {
            "active" => "Служба активна",
            "inactive" => "Служба остановлена",
            "failed" => "Ошибка службы",
            "activating" => "Запуск службы",
            "deactivating" => "Остановка службы",
            _ => "Состояние неизвестно"
        };
        GameState.Foreground = new SolidColorBrush(state == "active" ? Color.FromRgb(49,85,67) : state == "failed" ? Color.FromRgb(165,54,54) : Color.FromRgb(104,109,101));
        var since = Value("ActiveEnterTimestamp");
        GameSince.Text = state == "active" && !string.IsNullOrWhiteSpace(since) ? "Активна с: " + since : "Время запуска неизвестно";
    }

    private void DrawHistory()
    {
        PointCollection Points(Func<(double Cpu, double Ram, double Swap), double> select) =>
            new(_history.Select((sample, index) => new Point(index * 600.0 / 59, 100 - select(sample))));
        CpuLine.Points = Points(s => s.Cpu);
        RamLine.Points = Points(s => s.Ram);
        SwapLine.Points = Points(s => s.Swap);
    }

    private async void RefreshService_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        await RunToAsync(ServiceText, "systemctl show 7dtd -p LoadState -p ActiveState -p SubState -p MainPID -p ActiveEnterTimestamp");
        UpdateGameState(ServiceText.Text);
    }

    private async void RecentPlayers_Click(object sender, RoutedEventArgs e)
    {
        await RunToAsync(PlayersText, "grep -iE 'player connected|player disconnected|auth successful|joined|left the game' /opt/7dtd/server.log | tail -n 40 || true");
    }

    private async void ServerLog_Click(object sender, RoutedEventArgs e)
    {
        await RunToAsync(LogsText, "tail -n 80 /opt/7dtd/server.log");
    }

    private async void SystemLog_Click(object sender, RoutedEventArgs e)
    {
        await RunToAsync(LogsText, "journalctl -u 7dtd.service -n 80 --no-pager");
    }

    private async void PerformanceLog_Click(object sender, RoutedEventArgs e)
    {
        await RunToAsync(LogsText, "tail -n 80 /var/log/7dtd/performance.log");
    }
    private async void UcInfo_Click(object sender, RoutedEventArgs e) =>
        await RunToAsync(UcOutput, "cat /opt/7dtd/Mods/TLL_Undercity/ModInfo.xml; ls -lh /opt/7dtd/Mods/TLL_Undercity/Undercity.dll");
    private async void UcConfig_Click(object sender, RoutedEventArgs e) =>
        await RunToAsync(UcOutput, "cat /opt/7dtd/Mods/TLL_Undercity/undercity_config.txt");
    private async void UcLog_Click(object sender, RoutedEventArgs e) =>
        await RunToAsync(UcOutput, "bash -o pipefail -c 'grep -F \"[Undercity]\" /opt/7dtd/server.log | tail -n 150'");
    private void UcStatusCopy_Click(object sender, RoutedEventArgs e) => CopyCommand("undercity status");
    private void UcPerfCopy_Click(object sender, RoutedEventArgs e) => CopyCommand("undercity perf");
    private void UcVentCopy_Click(object sender, RoutedEventArgs e) => CopyCommand("undercity vent");
}
