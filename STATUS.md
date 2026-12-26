# Status

**Version:** none yet - **Branch:** `feature/connection-spike` - **Updated:** 2026-12-25

## Current state

- Step 1 (connection test) started. `spike/Test-Connection.ps1` finds, pairs, connects and opens scrcpy.
- scrcpy 5.1 installed through winget. adb discovery runs on this PC.
- Licensing checked: see Docs/Licensing.md.

## Verified

- Status works, and Connect stops with a clear message when no phone is visible.
- On the Galaxy S21 (Android 15): pairing with a code, connecting by typed address, reconnecting by remembered address (0.4s), and an 8-second scrcpy session with the planned options.
- User confirmed mirroring and typing. After Wireless debugging was turned off and on, the script found the new port in 4.7s and connected in 0.2s, without pairing again.
- adb also reconnected by itself on a later new port, with no script running.

## Not yet verified

Everything that needs the phone (Galaxy S21):

- [ ] Reconnect after a phone reboot, without pairing again
- [ ] Reconnect after the phone's IP address changes
- [ ] Clear message when the phone is off Wi-Fi

## Next steps

1. Run the phone checks above. If reconnecting is unreliable, rethink before building the app.
2. Decide between downloading and bundling scrcpy.
3. Build the tray app.

## Notes

- **Discovery problem:** the S21 announced its pairing service but not its connect service, although the connect port was open. It ignored multicast and direct mDNS queries, asleep or awake. Both adb 37.0.3 and 37.0.4 saw nothing. Turning Wireless debugging off and on fixed it. Cause unknown, so it may come back.
- **For the app:** keep listening in the background, because announcements expire after 10 seconds. Use adb's service-name connection rather than IP:port, because it follows port changes. Old addresses linger as `offline`; ignore them.
- If discovery fails, the app should say to turn Wireless debugging off and on.
- One mirror session dropped after 24s (`Device disconnected`) and the port had changed afterwards, which fits Wireless debugging being restarted. Confirm it was not spontaneous.
- An adb server from the Android SDK (37.0.3) was already running and is the one the test used. It lacks the auto-reconnect fix in 37.0.4, so update Platform-Tools if reconnecting is flaky.
