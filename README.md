# PhoneMirror

A Windows tray app that lets you see and control your Android phone from your PC over home Wi-Fi. No account and no cloud service. It uses [scrcpy](https://github.com/Genymobile/scrcpy) for the mirroring.

Early development. There is no installer or setup wizard yet: pair the phone once with the connection test below, then use the tray app.

## Tray app

Build it with the .NET SDK (10 or newer), then run `PhoneMirror.exe`:

```powershell
dotnet build src\PhoneMirror.App -c Release
.\src\PhoneMirror.App\bin\Release\net10.0-windows\PhoneMirror.exe
```

- **Double-click** the tray icon to connect to the last phone you used.
- **Right-click** for phones, Connect or Disconnect, Settings and Exit.
- **Settings** covers the phone's screen, sound, starting with Windows, and forgetting a phone. Forgetting only removes it from the app's list. To remove this PC's access, use Paired devices on the phone.
- Settings are stored in `%APPDATA%\PhoneMirror\settings.json`.

Run the tests with `dotnet test`. Set `PHONEMIRROR_REAL_PHONE=1` to include the check that needs a paired phone.

## Connection test

Needs Windows 11, PowerShell 7, Android 11 or newer, and scrcpy (`winget install --id Genymobile.scrcpy --exact`).

1. On the phone, turn on Developer options, then **Wireless debugging**. On Samsung phones, Auto Blocker may have to be off first.
2. Tap **Pair device with pairing code** and leave that screen open.
3. From the `spike` folder, run `.\Test-Connection.ps1 Pair` and type the code when asked.
4. Run `.\Test-Connection.ps1 Mirror`.

If the script can't find the phone, add `-Address` with the **IP address & Port** from the main Wireless debugging screen (not the pairing screen). The script remembers it until the port changes.

`Status` shows what adb can see. `Connect` connects without opening the window.

## License

MIT for this code. For third-party parts, see [Docs/Licensing.md](Docs/Licensing.md).
