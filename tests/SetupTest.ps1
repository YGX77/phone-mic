$ErrorActionPreference='Stop'
Set-Location "$PSScriptRoot\.."
Add-Type 'using System.Runtime.InteropServices;public static class D{[DllImport("user32.dll")]public static extern bool SetProcessDPIAware();}'
[void][D]::SetProcessDPIAware()
New-Item -ItemType Directory -Force build\setup\stub | Out-Null
foreach($n in 'VBCABLE_Setup.exe','VBCABLE_Setup_x64.exe'){ Set-Content build\setup\stub\$n 'stub' }
Add-Type -AssemblyName System.IO.Compression.FileSystem, System.Windows.Forms, System.Drawing
[IO.Compression.ZipFile]::CreateFromDirectory("$pwd\build\setup\stub","$pwd\build\setup\stub.zip")
& C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /warnaserror+ /target:winexe /out:build\setup\S.exe /win32icon:build\app.ico /win32manifest:windows\setup.manifest /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:Microsoft.CSharp.dll /r:System.Core.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll "/resource:dist\PhoneMic.exe,app" "/resource:dist\PhoneMic.apk,apk" "/resource:build\setup\stub.zip,driver" windows\Setup.cs windows\Audio.cs
if ($LASTEXITCODE) { throw 'compile failed' }
$a=[Reflection.Assembly]::LoadFile("$pwd\build\setup\S.exe")
$t=$a.GetType('PhoneMic.Installer')
foreach($i in 1,2){ [void]$t.GetMethod('CopyFiles').Invoke($null,@("$pwd\build\setup\out")) }  # twice: upgrade over an existing copy
"picked: " + $t.GetMethod('DriverSetup').Invoke($null,@("$pwd\build\setup\out"))
foreach($f in 'PhoneMic.exe','PhoneMic.apk'){ "$f identical: " + ((Get-FileHash dist\$f).Hash -eq (Get-FileHash build\setup\out\$f).Hash) }
$f=[Activator]::CreateInstance($a.GetType('PhoneMic.SetupForm'))
$f.ShowInTaskbar=$false; $f.Show(); [Windows.Forms.Application]::DoEvents()
$b=New-Object Drawing.Bitmap $f.Width,$f.Height; $f.DrawToBitmap($b,(New-Object Drawing.Rectangle 0,0,$f.Width,$f.Height)); $b.Save("$pwd\build\test\setup.png"); $f.Close()
