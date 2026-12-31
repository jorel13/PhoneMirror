# Status

**Version:** 0.4.0 - **Branch:** `feature/get-files` - **Updated:** 2026-12-30

## Current state

All four v1 steps are built: connection test, tray app, setup wizard, and USB fallback with installer and user guide. It works on the user's phone. What is left is the checks below. Merged to main on 2026-12-26 and pushed to the private repo github.com/jorel13/PhoneMirror.

0.4.0 adds **Get files from phone** (tray menu): newest photos, screenshots and downloads, plus browsing shared storage. It is on `feature/get-files`, not merged.

## Verified

On the Galaxy S21 (Android 15), with earlier builds:

- Pairing with a code, mirroring, typing, and reconnecting after Wireless debugging was turned off and on, without pairing again.
- The 0.1.0 tray app: connect, disconnect, saved name, settings window and the not-found message.

User confirmed on 2026-12-26: the installed 0.3.0 connects to the S21 over both Wi-Fi and USB, and scanning the wizard's QR code works.

0.4.0 copying code on the S21 over Wi-Fi (2026-12-30): newest files, a 1,539-item camera folder in 0.3s, awkward names, nested and empty folders, a 60 MB file that matched exactly, cancel, and a refused private folder.

With simulated phones:

- Setup wizard: QR pairing, a failed scan followed by a new code, cancel, and the USB page (waiting, not approved, ready).
- USB is used when Wi-Fi is listed but does not answer, and a phone waiting for USB approval is no longer reported as not found.
- File window: ticking, copying with progress, cancel, browsing, empty folder, and closing during a copy. No partial files were left.

Installer, run silently in a temporary folder:

- Install, scrcpy 5.2 download and start, upgrade with an old scrcpy still running, and uninstall. An adb belonging to another program was left running.
- A missing download or a wrong SHA-256 stops setup before any files are installed.
- Setup does not install while PhoneMirror is running.

## Not yet verified

- [ ] Get files from phone, clicked by hand in the installed app. The window and the real phone were tested separately.
- [ ] Copying over USB, and losing the connection during a real copy
- [ ] Copied text both ways, and dragging a file onto the phone window (scrcpy features the guide describes)
- [ ] Whether a PC without Samsung's USB driver finds the phone by cable
- [ ] Wizard and guide wording against the phone's real menus
- [ ] Reconnect after a real phone restart. The user reported a restart test working on 2026-12-26, but the phone's uptime afterwards was over 20 days, so it was not a phone restart. Check with `adb shell uptime`.
- [ ] The installer on a PC without .NET or scrcpy
- [ ] Start with Windows, sound on the PC, two phones, a changed phone IP address, and the message when the phone is off Wi-Fi

## Next steps

1. Install 0.4.0, try Get files from phone, then merge when the user says "ship it".
2. Do the remaining checks above.
3. Before any public release: scan for personal data including git history, and consider signing the installer.
4. Companion phone app only if the restart check shows it is needed.

## Notes

- **Discovery problem:** the S21 announced its pairing service but not its connect service, although the connect port was open. Turning Wireless debugging off and on fixed it. Cause unknown, so it may come back. The app's not-found message says to do this.
- adb can list a Wi-Fi phone as connected after it has gone. When a phone has two working connections listed, the app checks that one answers before using it.
- One mirror session dropped after 24s (`Device disconnected`) and the port had changed afterwards, which fits Wireless debugging being restarted. Confirm it was not spontaneous.
- An adb server from the Android SDK (37.0.3) usually runs on the development PC and is the one PhoneMirror uses there. It lacks the auto-reconnect fix in 37.0.4, so update Platform-Tools if reconnecting is flaky.
