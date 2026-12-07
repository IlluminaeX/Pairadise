# Pairadise

A small Windows app for people with a pile of Bluetooth devices, especially game controllers.

Windows names every DualSense "Wireless Controller", resets your renames, and makes you delete all of
them just to re-pair one. Pairadise fixes that.

## Features

- **Nicknames that stick.** Rename any device. Names are stored by Pairadise against the device's
  Bluetooth address, so Windows can't reset them.
- **Ping.** Make a controller rumble and flash its light bar so you know which one it is.
  Works with DualSense, DualShock 4 (Bluetooth) and Xbox-style (XInput) controllers.
- **Input detection.** Press a button on a controller and its card lights up.
- **Live scanning and pairing.** Nearby devices appear the moment Windows sees them, which matters
  because a controller's pairing mode only lasts a few seconds.
- **Remove one device** without touching the others.
- **Hide devices** you never care about (TVs, neighbours' headphones). Hidden devices stay hidden,
  and a "Show hidden" button brings them back.

## Install

Download from the [Releases](../../releases) page:

| File | What it is |
| --- | --- |
| `Pairadise-<version>-setup-win-x64.exe` | Installer. Per-user by default (no admin prompt), adds a Start menu entry, has an uninstaller. |
| `Pairadise-<version>-portable-win-x64.zip` | Portable. Unzip anywhere and run `Pairadise.exe`. Nothing is installed. |

Both are self-contained: you do not need to install .NET.

Each release also has a `SHA256SUMS.txt` so you can verify your download.

Windows SmartScreen may warn about an unrecognised app because the build is not code-signed.
Choose **More info → Run anyway**.

**Requirements:** Windows 10 version 2004 (build 19041) or newer, 64-bit, with a Bluetooth adapter.

## Using it

1. Open Pairadise. Your paired devices are listed.
2. **Rename** gives a device a nickname. **Hide** removes it from the lists. **Remove** unpairs it from Windows.
3. **Scan for new devices**, put the device in pairing mode (DualSense: hold PS + Create until the
   light bar flashes), then press **Pair** on its card.
4. **Ping** appears on controllers that are connected right now.

Your nicknames and hidden devices are saved in `%AppData%\Pairadise` and are kept if you uninstall.

## Known limitations

- Ping and input detection need the controller to be *connected*, not just paired.
- PlayStation controllers are matched to the right card by Bluetooth address. Xbox-style controllers
  go through XInput, which doesn't say which device is which: with one connected it matches
  automatically, with several, Ping buzzes each of them in turn.
- Other controllers (for example Switch Pro) get nicknames, hiding, pairing and removal, but not Ping.
- Pairadise can't change the name Windows itself shows in Settings. Names live inside the app.
- USB-connected controllers aren't detected for Ping, because they have no Bluetooth identity.

## Build from source

Requires the .NET 8 SDK on Windows.

```powershell
dotnet run                                   # run from source
powershell -ExecutionPolicy Bypass -File scripts\build-release.ps1
```

The script writes the portable zip (and the installer, if [Inno Setup 6](https://jrsoftware.org/isinfo.php)
is installed) to `dist\`.

## Credits

Uses [HidSharp](https://github.com/IntergatedCircuits/HidSharp) for raw HID access to PlayStation controllers.

## License

[MIT](LICENSE). Third-party components are listed in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

Pairadise is not affiliated with Sony, Microsoft or Nintendo. "PlayStation", "DualSense", "DualShock" and "Xbox"
are trademarks of their respective owners and are used only to describe compatibility.
