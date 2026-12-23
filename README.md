# Phone Mic

Use an Android phone (8.0 or newer) as a microphone for a Windows 10/11 PC, over Wi-Fi, the phone's hotspot or USB tethering.

## Use

1. On the PC, open `PhoneMicSetup.exe`, press **Install**, then restart. It installs the app and the virtual microphone.
2. Install `PhoneMic.apk` on the phone, open it and tap the big microphone button.
3. Open Phone Mic on the PC, type the pairing code shown on the phone and press **Connect**.
4. In your call, game or recording app, choose **CABLE Output** as the microphone.

Install the same version on both. Both apps show these steps with pictures the first time, and again under **How to use** (gear button).

![Type the code](android/res/drawable-nodpi/guide_pair.png)
![Choose CABLE Output](android/res/drawable-nodpi/guide_choose.png)

## Status

- Tested on a PC with a simulated phone: search, pairing, encryption, reconnecting, playback, app window, guide, unpacking the setup.
- Not tested yet: a real phone, USB tethering, and installing the driver through the setup.

## Build

Needs JDK 21, Android SDK (build-tools 36.0.0, platform android-37.0) and PowerShell 7 on Windows.

The setup also needs `vendor/VBCABLE_Driver_Pack46.zip`, downloaded unmodified from https://vb-audio.com/Cable/.

```powershell
./build.ps1
```

The first build creates `release.keystore`. Back it up and never commit it: app updates must be signed with the same key.

Tests, after a build: `tests/WindowTest.ps1`, `tests/GuideTest.ps1`, `tests/SetupTest.ps1` (Windows PowerShell), and `build/test/CoreTest.exe net`
while `java -cp build/test app.phonemic.FakePhone 28` is running.

## Security

The phone sends sound only to a PC that knows the pairing code. Sound is encrypted with AES-256 and signed with HMAC-SHA256.

## Credits

The virtual microphone is VB-CABLE by VB-Audio (www.vb-cable.com). VB-CABLE is a donationware, all participations are welcome.
