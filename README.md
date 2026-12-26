# PhoneMirror

A Windows tray app that lets you see and control your Android phone from your PC over home Wi-Fi. No account and no cloud service. It uses [scrcpy](https://github.com/Genymobile/scrcpy) for the mirroring.

Early development: there is no app yet, only the step 1 connection test.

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
