# Status

**Version:** 0.2.0 - **Branch:** `feature/setup-wizard` - **Updated:** 2026-12-25

## Current state

- Setup wizard with QR pairing is built. It has not been used with a real phone's scanner yet.
- Tray app works: phone list, Connect, Disconnect, settings, and messages with Retry.
- Step 1 (connection test) is done except for the checks below. `spike/Test-Connection.ps1` is the fallback for pairing with a typed code.
- scrcpy 5.1 installed through winget. adb discovery runs on this PC.
- Licensing checked: see Docs/Licensing.md.

## Verified

- Status works, and Connect stops with a clear message when no phone is visible.
- On the Galaxy S21 (Android 15): pairing with a code, connecting by typed address, reconnecting by remembered address (0.4s), and an 8-second scrcpy session with the planned options.
- User confirmed mirroring and typing. After Wireless debugging was turned off and on, the script found the new port in 4.7s and connected in 0.2s, without pairing again.
- adb also reconnected by itself on a later new port, with no script running.
- Tray app on the S21: connect, disconnect, saved name, settings window and the not-found message, driven by a scratch test program. 
- Setup wizard with a simulated phone: all pages, a failed scan followed by a new code, a successful pairing, and cancel. A separate QR reader decoded the code from the window. 22 automated tests pass.

## Not yet verified

Everything that needs the phone (Galaxy S21):

- [ ] Reconnect after a phone reboot, without pairing again. An attempt on 2026-12-25 did not count: the phone's uptime was still 19 days.
- [ ] Scan the wizard's QR code with the phone and finish pairing
- [ ] Wizard wording against the phone's real menus
- [ ] Tray icon clicks by hand, Start with Windows, sound on the PC, two phones, and USB
- [ ] Reconnect after the phone's IP address changes
- [ ] Clear message when the phone is off Wi-Fi

## Next steps

1. Finish the phone checks above.
2. USB fallback check, installer that downloads scrcpy (see Docs/Licensing.md), user guide.
3. Companion phone app only if the reboot check shows it is needed.

## Notes

- **Discovery problem:** the S21 announced its pairing service but not its connect service, although the connect port was open. It ignored multicast and direct mDNS queries, asleep or awake. Both adb 37.0.3 and 37.0.4 saw nothing. Turning Wireless debugging off and on fixed it. Cause unknown, so it may come back.
- **For the app:** keep listening in the background, because announcements expire after 10 seconds. Use adb's service-name connection rather than IP:port, because it follows port changes. Old addresses linger as `offline`; ignore them.
- If discovery fails, the app should say to turn Wireless debugging off and on.
- One mirror session dropped after 24s (`Device disconnected`) and the port had changed afterwards, which fits Wireless debugging being restarted. Confirm it was not spontaneous.
- An adb server from the Android SDK (37.0.3) was already running and is the one the test used. It lacks the auto-reconnect fix in 37.0.4, so update Platform-Tools if reconnecting is flaky.
