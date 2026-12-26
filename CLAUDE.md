# PhoneMirror - notes for Claude

- Windows tray app (C#, .NET 10, Windows Forms) that drives scrcpy and adb. Read STATUS.md and Docs/Decisions.md first.
- Never bundle scrcpy or adb binaries without following Docs/Licensing.md.
- adb's server is shared with Android Studio. Do not kill it.
- Never commit phone serials, IP addresses, pairing codes or `spike/logs`.
- `src/PhoneMirror.Core` has the logic and tests; `src/PhoneMirror.App` has only UI. Builds must have zero warnings.
- Identify phones by hardware serial, never by address: the port changes.
- Bump the version in Directory.Build.props on every build that gets installed.
- GitHub: jorel13. The user creates the repo; Claude pushes.
- `installer/build.ps1` builds the installer. It downloads scrcpy at install time; keep the version and SHA-256 pinned in `PhoneMirror.iss`.
- `Docs/UserGuide.html` ships with the app and is written for non-technical people. Update it with every visible change.
