# Window at odd sizes, wrong input, double Enter and a long phone name. Saves build\test\layout.png
Set-Location "$PSScriptRoot\.."
Add-Type -AssemblyName System.Drawing
Add-Type 'using System;using System.Runtime.InteropServices;public static class W{[DllImport("user32.dll")]public static extern bool PrintWindow(IntPtr h,IntPtr dc,uint f);[DllImport("user32.dll")]public static extern bool GetWindowRect(IntPtr h,out R r);[DllImport("user32.dll")]public static extern bool SetProcessDPIAware();[DllImport("user32.dll",CharSet=CharSet.Unicode)]public static extern IntPtr FindWindowEx(IntPtr p,IntPtr a,string c,string t);[DllImport("user32.dll")]public static extern bool PostMessage(IntPtr h,uint m,IntPtr w,IntPtr l);[DllImport("user32.dll",CharSet=CharSet.Unicode)]public static extern IntPtr SendMessage(IntPtr h,uint m,IntPtr w,string s);[DllImport("user32.dll")]public static extern bool SetWindowPos(IntPtr h,IntPtr a,int x,int y,int w,int t,uint f);[DllImport("user32.dll")]public static extern bool ShowWindow(IntPtr h,int c);public struct R{public int L,T,Rt,B;}}'
[void][W]::SetProcessDPIAware()
$z=[IntPtr]::Zero; $no=[NullString]::Value
$enc=[Convert]::ToBase64String([Security.Cryptography.ProtectedData]::Protect([Text.Encoding]::UTF8.GetBytes('ABCDE23456'),$null,'CurrentUser'))
$env:PHONEMIC_SETTINGS="$pwd\build\test\layout.txt"
Set-Content $env:PHONEMIC_SETTINGS @($enc,'','','80','2')
$app=Start-Process dist\PhoneMic.exe -PassThru; Start-Sleep 2; $app.Refresh(); $h=$app.MainWindowHandle
$sheet=New-Object Drawing.Bitmap 2000,1000; $sg=[Drawing.Graphics]::FromImage($sheet); $sg.Clear([Drawing.Color]::White); $script:x=0
function Shot($maxH){ $r=New-Object W+R; [void][W]::GetWindowRect($h,[ref]$r); $b=New-Object Drawing.Bitmap ($r.Rt-$r.L),($r.B-$r.T); $g=[Drawing.Graphics]::FromImage($b); $dc=$g.GetHdc(); [void][W]::PrintWindow($h,$dc,2); $g.ReleaseHdc($dc); $k=[Math]::Min(1,$maxH/$b.Height); $w=[int]($b.Width*$k); $sg.DrawImage($b,$script:x,0,$w,[int]($b.Height*$k)); $script:x+=$w+6 }
function Btn($t){ [W]::FindWindowEx($h,$z,$no,$t) }
# the text box is the only child without one of the other names
$edit=$z; $c=$z; while(($c=[W]::FindWindowEx($h,$c,$no,$no)) -ne $z){ if($c -ne (Btn 'Connect') -and $c -ne (Btn 'Settings') -and [W]::FindWindowEx($h,$z,$no,'ABCDE-23456') -eq $c){ $edit=$c } }
"code box found: $($edit -ne $z)"
[void][W]::SendMessage($edit,0x0C,$z,'abc'); [void][W]::PostMessage((Btn 'Connect'),0xF5,$z,$z); Start-Sleep -Milliseconds 500; Shot 480
"short code refused: $((Btn 'Connect') -ne $z)"
[void][W]::SendMessage($edit,0x0C,$z,'abcde 23456')
[void][W]::PostMessage($edit,0x100,[IntPtr]13,$z); [void][W]::PostMessage($edit,0x100,[IntPtr]13,$z); Start-Sleep -Milliseconds 700
"still connecting after Enter twice: $((Btn 'Cancel') -ne $z)"
[void][W]::SetWindowPos($h,$z,0,0,460,640,0x16); Start-Sleep 5; Shot 480
[void][W]::PostMessage((Btn 'Cancel'),0xF5,$z,$z); Start-Sleep -Milliseconds 400
[void][W]::SetWindowPos($h,$z,0,0,100,100,0x16); Start-Sleep -Milliseconds 300; Shot 480
[void][W]::SetWindowPos($h,$z,0,0,1300,700,0x16); Start-Sleep -Milliseconds 300; Shot 480
[void][W]::ShowWindow($h,6); Start-Sleep -Milliseconds 400; [void][W]::ShowWindow($h,9); Start-Sleep -Milliseconds 300
"survived minimise and restore: $(-not $app.HasExited)"
$sheet.Save("$pwd\build\test\layout.png")
[void]$app.CloseMainWindow(); "closed cleanly: $($app.WaitForExit(5000)) exit $($app.ExitCode)"
