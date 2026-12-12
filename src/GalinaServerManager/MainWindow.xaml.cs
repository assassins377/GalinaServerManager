using System.Reflection;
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
        foreach (var button in new Button[] { ActionButton1, ActionButton2, ActionButton3, ActionButton4, ActionButton5, ActionButton6, ActionButton7, ActionButton8, ActionButton9, ActionButton10, ActionButton11 })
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
                KeyBox.Text.Trim(), command);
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

    private async void RefreshStats_Click(object sender, RoutedEventArgs e)
    {
        await RunToAsync(StatsText, "printf 'LOAD\\n'; uptime; printf '\\nMEMORY\\n'; free -h; printf '\\nDISK\\n'; df -h /");
    }

    private async void RefreshService_Click(object sender, RoutedEventArgs e)
    {
        await RunToAsync(ServiceText, "systemctl show 7dtd -p LoadState -p ActiveState -p SubState -p MainPID");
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
}
