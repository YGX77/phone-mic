# Drives the real window against the simulated phone. Screenshots go to build\test.
Set-Location "$PSScriptRoot\.."
Add-Type -AssemblyName System.Drawing
Add-Type 'using System;using System.Runtime.InteropServices;public static class W{[DllImport("user32.dll")]public static extern bool PrintWindow(IntPtr h,IntPtr dc,uint f);[DllImport("user32.dll")]public static extern bool GetWindowRect(IntPtr h,out R r);[DllImport("user32.dll")]public static extern bool SetProcessDPIAware();[DllImport("user32.dll",CharSet=CharSet.Unicode)]public static extern IntPtr FindWindowEx(IntPtr p,IntPtr a,string c,string t);[DllImport("user32.dll")]public static extern bool PostMessage(IntPtr h,uint m,IntPtr w,IntPtr l);public struct R{public int L,T,Rt,B;}}'
[void][W]::SetProcessDPIAware()
$enc=[Convert]::ToBase64String([Security.Cryptography.ProtectedData]::Protect([Text.Encoding]::UTF8.GetBytes('ABCDE23456'),$null,'CurrentUser'))
$env:PHONEMIC_SETTINGS="$pwd\build\test\settings.txt"
Set-Content $env:PHONEMIC_SETTINGS @($enc,'','','80','2')
$phone=Start-Process java -ArgumentList '-cp','build\test','app.phonemic.FakePhone','11' -PassThru -WindowStyle Hidden
$app=Start-Process dist\PhoneMic.exe -PassThru
Start-Sleep 2; $app.Refresh(); $h=$app.MainWindowHandle
function Save-Shot($n){ $r=New-Object W+R; [void][W]::GetWindowRect($h,[ref]$r); $b=New-Object Drawing.Bitmap ($r.Rt-$r.L),($r.B-$r.T); $g=[Drawing.Graphics]::FromImage($b); $dc=$g.GetHdc(); [void][W]::PrintWindow($h,$dc,2); $g.ReleaseHdc($dc); $b.Save("$pwd\build\test\$n.png") }
function Push-Button($t){ $b=[W]::FindWindowEx($h,[IntPtr]::Zero,[NullString]::Value,$t); "$t button found: $($b -ne [IntPtr]::Zero)"; [void][W]::PostMessage($b,0xF5,0,0) }
Push-Button 'Connect'; Start-Sleep 4; Save-Shot live
Push-Button 'Disconnect'; Start-Sleep 1; Save-Shot off
[void]$app.CloseMainWindow(); "closed cleanly: $($app.WaitForExit(5000)) exit $($app.ExitCode)"
[void]$phone.WaitForExit(15000)
