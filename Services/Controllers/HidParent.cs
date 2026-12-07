using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace Pairadise.Services.Controllers;

/// <summary>Finds the Bluetooth MAC behind a HID device path by walking up the PnP device tree.</summary>
static class HidParent
{
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
    static extern int CM_Locate_DevNodeW(out uint devInst, string deviceId, uint flags);

    [DllImport("cfgmgr32.dll")]
    static extern int CM_Get_Parent(out uint parent, uint devInst, uint flags);

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
    static extern int CM_Get_Device_IDW(uint devInst, StringBuilder buffer, int len, uint flags);

    static readonly Regex MacRx = new(@"(?:BLUETOOTHDEVICE_|DEV_|&0&)([0-9A-Fa-f]{12})(?:_C0|$)", RegexOptions.IgnoreCase);

    public static string? FindBluetoothAddress(string hidDevicePath)
    {
        // \\?\hid#{guid}_vid&..._pid&...#a&xxxx&0&0000#{class guid}  ->  hid\{guid}_vid&...\a&xxxx&0&0000
        var p = hidDevicePath.StartsWith(@"\\?\") ? hidDevicePath[4..] : hidDevicePath;
        var parts = p.Split('#');
        if (parts.Length < 3) return null;
        var instanceId = string.Join('\\', parts[0], parts[1], parts[2]);

        if (CM_Locate_DevNodeW(out var node, instanceId, 0) != 0) return null;

        for (int depth = 0; depth < 5; depth++)
        {
            if (CM_Get_Parent(out var parent, node, 0) != 0) return null;
            node = parent;
            var sb = new StringBuilder(512);
            if (CM_Get_Device_IDW(node, sb, sb.Capacity, 0) != 0) return null;
            var m = MacRx.Match(sb.ToString());
            if (m.Success)
            {
                var hex = m.Groups[1].Value.ToUpperInvariant();
                return string.Join(":", Enumerable.Range(0, 6).Select(i => hex.Substring(i * 2, 2)));
            }
        }
        return null;
    }
}
