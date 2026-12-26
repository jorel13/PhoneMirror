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

## Open

- Bundle scrcpy, or have setup download it? Recommended: download. See [Licensing.md](Licensing.md).
