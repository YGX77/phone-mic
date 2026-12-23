# Phone Mic

Use an Android phone (8.0 or newer) as a microphone for a Windows 10/11 PC, over Wi-Fi, the phone's hotspot or USB tethering.

## How to use

Download both files from the [latest release](../../releases): `PhoneMicSetup.exe` for the PC and `PhoneMic.apk` for the phone.

### 1. Set up the PC

Open `PhoneMicSetup.exe`, press **Install**, then restart the PC. If Windows shows a warning, press **More info**, then **Run anyway**: the file is not signed.

<img src="android/res/drawable-nodpi/guide_setup.png" width="560" alt="">

### 2. Put the app on the phone

Send `PhoneMic.apk` to your Android phone, open it there and press **Install**. If the phone asks, allow installing from this source.

<img src="android/res/drawable-nodpi/guide_install.png" width="560" alt="">

### 3. Use the same Wi-Fi

Connect the phone and the PC to the same Wi-Fi. No Wi-Fi? Plug the phone in with a USB cable and turn on **USB tethering** in the phone's settings.

<img src="android/res/drawable-nodpi/guide_network.png" width="560" alt="">

### 4. Tap to Start

Open Phone Mic on the phone and tap the big microphone button. Allow the microphone when the phone asks.

<img src="android/res/drawable-nodpi/guide_start.png" width="560" alt="">

### 5. Type the code

Open Phone Mic on the PC, type the pairing code from the phone and press **Connect**. The PC remembers it for next time.

<img src="android/res/drawable-nodpi/guide_pair.png" width="560" alt="">

### 6. Choose CABLE Output

In Discord, Zoom, your game or recorder, open the voice settings and choose **CABLE Output** as the microphone. Now talk into your phone!

<img src="android/res/drawable-nodpi/guide_choose.png" width="560" alt="">

To see these steps again, open **How to use**: the gear on the PC, or the About tab on the phone.

### If something does not work

| Problem | Try this |
| --- | --- |
| The PC finds no phone | Check that the phone says **Waiting** and both are on the same Wi-Fi. Guest Wi-Fi often blocks this: use USB tethering. You can also type the phone's address: gear, **Phone address**. |
| "The pairing code is wrong" | Type the code shown on the phone's Home tab again. |
| "Virtual microphone missing" | Run `PhoneMicSetup.exe` again, then restart the PC. |
| Connected, but others cannot hear you | Choose **CABLE Output** in that app, and check that the phone is not muted (microphone at the top left). |
| Too quiet or too loud | Move **Input Volume** on the PC. 80% is the normal level. |
| "Install the same version" | Install the PC and phone files from the same release. |

## Status

- Tested on a PC with a simulated phone: search, pairing, encryption, reconnecting, playback, app window, guide, unpacking the setup, junk and stalled connections, odd window sizes.
- Not tested yet: a real phone, USB tethering, and installing the driver through the setup.

## Build

Needs JDK 21, Android SDK (build-tools 36.0.0, platform android-37.0) and PowerShell 7 on Windows.

The setup also needs `vendor/VBCABLE_Driver_Pack46.zip`, downloaded unmodified from https://vb-audio.com/Cable/.

```powershell
./build.ps1
```

The first build creates `release.keystore`. Back it up and never commit it: app updates must be signed with the same key.

Tests, after a build: `tests/WindowTest.ps1`, `tests/GuideTest.ps1`, `tests/LayoutTest.ps1`, `tests/SetupTest.ps1` (Windows PowerShell), and `build/test/CoreTest.exe net`
while `java -cp build/test app.phonemic.FakePhone 28` is running.

## Security

The phone sends sound only to a PC that knows the pairing code. Sound is encrypted with AES-256 and signed with HMAC-SHA256.

## Credits

The virtual microphone is VB-CABLE by VB-Audio (www.vb-cable.com). VB-CABLE is a donationware, all participations are welcome.
