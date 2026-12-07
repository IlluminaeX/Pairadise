using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace Pairadise.Models;

public sealed class BtDevice : INotifyPropertyChanged
{
    static readonly Regex PadRx = new(@"controller|gamepad|dualsense|dualshock|xbox|joy-?con", RegexOptions.IgnoreCase);
    static readonly Regex AudioRx = new(@"buds|headphone|headset|earbud|airpods|jbl|soundcore|speaker|flare|linkbuds|stage|wh-|wf-", RegexOptions.IgnoreCase);
    static readonly Regex TvRx = new(@"\btv\b|\[tv\]|samsung|bravia|lg ", RegexOptions.IgnoreCase);

    string _nickname = "";
    bool _busy, _hidden, _canPing, _active;

    /// <summary>Windows device id, used for pair/unpair calls.</summary>
    public string Id { get; init; } = "";

    /// <summary>Normalized MAC address. Stable identity for nicknames; never shown in the UI.</summary>
    public string Address { get; init; } = "";

    /// <summary>The name Windows currently shows (often resets).</summary>
    public string WindowsName { get; init; } = "";

    public bool IsPaired { get; init; }
    public bool IsConnected { get; init; }

    public string Nickname
    {
        get => _nickname;
        set
        {
            _nickname = value; OnChanged();
            OnChanged(nameof(DisplayName)); OnChanged(nameof(HasNickname));
            OnChanged(nameof(Subtitle)); OnChanged(nameof(HasSubtitle));
        }
    }

    public bool Busy
    {
        get => _busy;
        set { _busy = value; OnChanged(); OnChanged(nameof(NotBusy)); }
    }
    public bool NotBusy => !_busy;

    public bool CanPing { get => _canPing; set { _canPing = value; OnChanged(); } }
    public bool Active { get => _active; set { _active = value; OnChanged(); } }
    public int ActiveToken;

    public bool IsHidden
    {
        get => _hidden;
        set { _hidden = value; OnChanged(); OnChanged(nameof(HideLabel)); }
    }
    public string HideLabel => _hidden ? "Unhide" : "Hide";

    public bool HasNickname => !string.IsNullOrWhiteSpace(_nickname);
    public string DisplayName => HasNickname ? _nickname : WindowsName;

    /// <summary>When a nickname is set, show what Windows calls the device underneath it.</summary>
    public string Subtitle => HasNickname && WindowsName != _nickname ? WindowsName : "";
    public bool HasSubtitle => Subtitle.Length > 0;

    public string StatusLabel => IsConnected ? "CONNECTED" : IsPaired ? "PAIRED" : "NEARBY";

    /// <summary>Segoe Fluent / MDL2 icon glyph that hints at the device type.</summary>
    public string Glyph =>
        PadRx.IsMatch(WindowsName) ? "" :
        AudioRx.IsMatch(WindowsName) ? "" :
        TvRx.IsMatch(WindowsName) ? "" : "";

    public event PropertyChangedEventHandler? PropertyChanged;
    void OnChanged([CallerMemberName] string? n = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
}
