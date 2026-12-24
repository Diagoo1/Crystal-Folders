# Runs a script on a desktop of its own that is never shown.  Usage: hidden.ps1 <script> [seconds] [arguments]
param([string]$Script,[int]$Seconds=60,[string]$Rest='')
Add-Type 'using System;using System.Text;using System.Runtime.InteropServices;public static class D{
[DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)]public static extern IntPtr CreateDesktop(string n,IntPtr d,IntPtr m,int f,uint a,IntPtr s);
[DllImport("user32.dll")]public static extern bool CloseDesktop(IntPtr h);
[StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]public struct SI{public int cb;public string r,desk,title;public int x,y,xs,ys,xc,yc,fa,fl;public short sw,cb2;public IntPtr r2,i,o,e;}
[StructLayout(LayoutKind.Sequential)]public struct PI{public IntPtr p,t;public int pid,tid;}
[DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]public static extern bool CreateProcess(string a,StringBuilder c,IntPtr p,IntPtr t,bool i,uint f,IntPtr e,string d,ref SI s,out PI pi);}'
$name="CrystalTest$PID"; $desk=[D]::CreateDesktop($name,[IntPtr]::Zero,[IntPtr]::Zero,0,0x10000000,[IntPtr]::Zero)
if($desk -eq [IntPtr]::Zero){throw 'The hidden desktop was not made; nothing was started.'}
$out="$env:TEMP\hidden-$PID.txt"; $si=New-Object D+SI; $si.cb=[Runtime.InteropServices.Marshal]::SizeOf($si); $si.desk="WinSta0\$name"; $pi=New-Object D+PI
$cmd=New-Object Text.StringBuilder "powershell.exe -NoProfile -ExecutionPolicy Bypass -Command `"& { try { & '$Script' $Rest } catch { `$_ ; `$_.ScriptStackTrace } } *>&1 | Out-File -Encoding utf8 '$out'`""
if(-not [D]::CreateProcess([NullString]::Value,$cmd,[IntPtr]::Zero,[IntPtr]::Zero,$false,0x08000000,[IntPtr]::Zero,$PSScriptRoot,[ref]$si,[ref]$pi)){throw "The script was not started: $([Runtime.InteropServices.Marshal]::GetLastWin32Error())"}
$p=Get-Process -Id $pi.pid; if(-not $p.WaitForExit($Seconds*1000)){ "timed out after $Seconds s"; Stop-Process -Id $pi.pid }
Get-Content $out -Encoding utf8; Remove-Item $out; [D]::CloseDesktop($desk)|Out-Null
