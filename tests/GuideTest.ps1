# First start: the guide must open by itself. Clicks through every page and saves build\test\guide.png
Set-Location "$PSScriptRoot\.."
Add-Type -AssemblyName System.Drawing
Add-Type 'using System;using System.Runtime.InteropServices;public static class W{[DllImport("user32.dll")]public static extern bool PrintWindow(IntPtr h,IntPtr dc,uint f);[DllImport("user32.dll")]public static extern bool GetWindowRect(IntPtr h,out R r);[DllImport("user32.dll")]public static extern bool SetProcessDPIAware();[DllImport("user32.dll",CharSet=CharSet.Unicode)]public static extern IntPtr FindWindowEx(IntPtr p,IntPtr a,string c,string t);[DllImport("user32.dll")]public static extern bool PostMessage(IntPtr h,uint m,IntPtr w,IntPtr l);public struct R{public int L,T,Rt,B;}}'
[void][W]::SetProcessDPIAware()
$env:PHONEMIC_SETTINGS="$pwd\build\test\first-run.txt"
Remove-Item $env:PHONEMIC_SETTINGS -ErrorAction Ignore
$no=[NullString]::Value; $z=[IntPtr]::Zero
$app=Start-Process dist\PhoneMic.exe -PassThru
Start-Sleep 3
$h=[W]::FindWindowEx($z,$z,$no,'How to use Phone Mic')
"guide opened by itself: $($h -ne $z)"
$r=New-Object W+R; [void][W]::GetWindowRect($h,[ref]$r); $w=$r.Rt-$r.L; $t=$r.B-$r.T
$sheet=New-Object Drawing.Bitmap ($w*3),($t*2); $sg=[Drawing.Graphics]::FromImage($sheet)
foreach($i in 0..4){
  $b=New-Object Drawing.Bitmap $w,$t; $g=[Drawing.Graphics]::FromImage($b); $dc=$g.GetHdc(); [void][W]::PrintWindow($h,$dc,2); $g.ReleaseHdc($dc)
  $sg.DrawImage($b,($i%3)*$w,[Math]::Floor($i/3)*$t,$w,$t)
  $n=[W]::FindWindowEx($h,$z,$no,$(if($i -lt 4){'Next'}else{'Done'})); "page $($i+1) button: $($n -ne $z)"
  [void][W]::PostMessage($n,0xF5,$z,$z); Start-Sleep -Milliseconds 400
}
$sheet.Save("$pwd\build\test\guide.png")
"guide closed by Done: $([W]::FindWindowEx($z,$z,$no,'How to use Phone Mic') -eq $z)"
$app.Refresh(); [void]$app.CloseMainWindow(); "closed cleanly: $($app.WaitForExit(5000)) exit $($app.ExitCode)"
$app=Start-Process dist\PhoneMic.exe -PassThru; Start-Sleep 2
"not shown the second time: $([W]::FindWindowEx($z,$z,$no,'How to use Phone Mic') -eq $z)"
$app.Refresh(); [void]$app.CloseMainWindow(); [void]$app.WaitForExit(5000)
