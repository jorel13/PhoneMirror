# Status

**Version:** 0.3.0 - **Branch:** `feature/installer` - **Updated:** 2026-12-26

## Current state

All four v1 steps are built: connection test, tray app, setup wizard, and USB fallback with installer and user guide. What is left is checking on real phones and a clean PC. Nothing is merged to main or pushed.

## Verified

On the Galaxy S21 (Android 15), with earlier builds:

- Pairing with a code, mirroring, typing, and reconnecting after Wireless debugging was turned off and on, without pairing again.
- The 0.1.0 tray app: connect, disconnect, saved name, settings window and the not-found message.

With simulated phones:

- Setup wizard: QR pairing, a failed scan followed by a new code, cancel, and the USB page (waiting, not approved, ready).
- USB is used when Wi-Fi is listed but does not answer, and a phone waiting for USB approval is no longer reported as not found.

Installer, run silently in a temporary folder:

- Install, scrcpy 5.2 download and start, upgrade with an old scrcpy still running, and uninstall. An adb belonging to another program was left running.
- A missing download or a wrong SHA-256 stops setup before any files are installed.
- Setup does not install while PhoneMirror is running.

## Not yet verified

- [ ] 0.3.0 with the real phone. On 2026-12-26 the phone was on Wi-Fi but refused connections on its last port.
- [ ] USB with a real phone, including whether Windows needs Samsung's driver
- [ ] scrcpy 5.2 with the phone (earlier tests used 5.1)
- [ ] Scan the wizard's QR code with the phone and finish pairing
- [ ] Wizard and guide wording against the phone's real menus
- [ ] Reconnect after a real phone restart. An attempt on 2026-12-25 did not count: the phone's uptime was still 19 days.
- [ ] Clicking through the installer by hand, and on a PC without .NET or scrcpy
- [ ] Start with Windows, sound on the PC, two phones, a changed phone IP address, and the message when the phone is off Wi-Fi

## Next steps

1. Install 0.3.0 and do the checks above.
2. Merge to main when the user says "ship it".
3. Before any public release: scan for personal data including git history, and consider signing the installer.
4. Companion phone app only if the restart check shows it is needed.

## Notes

- **Discovery problem:** the S21 announced its pairing service but not its connect service, although the connect port was open. Turning Wireless debugging off and on fixed it. Cause unknown, so it may come back. The app's not-found message says to do this.
- adb can list a Wi-Fi phone as connected after it has gone. When a phone has two working connections listed, the app checks that one answers before using it.
- One mirror session dropped after 24s (`Device disconnected`) and the port had changed afterwards, which fits Wireless debugging being restarted. Confirm it was not spontaneous.
- An adb server from the Android SDK (37.0.3) usually runs on the development PC and is the one PhoneMirror uses there. It lacks the auto-reconnect fix in 37.0.4, so update Platform-Tools if reconnecting is flaky.
