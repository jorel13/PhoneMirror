# Decisions

| Date | Decision | Why |
|---|---|---|
| 2026-12-25 | Tray app around scrcpy's own window | scrcpy already does mirroring and input well |
| 2026-12-25 | Wireless debugging first, USB as fallback | Pairing is meant to survive reboots; no cable needed |
| 2026-12-25 | Phone app that re-enables Wireless debugging waits for v1.1, opt-in | More to maintain, and it leaves debugging on after reboots |
| 2026-12-25 | v1 has an installer; no custom window, notifications or phone-to-PC transfer | Family use needs a normal install; the rest is separate work |
| 2026-12-25 | MIT, copyright jorel13 | Personal project |
| 2026-12-25 | Connect to the last known address first, then discovery, then a typed address | The S21 accepted connections while not announcing its connect service |
| 2026-12-25 | .NET 10 and Windows Forms | Long-term support release, and tray icons are built in |
| 2026-12-25 | Identify a phone by hardware serial | It is the same over USB and Wi-Fi and survives port changes |
| 2026-12-25 | QR pairing shows our own code and runs `adb pair` | Same method Android Studio uses; nothing to type. New name and password for every attempt |
| 2026-12-25 | QRCoder library (MIT) for the QR image | Small, and avoids writing our own encoder |
| 2026-12-26 | Setup downloads the official scrcpy 5.2 zip and checks its SHA-256 | No redistribution of adb or the LGPL libraries. Needs internet during setup |
| 2026-12-26 | Inno Setup, installed per user | No administrator prompt; it has built-in download, hash check and unzip |
| 2026-12-26 | Ship the .NET runtime with the app | Non-technical users need no separate install. The installer is about 37 MB |
| 2026-12-26 | Prefer Wi-Fi when a phone is also plugged in | Unplugging a charging phone does not close its window |
| 2026-12-26 | Setup and uninstall stop only adb and scrcpy running from PhoneMirror's own folder | Another tool's adb must keep running |
| 2026-12-26 | Uninstall keeps settings in %APPDATA% | Reinstalling keeps the phone list; the guide says how to delete it |
| 2026-12-30 | Copy files with `adb pull`, one file at a time | Uses the existing connection; gives progress, cancel and safe Windows names. Many tiny files are slower than copying a whole folder at once |
| 2026-12-30 | File copying is one way and never changes the phone | A mistake cannot lose anything. Dragging onto the window already covers PC to phone |
| 2026-12-30 | Browse shared storage only, no thumbnails | Android blocks private app data without root; thumbnails would add the most work |
