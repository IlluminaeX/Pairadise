using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Data;
using System.Windows.Threading;
using Pairadise.Models;
using Pairadise.Services;
using Pairadise.Services.Controllers;

namespace Pairadise;

public partial class MainWindow : Window
{
    readonly NicknameStore _nicknames = new();
    readonly HiddenStore _hidden = new();
    readonly BluetoothService _bt;
    readonly ControllerManager _ctl = new();
    readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(5) };
    readonly ObservableCollection<BtDevice> _nearby = new();
    List<BtDevice> _devices = new();
    IDisposable? _scan;
    CancellationTokenSource? _scanTimeout;
    bool _showHidden;
    int _busyOps;

    public MainWindow()
    {
        TitleBar.Apply(this);
        InitializeComponent();
        _bt = new BluetoothService(_nicknames);

        NearbyList.ItemsSource = _nearby;
        CollectionViewSource.GetDefaultView(_nearby).Filter = ShouldShow;

        _ctl.Activity += (addr, label) => Dispatcher.BeginInvoke(() => OnActivity(addr, label));
        _timer.Tick += async (_, _) => { if (_busyOps == 0) await RefreshAsync(quiet: true); };
        Loaded += async (_, _) => { await RefreshAsync(); _timer.Start(); };
        Closed += (_, _) => { _timer.Stop(); StopScan(); _ctl.Dispose(); };
    }

    static BtDevice DeviceOf(object sender) => (BtDevice)((FrameworkElement)sender).DataContext;

    void SetStatus(string text) => StatusText.Text = text;

    bool ShouldShow(object o) => o is BtDevice d && (_showHidden || !d.IsHidden);

    /// <summary>Re-apply the hidden filter and refresh the "Show hidden" button and empty-state text.</summary>
    void UpdateVisibility()
    {
        CollectionViewSource.GetDefaultView(PairedList.ItemsSource)?.Refresh();
        CollectionViewSource.GetDefaultView(_nearby).Refresh();

        int hiddenCount = _devices.Count(d => d.IsHidden) + _nearby.Count(d => d.IsHidden);
        HiddenBtn.Visibility = hiddenCount > 0 || _showHidden ? Visibility.Visible : Visibility.Collapsed;
        HiddenBtn.Content = _showHidden ? "Hide hidden" : $"Show hidden ({hiddenCount})";

        EmptyText.Visibility = _devices.Any(ShouldShow) ? Visibility.Collapsed : Visibility.Visible;
        NearbyEmpty.Visibility = _scan != null && !_nearby.Any(ShouldShow) ? Visibility.Visible : Visibility.Collapsed;
    }

    async Task RefreshAsync(bool quiet = false)
    {
        if (!quiet) SetStatus("Looking for paired devices…");
        RefreshBtn.IsEnabled = false;
        try
        {
            var devices = await _bt.GetPairedAsync();
            foreach (var d in devices) d.IsHidden = _hidden.Contains(d.Address);
            await Task.Run(() => _ctl.Refresh(devices));
            _devices = devices;

            PairedList.ItemsSource = devices;
            CollectionViewSource.GetDefaultView(devices).Filter = ShouldShow;
            UpdateVisibility();

            if (!quiet)
                SetStatus($"{devices.Count(ShouldShow)} paired device(s). Press a button on a controller to see which card it is.");
        }
        catch (Exception ex) { if (!quiet) SetStatus($"Couldn't read devices: {ex.Message}"); }
        finally { RefreshBtn.IsEnabled = true; }
    }

    async void Refresh_Click(object sender, RoutedEventArgs e) => await RefreshAsync();

    void ToggleHidden_Click(object sender, RoutedEventArgs e)
    {
        _showHidden = !_showHidden;
        UpdateVisibility();
    }

    void Hide_Click(object sender, RoutedEventArgs e)
    {
        var device = DeviceOf(sender);
        device.IsHidden = !device.IsHidden;
        _hidden.Set(device.Address, device.IsHidden);
        UpdateVisibility();
        SetStatus(device.IsHidden
            ? $"Hid {device.DisplayName}. Use \"Show hidden\" to bring it back."
            : $"{device.DisplayName} is visible again.");
    }

    void StopScan()
    {
        _scanTimeout?.Cancel();
        _scanTimeout = null;
        _scan?.Dispose();
        _scan = null;
        ScanBtn.Content = "Scan for new devices";
        UpdateVisibility();
    }

    async void Scan_Click(object sender, RoutedEventArgs e)
    {
        if (_scan != null) { StopScan(); SetStatus($"Stopped scanning. {_nearby.Count(ShouldShow)} device(s) found."); return; }

        _nearby.Clear();
        NearbyPanel.Visibility = Visibility.Visible;
        ScanBtn.Content = "Stop scanning";
        SetStatus("Scanning… devices appear here the moment Windows sees them.");

        _scan = _bt.WatchNearby(d => Dispatcher.BeginInvoke(() =>
        {
            if (_nearby.Any(n => n.Address == d.Address)) return;
            d.IsHidden = _hidden.Contains(d.Address);
            _nearby.Add(d);
            if (!d.IsHidden) SetStatus($"Found {d.DisplayName}.");
            UpdateVisibility();
        }));
        UpdateVisibility();

        var cts = _scanTimeout = new CancellationTokenSource();
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(90), cts.Token);
            StopScan();
            SetStatus($"Scan finished. {_nearby.Count(ShouldShow)} device(s) found.");
        }
        catch (TaskCanceledException) { }
    }

    async void Ping_Click(object sender, RoutedEventArgs e)
    {
        var device = DeviceOf(sender);
        await RunBusy(device, async () =>
        {
            SetStatus($"Pinging {device.DisplayName}…");
            SetStatus(await _ctl.PingAsync(device));
        });
    }

    void OnActivity(string? address, string label)
    {
        var device = address == null ? null : _devices.FirstOrDefault(d => d.Address == address);
        if (device == null)
        {
            SetStatus($"Input from {label}, but Windows doesn't say which card it belongs to. Use Ping instead.");
            return;
        }
        FlashActive(device);
    }

    async void FlashActive(BtDevice device)
    {
        int token = ++device.ActiveToken;
        device.Active = true;
        await Task.Delay(1500);
        if (token == device.ActiveToken) device.Active = false;
    }

    void Rename_Click(object sender, RoutedEventArgs e)
    {
        var device = DeviceOf(sender);
        var dlg = new RenameDialog(device.DisplayName, device.WindowsName) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        device.Nickname = dlg.Result;
        _nicknames.Set(device.Address, dlg.Result);
        SetStatus(string.IsNullOrWhiteSpace(dlg.Result)
            ? $"Nickname cleared for {device.WindowsName}."
            : $"Saved: {dlg.Result}");
    }

    async void Remove_Click(object sender, RoutedEventArgs e)
    {
        var device = DeviceOf(sender);
        var confirm = MessageBox.Show(this,
            $"Remove \"{device.DisplayName}\" from Windows?\n\nOnly this device is removed. Your nickname is kept.",
            "Remove device", MessageBoxButton.OKCancel, MessageBoxImage.Question);
        if (confirm != MessageBoxResult.OK) return;

        await RunBusy(device, async () =>
        {
            SetStatus($"Removing {device.DisplayName}…");
            var (ok, msg) = await _bt.UnpairAsync(device);
            SetStatus(ok ? $"{device.DisplayName}: {msg}" : $"Couldn't remove: {msg}");
        });
        await RefreshAsync();
    }

    async void PairNearby_Click(object sender, RoutedEventArgs e)
    {
        var device = DeviceOf(sender);
        StopScan();
        await RunBusy(device, async () =>
        {
            SetStatus($"Pairing {device.DisplayName}…");
            var (ok, msg) = await _bt.PairAsync(device);
            SetStatus(ok ? $"{device.DisplayName}: {msg}" : $"Couldn't pair: {msg}");
        });
        _nearby.Remove(device);
        await RefreshAsync();
    }

    async Task RunBusy(BtDevice device, Func<Task> work)
    {
        device.Busy = true;
        _busyOps++;
        try { await work(); }
        finally { device.Busy = false; _busyOps--; }
    }
}
