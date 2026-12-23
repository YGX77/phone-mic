# Phone Mic

Use an Android phone (8.0 or newer) as a microphone for a Windows 10/11 PC, over Wi-Fi, the phone's hotspot or USB tethering.

## Use

1. Install `PhoneMic.apk` on the phone, open it and press **Start**.
2. Open Phone Mic on the PC, type the pairing code shown on the phone and press **Connect**.
3. In your call, game or recording app, choose **CABLE Output** as the microphone.

Other apps can only hear the phone when the VB-CABLE virtual microphone is installed.

## Status

- Tested on a PC with a simulated phone: search, pairing, encryption, reconnecting, playback, app window.
- Not tested yet: a real phone, USB tethering, and the driver step of the setup.
- `PhoneMicSetup.exe` is only built when `vendor/VBCABLE_Driver_Pack46.zip` (from VB-Audio) is present.

## Build

Needs JDK 21, Android SDK (build-tools 36.0.0, platform android-37.0) and PowerShell 7 on Windows.

```powershell
./build.ps1
```

The first build creates `release.keystore`. Back it up and never commit it: app updates must be signed with the same key.

Tests, after a build: `tests/WindowTest.ps1`, `tests/SetupTest.ps1` (Windows PowerShell), and `build/test/CoreTest.exe net`
while `java -cp build/test app.phonemic.FakePhone 28` is running.

## Security

The phone sends sound only to a PC that knows the pairing code. Sound is encrypted with AES-256 and signed with HMAC-SHA256.

## Credits

The virtual microphone is VB-CABLE by VB-Audio (www.vb-cable.com). VB-CABLE is a donationware, all participations are welcome.
