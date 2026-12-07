using System.Runtime.InteropServices;

namespace Pairadise.Services.Controllers;

/// <summary>Xbox-style controllers via XInput. XInput hides which Bluetooth device a slot belongs to.</summary>
sealed class XInputPads : IDisposable
{
    [StructLayout(LayoutKind.Sequential)]
    struct Gamepad
    {
        public ushort Buttons; public byte LT, RT;
        public short LX, LY, RX, RY;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct State { public uint Packet; public Gamepad Pad; }

    [StructLayout(LayoutKind.Sequential)]
    struct Vibration { public ushort Left, Right; }

    [DllImport("xinput1_4.dll")] static extern uint XInputGetState(uint index, out State state);
    [DllImport("xinput1_4.dll")] static extern uint XInputSetState(uint index, ref Vibration v);

    readonly CancellationTokenSource _cts = new();
    readonly uint[] _lastPacket = new uint[4];
    readonly long[] _lastEvent = new long[4];
    readonly bool[] _connected = new bool[4];
    readonly bool _available;

    public event Action<int>? InputDetected;

    public XInputPads()
    {
        try { XInputGetState(0, out _); _available = true; }
        catch { _available = false; }
        if (_available) new Thread(Poll) { IsBackground = true, Name = "Pairadise-xinput" }.Start();
    }

    public IReadOnlyList<int> ConnectedSlots =>
        Enumerable.Range(0, 4).Where(i => _connected[i]).ToList();

    void Poll()
    {
        while (!_cts.IsCancellationRequested)
        {
            for (uint i = 0; i < 4; i++)
            {
                bool ok;
                State s;
                try { ok = XInputGetState(i, out s) == 0; } catch { return; }
                _connected[i] = ok;
                if (!ok) continue;

                if (s.Packet != _lastPacket[i])
                {
                    _lastPacket[i] = s.Packet;
                    var g = s.Pad;
                    bool active = g.Buttons != 0 || g.LT > 40 || g.RT > 40
                        || Math.Abs((int)g.LX) > 12000 || Math.Abs((int)g.LY) > 12000
                        || Math.Abs((int)g.RX) > 12000 || Math.Abs((int)g.RY) > 12000;
                    if (active && Environment.TickCount64 - _lastEvent[i] > 250)
                    {
                        _lastEvent[i] = Environment.TickCount64;
                        InputDetected?.Invoke((int)i);
                    }
                }
            }
            Thread.Sleep(30);
        }
    }

    public async Task PingAsync(int slot)
    {
        for (int k = 0; k < 2; k++)
        {
            var v = new Vibration { Left = 50000, Right = 50000 };
            XInputSetState((uint)slot, ref v);
            await Task.Delay(350);
            v = new Vibration();
            XInputSetState((uint)slot, ref v);
            await Task.Delay(150);
        }
    }

    public void Dispose() => _cts.Cancel();
}
