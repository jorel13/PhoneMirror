# Status

**Version:** none yet - **Branch:** `feature/connection-spike` - **Updated:** 2026-12-25

## Current state

- Step 1 (connection test) started. `spike/Test-Connection.ps1` finds, pairs, connects and opens scrcpy.
- scrcpy 5.1 installed through winget. adb discovery runs on this PC.
- Licensing checked: see Docs/Licensing.md.

## Verified

- Status works, and Connect stops with a clear message when no phone is visible.

## Not yet verified

Everything that needs the phone (Galaxy S21):

- [ ] First pairing with a code
- [ ] Connect and Mirror over Wi-Fi, including typing
- [ ] Reconnect after Wireless debugging is turned off and on
- [ ] Reconnect after a phone reboot, without pairing again
- [ ] Reconnect after the phone's IP address changes
- [ ] Clear message when the phone is off Wi-Fi

## Next steps

1. Run the phone checks above. If reconnecting is unreliable, rethink before building the app.
2. Decide between downloading and bundling scrcpy.
3. Build the tray app.

## Notes

- An adb server from the Android SDK (37.0.3) was already running and is the one the test used. It lacks the auto-reconnect fix in 37.0.4, so update Platform-Tools if reconnecting is flaky.
