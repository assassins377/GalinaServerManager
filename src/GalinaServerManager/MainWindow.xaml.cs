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
        ItemsList.ItemsSource = _items;
        PoiList.ItemsSource = _pois;
        FilterItems();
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
            Clipboard.SetText(item.Command);
            FooterText.Text = $"Скопировано: {item.Command}";
        }
    }

    private void PoiList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (PoiList.SelectedItem is PoiEntry poi)
        {
            string command = $"teleport {poi.X} {poi.Y} {poi.Z}";
            Clipboard.SetText(command);
            FooterText.Text = $"Скопировано: {command}";
        }
    }

    private async Task RunToAsync(TextBox output, string command)
    {
        output.Text = "Выполняется запрос...";
        try
        {
            output.Text = await SshClient.RunAsync(HostBox.Text.Trim(), UserBox.Text.Trim(),
                KeyBox.Text.Trim(), command);
            if (string.IsNullOrWhiteSpace(output.Text)) output.Text = "(пустой ответ)";
            StatusText.Text = "● SSH подключён";
            ConnectionText.Text = $"{UserBox.Text}@{HostBox.Text}";
        }
        catch (Exception ex)
        {
            output.Text = ex.Message;
            StatusText.Text = "● Нет подключения";
            ConnectionText.Text = "Проверь ключ и known_hosts";
        }
    }

    private async void CheckConnection_Click(object sender, RoutedEventArgs e)
    {
        await RunToAsync(ServiceText, "printf 'SSH OK\\n'; hostname; uptime");
    }

    private async void RefreshStats_Click(object sender, RoutedEventArgs e)
    {
        await RunToAsync(StatsText, "printf 'LOAD\\n'; uptime; printf '\\nMEMORY\\n'; free -h; printf '\\nDISK\\n'; df -h /opt");
    }

    private async void RefreshService_Click(object sender, RoutedEventArgs e)
    {
        await RunToAsync(ServiceText, "systemctl status 7dtd --no-pager -l");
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
