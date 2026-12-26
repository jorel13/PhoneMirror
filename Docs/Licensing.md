# Third-party licensing

Checked 2026-12-25 against scrcpy 5.2 for Windows (64-bit). This is an engineering reading, not legal advice.

| Part | License | If we ship it |
|---|---|---|
| scrcpy | Apache 2.0 | Include the license and notices |
| SDL | zlib | No notice required in binaries; include it anyway |
| dav1d (inside avcodec) | BSD 2-clause | Include the notice |
| FFmpeg DLLs | LGPL 2.1+ (the shipped DLL reports LGPL) | Include the license, provide matching source and build steps |
| libusb DLL | LGPL 2.1 | Include the license, provide matching source |
| QRCoder (part of our app) | MIT | Include the notice |
| adb, AdbWinApi | Apache 2.0 source | Include the license and notices |
| libusb compiled into adb.exe | LGPL 2.1 | Include the license; provide libusb source and what is needed to relink adb |

**Decision (2026-12-26): option 1 below.** Setup downloads scrcpy from its publisher. The installer itself contains only our code, QRCoder and the .NET runtime (both MIT), plus Inno Setup's code with its 7-Zip library (LGPL, for unzipping). Their notices are in `installer/` and are installed with the app.

## Google's SDK terms

[Clause 3.4](https://developer.android.com/studio/terms) bans redistributing the SDK, except as third-party licenses require. Clause 3.5 says open source components are governed solely by their own licenses. adb's source is Apache 2.0, so redistribution looks allowed, but Google does not say so explicitly for its prebuilt adb.exe.

## Gaps in repackaging the scrcpy zip as is

- It has scrcpy's LICENSE but not adb's NOTICE or the LGPL texts.
- It ships adb 37.0.4. The newest `platform-tools` source tag found in AOSP, for both adb and libusb, is 35.0.2, so we could not point to source known to match.

## Options

1. **Setup downloads the official scrcpy release (recommended).** Pin the version and SHA-256. The user sees only a progress bar, and we do not redistribute the binaries. Needs internet during setup.
2. **Bundle.** Replace adb with one whose source is tagged (35.0.2) or build it ourselves, add all notices, and host the FFmpeg, libusb and adb source next to each release. Works offline. Needs a retest with the older adb and repeats for each update.

## Why not the older adb

Google's [release notes](https://developer.android.com/tools/releases/platform-tools) list QR-code pairing in 37.0.3 and a fix for wireless auto-reconnect in 37.0.4. Bundling 35.0.2 would lose both, so option 2 realistically means building a current adb ourselves, if matching source can be found.
