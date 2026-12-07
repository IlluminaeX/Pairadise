using HidSharp;

namespace Pairadise.Services.Controllers;

/// <summary>A Bluetooth-connected DualSense or DualShock 4, opened over raw HID.</summary>
sealed class SonyPad : IDisposable
{
    public string Address { get; }
    public bool IsDualSense { get; }
    public string Label => IsDualSense ? "DualSense" : "DualShock 4";
    public string DevicePath { get; }

    readonly HidStream _stream;
    readonly object _writeLock = new();
    readonly Thread _reader;
    volatile bool _stop;
    byte _seq;
    long _lastEvent;

    public event Action<SonyPad>? InputDetected;

    public static bool IsSupported(HidDevice d, out bool dualSense)
    {
        dualSense = d.ProductID is 0x0CE6 or 0x0DF2;
        return dualSense || d.ProductID is 0x05C4 or 0x09CC or 0x0BA0;
    }

    SonyPad(string address, bool dualSense, HidDevice device, HidStream stream)
    {
        Address = address;
        IsDualSense = dualSense;
        DevicePath = device.DevicePath;
        _stream = stream;
        _reader = new Thread(ReadLoop) { IsBackground = true, Name = "Pairadise-" + address };
    }

    public static SonyPad? TryOpen(HidDevice device, string address, bool dualSense)
    {
        try
        {
            if (!device.TryOpen(out HidStream stream)) return null;
            stream.ReadTimeout = Timeout.Infinite;

            // Over Bluetooth these pads start in a reduced "simple" mode. Reading the calibration
            // feature report switches them to full reports and enables extended output reports.
            try
            {
                var feat = new byte[dualSense ? 41 : 37];
                feat[0] = dualSense ? (byte)0x05 : (byte)0x02;
                stream.GetFeature(feat);
            }
            catch { /* some stacks reject it; basic input/rumble may still work */ }

            var pad = new SonyPad(address, dualSense, device, stream);
            pad._reader.Start();
            return pad;
        }
        catch { return null; }
    }

    void ReadLoop()
    {
        var buf = new byte[Math.Max(_stream.Device.GetMaxInputReportLength(), 78)];
        while (!_stop)
        {
            int n;
            try { n = _stream.Read(buf); }
            catch (TimeoutException) { continue; }
            catch { break; }

            if (n > 0 && HasInput(buf, n))
            {
                long now = Environment.TickCount64;
                if (now - _lastEvent > 250)
                {
                    _lastEvent = now;
                    InputDetected?.Invoke(this);
                }
            }
        }
    }

    bool HasInput(byte[] b, int n)
    {
        // Offsets of: lx, ly, rx, ry, buttons[0], buttons[1], buttons[2], L2, R2
        int lx, buttons0, l2;
        switch (b[0])
        {
            case 0x01: // simple report (before mode switch)
                if (n < 10) return false;
                lx = 1; buttons0 = 5; l2 = 8;
                break;
            case 0x31 when IsDualSense: // full DualSense BT report; state starts after id + seq
                if (n < 12) return false;
                lx = 2; buttons0 = 9; l2 = 6;
                break;
            case 0x11 when !IsDualSense: // full DS4 BT report
                if (n < 12) return false;
                lx = 3; buttons0 = 7; l2 = 10;
                break;
            default: return false;
        }

        bool stick = false;
        for (int i = 0; i < 4; i++) if (Math.Abs(b[lx + i] - 128) > 45) stick = true;

        bool trig = false;
        if (l2 + 1 < n)
            trig = b[l2] > 40 || b[l2 + 1] > 40;

        bool btn = (b[buttons0] != 0x08) || b[buttons0 + 1] != 0 || (b[buttons0 + 2] & 0x07) != 0;

        return stick || trig || btn;
    }

    public async Task PingAsync()
    {
        Send(motorLeft: 220, motorRight: 220, light: (255, 255, 255));
        await Task.Delay(350);
        Send(0, 0, (255, 255, 255));
        await Task.Delay(150);
        Send(motorLeft: 220, motorRight: 220, light: (255, 255, 255));
        await Task.Delay(350);
        Send(0, 0, (0, 64, 255));
    }

    void Send(byte motorLeft, byte motorRight, (byte r, byte g, byte b) light)
    {
        var buf = new byte[78];
        _seq = (byte)((_seq + 1) & 0x0F);

        if (IsDualSense)
        {
            buf[0] = 0x31;
            buf[1] = (byte)(_seq << 4);
            buf[2] = 0x10;
            buf[3] = 0x03;          // valid_flag0: compatible vibration + haptics select
            buf[4] = 0x04;          // valid_flag1: light bar control
            buf[5] = motorRight;
            buf[6] = motorLeft;
            buf[41] = 0x06;         // valid_flag2: lightbar setup + improved rumble
            buf[44] = 0x01;         // lightbar_setup: on
            buf[47] = light.r; buf[48] = light.g; buf[49] = light.b;
        }
        else
        {
            buf[0] = 0x11;
            buf[1] = 0xC4;          // HID + CRC32 + poll rate
            buf[2] = 0xA0;
            buf[3] = 0xF7;          // enable motor, lightbar, blink
            buf[4] = 0x04;
            buf[6] = motorRight;
            buf[7] = motorLeft;
            buf[8] = light.r; buf[9] = light.g; buf[10] = light.b;
        }

        uint crc = Crc32.Compute(0xA2, buf, 74);
        buf[74] = (byte)crc; buf[75] = (byte)(crc >> 8); buf[76] = (byte)(crc >> 16); buf[77] = (byte)(crc >> 24);

        int len = _stream.Device.GetMaxOutputReportLength();
        var outBuf = len > 0 && len != buf.Length ? new byte[len] : buf;
        if (!ReferenceEquals(outBuf, buf)) Array.Copy(buf, outBuf, Math.Min(buf.Length, outBuf.Length));

        lock (_writeLock)
            _stream.Write(outBuf);
    }

    public void Dispose()
    {
        _stop = true;
        try { _stream.Dispose(); } catch { }
    }
}
