using System.Text.RegularExpressions;
using Pairadise.Models;
using Windows.Devices.Bluetooth;
using Windows.Devices.Enumeration;

namespace Pairadise.Services;

public sealed class BluetoothService
{
    const string PropAddress = "System.Devices.Aep.DeviceAddress";
    const string PropConnected = "System.Devices.Aep.IsConnected";
    static readonly string[] Props = { PropAddress, PropConnected };
    static readonly Regex MacRx = new(@"([0-9A-Fa-f]{2}(?::[0-9A-Fa-f]{2}){5})");

    readonly NicknameStore _nicknames;
    public BluetoothService(NicknameStore nicknames) => _nicknames = nicknames;

    /// <summary>Devices Windows currently has paired (classic + LE, de-duplicated by MAC).</summary>
    public Task<List<BtDevice>> GetPairedAsync() => ScanAsync(paired: true);

    /// <summary>
    /// Live discovery of unpaired devices in range. Windows' one-shot scan waits ~30s before returning
    /// anything, which outlasts a controller's pairing mode, so results are streamed as they appear.
    /// `found` is called on a background thread, once per device address.
    /// </summary>
    public IDisposable WatchNearby(Action<BtDevice> found)
    {
        var watchers = new List<DeviceWatcher>();
        var seen = new System.Collections.Concurrent.ConcurrentDictionary<string, byte>(StringComparer.OrdinalIgnoreCase);
        var unnamed = new System.Collections.Concurrent.ConcurrentDictionary<string, byte>();

        void Emit(DeviceInformation info)
        {
            var address = NormalizeAddress(info);
            if (address == null || string.IsNullOrWhiteSpace(info.Name)) return;
            if (info.Pairing.IsPaired) return;
            if (!seen.TryAdd(address, 0)) return;
            found(new BtDevice
            {
                Id = info.Id,
                Address = address,
                WindowsName = info.Name,
                IsPaired = false,
                Nickname = _nicknames.Get(address),
            });
        }

        foreach (var selector in new[]
        {
            BluetoothDevice.GetDeviceSelectorFromPairingState(false),
            BluetoothLEDevice.GetDeviceSelectorFromPairingState(false),
        })
        {
            var w = DeviceInformation.CreateWatcher(selector, Props);
            w.Added += (_, info) =>
            {
                if (string.IsNullOrWhiteSpace(info.Name)) unnamed[info.Id] = 0;
                else Emit(info);
            };
            // Names often arrive a moment after the device itself.
            w.Updated += async (_, update) =>
            {
                if (!unnamed.ContainsKey(update.Id)) return;
                try
                {
                    var info = await DeviceInformation.CreateFromIdAsync(update.Id, Props);
                    if (!string.IsNullOrWhiteSpace(info.Name)) { unnamed.TryRemove(update.Id, out byte _removed); Emit(info); }
                }
                catch { }
            };
            try { w.Start(); watchers.Add(w); } catch { }
        }

        return new Disposer(() =>
        {
            foreach (var w in watchers)
                try { if (w.Status is DeviceWatcherStatus.Started or DeviceWatcherStatus.EnumerationCompleted) w.Stop(); } catch { }
        });
    }

    sealed class Disposer : IDisposable
    {
        Action? _a;
        public Disposer(Action a) => _a = a;
        public void Dispose() => Interlocked.Exchange(ref _a, null)?.Invoke();
    }

