# Builds dist\PhoneMic.apk, dist\PhoneMic.exe and, when the VB-CABLE package is in vendor\, dist\PhoneMicSetup.exe
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
function Run { $exe, $rest = $args; & $exe @rest; if ($LASTEXITCODE) { throw "$exe failed ($LASTEXITCODE)" } }
$sdk = "$env:LOCALAPPDATA\Android\Sdk"
$bt = "$sdk\build-tools\36.0.0"
$jar = "$sdk\platforms\android-37.0\android.jar"
$fw = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
Remove-Item build -Recurse -Force -ErrorAction Ignore
New-Item -ItemType Directory -Force build\gen, build\classes, build\dex, build\test, dist | Out-Null

# Android
Run "$bt\aapt2.exe" compile --dir android\res -o build\res.zip
Run "$bt\aapt2.exe" link -o build\base.apk -I $jar --manifest android\AndroidManifest.xml --java build\gen build\res.zip
$java = (Get-ChildItem android\src, build\gen -Recurse -Filter *.java).FullName
Run javac -nowarn --release 8 '-Xlint:-options' -encoding UTF-8 -cp $jar -d build\classes $java
$classes = (Get-ChildItem build\classes -Recurse -Filter *.class).FullName
Run java -cp "$bt\lib\d8.jar" com.android.tools.r8.D8 --release --min-api 26 --lib $jar --output build\dex $classes
Run jar uf build\base.apk -C build\dex classes.dex
Run "$bt\zipalign.exe" -f 4 build\base.apk build\aligned.apk
if (-not (Test-Path release.keystore)) {
    # Keep this file: updates must be signed with the same key.
    Run keytool -genkeypair -keystore release.keystore -storepass phonemic -keypass phonemic -alias app -keyalg RSA -keysize 3072 -validity 10000 -dname 'CN=Phone Mic'
}
Run java -jar "$bt\lib\apksigner.jar" sign --ks release.keystore --ks-pass pass:phonemic --out dist\PhoneMic.apk build\aligned.apk
Run java -jar "$bt\lib\apksigner.jar" verify --min-sdk-version 26 dist\PhoneMic.apk

# Windows
$csc = @('/nologo', '/optimize+', '/warnaserror+', '/r:System.Security.dll', '/r:System.Windows.Forms.dll', '/r:System.Drawing.dll')
$pics = foreach ($n in 'install', 'network', 'start', 'pair', 'choose') { "/resource:android\res\drawable-nodpi\guide_$n.png,guide_$n" }
Run "$fw\csc.exe" @csc /target:winexe /out:dist\PhoneMic.exe /win32icon:windows\app.ico "/resource:windows\app.ico,icon" /win32manifest:windows\app.manifest @pics windows\App.cs windows\Skin.cs windows\Guide.cs windows\Audio.cs windows\Link.cs
Run "$fw\csc.exe" @csc /target:exe /out:build\test\CoreTest.exe tests\CoreTest.cs windows\Audio.cs windows\Link.cs
Run "$fw\csc.exe" @csc /target:exe /out:build\test\ClientStress.exe tests\ClientStress.cs windows\Audio.cs windows\Link.cs
Run javac --release 8 '-Xlint:-options' -d build\test android\src\app\phonemic\MicServer.java android\src\app\phonemic\Look.java tests\app\phonemic\FakePhone.java tests\app\phonemic\PhonePreview.java tests\app\phonemic\ServerStress.java
$driver = 'vendor\VBCABLE_Driver_Pack46.zip'
if ((Test-Path $driver) -and (Test-Path windows\Setup.cs)) {
    Run "$fw\csc.exe" @csc /target:winexe /out:dist\PhoneMicSetup.exe /win32icon:windows\app.ico "/resource:windows\app.ico,icon" /win32manifest:windows\setup.manifest /r:Microsoft.CSharp.dll /r:System.Core.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll "/resource:dist\PhoneMic.exe,app" "/resource:dist\PhoneMic.apk,apk" "/resource:$driver,driver" windows\Setup.cs windows\Skin.cs windows\Audio.cs
} else { Write-Warning "Setup skipped: $driver is missing" }
Get-ChildItem dist | Select-Object Name, Length
