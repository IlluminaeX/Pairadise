using System.Text.RegularExpressions;
using HidSharp;
using Pairadise.Models;

namespace Pairadise.Services.Controllers;

/// <summary>
/// Talks to the controllers themselves: rumble "ping" and input detection, keyed by Bluetooth MAC
/// so it lines up with the device cards.
/// </summary>
public sealed class ControllerManager : IDisposable
{
    const int SonyVendorId = 0x054C;
    static readonly Regex PadName = new(@"xbox|gamepad|controller", RegexOptions.IgnoreCase);

    readonly Dictionary<string, SonyPad> _sony = new(StringComparer.OrdinalIgnoreCase);
    readonly object _lock = new();
    readonly XInputPads _xinput = new();
    string? _xinputOwner;        // MAC of the only non-Sony pad, when it's unambiguous

    /// <summary>Raised from a background thread. Address is null if the pad can't be matched to a card.</summary>
    public event Action<string?, string>? Activity;

    public ControllerManager()
    {
        _xinput.InputDetected += slot =>
        {
            var connected = _xinput.ConnectedSlots;
            string? addr = connected.Count == 1 ? _xinputOwner : null;
            Activity?.Invoke(addr, $"Xbox-style controller (slot {slot + 1})");
        };
    }

    /// <summary>Re-scan HID for connected Sony pads and refresh the XInput owner guess.</summary>
    public void Refresh(IReadOnlyList<BtDevice> pairedDevices)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        IEnumerable<HidDevice> hids;
        try { hids = DeviceList.Local.GetHidDevices(SonyVendorId).ToList(); }
        catch { hids = Array.Empty<HidDevice>(); }

        lock (_lock)
        {
            foreach (var hid in hids)
            {
                if (!SonyPad.IsSupported(hid, out bool dualSense)) continue;
                var mac = HidParent.FindBluetoothAddress(hid.DevicePath);
                if (mac == null) continue;                 // USB-connected: no Bluetooth identity
                seen.Add(mac);
                if (_sony.ContainsKey(mac)) continue;

                var pad = SonyPad.TryOpen(hid, mac, dualSense);
                if (pad == null) continue;
                pad.InputDetected += p => Activity?.Invoke(p.Address, p.Label);
                _sony[mac] = pad;
            }

            foreach (var gone in _sony.Keys.Where(k => !seen.Contains(k)).ToList())
            {
                _sony[gone].Dispose();
                _sony.Remove(gone);
            }

            var candidates = pairedDevices
                .Where(d => d.IsConnected && !_sony.ContainsKey(d.Address) && PadName.IsMatch(d.WindowsName))
                .ToList();
            _xinputOwner = candidates.Count == 1 ? candidates[0].Address : null;
        }

        foreach (var d in pairedDevices) d.CanPing = CanPing(d);
    }

    public bool CanPing(BtDevice d)
    {
        lock (_lock)
        {
            if (_sony.ContainsKey(d.Address)) return true;
            return d.IsConnected && _xinput.ConnectedSlots.Count > 0 && PadName.IsMatch(d.WindowsName);
        }
    }

    public async Task<string> PingAsync(BtDevice d)
    {
        SonyPad? pad;
        lock (_lock) _sony.TryGetValue(d.Address, out pad);

        if (pad != null)
        {
            try { await pad.PingAsync(); return $"Pinged {d.DisplayName}."; }
            catch (Exception ex) { return $"Couldn't ping {d.DisplayName}: {ex.Message}"; }
        }

        var slots = _xinput.ConnectedSlots;
        if (slots.Count == 0) return $"{d.DisplayName} isn't connected as a controller.";

        if (slots.Count == 1)
        {
            await _xinput.PingAsync(slots[0]);
            return $"Pinged {d.DisplayName}.";
        }

        // Several Xbox-style pads and no way to know which is which: buzz each in turn.
        foreach (var s in slots)
        {
            await _xinput.PingAsync(s);
            await Task.Delay(600);
        }
        return $"Buzzed {slots.Count} Xbox-style controllers one after another (Windows doesn't say which is which).";
    }

    public void Dispose()
    {
        lock (_lock)
        {
            foreach (var p in _sony.Values) p.Dispose();
            _sony.Clear();
        }
        _xinput.Dispose();
    }
}