    async Task<List<BtDevice>> ScanAsync(bool paired)
    {
        var selectors = new[]
        {
            BluetoothDevice.GetDeviceSelectorFromPairingState(paired),
            BluetoothLEDevice.GetDeviceSelectorFromPairingState(paired),
        };

        var byAddress = new Dictionary<string, BtDevice>(StringComparer.OrdinalIgnoreCase);
        foreach (var selector in selectors)
        {
            DeviceInformationCollection infos;
            try { infos = await DeviceInformation.FindAllAsync(selector, Props); }
            catch { continue; }

            foreach (var info in infos)
            {
                var address = NormalizeAddress(info);
                if (address == null) continue;

                bool connected = info.Properties.TryGetValue(PropConnected, out var c) && c is true;
                var name = string.IsNullOrWhiteSpace(info.Name) ? "Unknown device" : info.Name;

                if (byAddress.TryGetValue(address, out var existing))
                {
                    // Prefer the entry that reports connected / has a real name.
                    if (!existing.IsConnected && connected) { /* replaced below */ }
                    else continue;
                }

                byAddress[address] = new BtDevice
                {
                    Id = info.Id,
                    Address = address,
                    WindowsName = name,
                    IsPaired = paired,
                    IsConnected = connected,
                    Nickname = _nicknames.Get(address),
                };
            }
        }

        return byAddress.Values
            .OrderByDescending(d => d.IsConnected)
            .ThenBy(d => d.DisplayName, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    static string? NormalizeAddress(DeviceInformation info)
    {
        if (info.Properties.TryGetValue(PropAddress, out var v) && v is string s && s.Length > 0)
        {
            var m = MacRx.Match(s);
            if (m.Success) return m.Value.ToUpperInvariant();
            // Some builds return it without colons.
            var hex = Regex.Replace(s, "[^0-9A-Fa-f]", "");
            if (hex.Length == 12)
                return string.Join(":", Enumerable.Range(0, 6).Select(i => hex.Substring(i * 2, 2))).ToUpperInvariant();
        }
        // Fall back to the last MAC embedded in the device id.
        var matches = MacRx.Matches(info.Id);
        return matches.Count > 0 ? matches[^1].Value.ToUpperInvariant() : null;
    }

    public async Task<(bool ok, string message)> UnpairAsync(BtDevice device)
    {
        try
        {
            // Remove every Windows entry for this MAC (classic + LE twins) so no stale record survives.
            bool any = false;
            string? failure = null;
            foreach (var selector in new[]
            {
                BluetoothDevice.GetDeviceSelectorFromPairingState(true),
                BluetoothLEDevice.GetDeviceSelectorFromPairingState(true),
            })
            {
                var infos = await DeviceInformation.FindAllAsync(selector, Props);
                foreach (var info in infos)
                {
                    if (NormalizeAddress(info) != device.Address) continue;
                    any = true;
                    var r = await info.Pairing.UnpairAsync();
                    if (r.Status != DeviceUnpairingResultStatus.Unpaired &&
                        r.Status != DeviceUnpairingResultStatus.AlreadyUnpaired)
                        failure = r.Status.ToString();
                }
            }
            if (!any) return (true, "Already removed.");
            return failure == null ? (true, "Removed.") : (false, $"Windows refused to remove it ({failure}).");
        }
        catch (Exception ex) { return (false, ex.Message); }
    }

    public async Task<(bool ok, string message)> PairAsync(BtDevice device)
    {
        try
        {
            var info = await DeviceInformation.CreateFromIdAsync(device.Id);
            if (info.Pairing.IsPaired) return (true, "Already paired.");

            var custom = info.Pairing.Custom;
            custom.PairingRequested += (_, args) => args.Accept();
            var pairTask = custom.PairAsync(
                DevicePairingKinds.ConfirmOnly | DevicePairingKinds.ConfirmPinMatch,
                DevicePairingProtectionLevel.Default).AsTask();
            if (await Task.WhenAny(pairTask, Task.Delay(TimeSpan.FromSeconds(45))) != pairTask)
                return (false, "Timed out waiting for the device. It may be asking for confirmation on its own screen.");
            var result = await pairTask;

            return result.Status is DevicePairingResultStatus.Paired or DevicePairingResultStatus.AlreadyPaired
                ? (true, "Paired.")
                : (false, $"Pairing failed ({result.Status}).");
        }
        catch (Exception ex) { return (false, ex.Message); }
    }

}
