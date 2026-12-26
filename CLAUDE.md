# PhoneMirror - notes for Claude

- Windows tray app (planned: C#/.NET) that drives scrcpy and adb. Read STATUS.md and Docs/Decisions.md first.
- Never bundle scrcpy or adb binaries without following Docs/Licensing.md.
- adb's server is shared with Android Studio. Do not kill it.
- Never commit phone serials, IP addresses, pairing codes or `spike/logs`.
- Bump the version on every build that gets installed.
- GitHub: jorel13. The user creates the repo; Claude pushes.
