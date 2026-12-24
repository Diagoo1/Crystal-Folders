# Draws every screen of the program into .png files, without a visible window. tools\pictures.js runs it and puts them in frames.
# Settings come from the environment: CF_LANG, CF_THEME, CF_OUT
$ErrorActionPreference = 'Stop'
$lang = if ($env:CF_LANG) { $env:CF_LANG } else { 'en' }; $out = $env:CF_OUT; $data = Join-Path $env:TEMP "CrystalPictures-$PID"
New-Item -ItemType Directory -Force $out, $data | Out-Null
Add-Type -AssemblyName PresentationFramework, PresentationCore, WindowsBase
$program = [Reflection.Assembly]::LoadFrom((Join-Path (Split-Path $PSScriptRoot) 'artifacts\CrystalFolders.exe'))
$type = $program.GetType('CrystalFolders.App')
[Runtime.CompilerServices.RuntimeHelpers]::RunModuleConstructor($program.ManifestModule.ModuleHandle)
[Windows.Application]::ResourceAssembly = $program
$dark = if ($env:CF_THEME) { $env:CF_THEME } else { '' }
[IO.File]::WriteAllText("$data\settings.json", "{`"Language`":`"$lang`",`"Theme`":`"$dark`",`"AutoUpdate`":false}")
$app = [Activator]::CreateInstance($type); $app.InitializeComponent(); $app.ShutdownMode = 'OnExplicitShutdown'
$type.GetProperty('DataFolder').GetSetMethod($true).Invoke($null, [object[]]@([string]$data))
$settings = $program.GetType('CrystalFolders.Engine.Settings').GetMethod('Load').Invoke($null, [object[]]@([string]$data))
$type.GetProperty('Settings').GetSetMethod($true).Invoke($null, [object[]]@($settings.PSObject.BaseObject))
function Pump($ms) {
    $frame = New-Object Windows.Threading.DispatcherFrame
    $timer = New-Object Windows.Threading.DispatcherTimer; $timer.Interval = [TimeSpan]::FromMilliseconds($ms)
    $timer.Add_Tick({ $timer.Stop(); $frame.Continue = $false }.GetNewClosure()); $timer.Start()
    [Windows.Threading.Dispatcher]::PushFrame($frame)
}
# Inside the dispatcher, as in the program itself: without it, what comes after an await is lost
$app.Dispatcher.Invoke([Action]{
Pump 1500 # the program starts by itself and opens its window
$script:window = $app.MainWindow; $window.Width = 1000; $window.Height = 786; Pump 500
$bf=[Reflection.BindingFlags]'NonPublic,Instance,Public'; $nav=$window.FindName('Nav'); $th=$env:CF_THEME
function F($o,$n){ $o.GetType().GetField($n,$bf).GetValue($o) }
function All($e,$t){ for($n=0;$n -lt [Windows.Media.VisualTreeHelper]::GetChildrenCount($e);$n++){ $c=[Windows.Media.VisualTreeHelper]::GetChild($e,$n); if($c.GetType().Name -eq $t){$c}; All $c $t } }
function View($t){ foreach($s in [Windows.PresentationSource]::CurrentSources){ if($s.RootVisual -and $s.RootVisual.IsVisible){ $v=@(All $s.RootVisual $t)[0]; if($v){return $v} } } }
$pr=$window.GetType().Assembly; $A=$pr.GetType('CrystalFolders.App')
function Conf { $A.GetProperty('Settings').GetValue($null) }
function T($k){ $A.GetMethod('Text').Invoke($null,@($k)) }
Add-Type 'using System;using System.Runtime.InteropServices;public static class Rc{public struct R{public int L,T,Rt,B;}[DllImport("user32.dll")]public static extern bool GetWindowRect(IntPtr h,out R r);public static int[] Of(IntPtr h){R r;GetWindowRect(h,out r);return new[]{r.L,r.T,r.Rt,r.B};}}'
function Press($b){ $b.RaiseEvent((New-Object Windows.RoutedEventArgs ([Windows.Controls.Primitives.ButtonBase]::ClickEvent))) }
function Draw($root,$w,$h){ $b=New-Object Windows.Media.Imaging.RenderTargetBitmap ([int]($w*2)),([int]($h*2)),192,192,([Windows.Media.PixelFormats]::Pbgra32); $b.Render($root); $b }
function Write-Png($b,$name){ $p=New-Object Windows.Media.Imaging.PngBitmapEncoder;$p.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($b));$f=[IO.File]::Create((Join-Path $out "$lang-$th-$name.png"));$p.Save($f);$f.Close() }
# The window with everything that floats over it, on nothing
function Shot($name){ $window.FindName('Notice').Hide(); Pump 450
 $me=[Windows.PresentationSource]::FromVisual($window); $k=$me.CompositionTarget.TransformToDevice.M11; $o=[Rc]::Of($me.Handle); $w=$window.ActualWidth;$h=$window.ActualHeight
 $parts=@(); foreach($s in [Windows.PresentationSource]::CurrentSources){ if($s -ne $me -and $s.RootVisual -and $s.RootVisual.IsVisible -and $s.RootVisual.ActualWidth -gt 20){ $r=[Rc]::Of($s.Handle); $parts+=,@($s.RootVisual,(($r[0]-$o[0])/$k),(($r[1]-$o[1])/$k)) } }
 $x0=0;$y0=0;$x1=$w;$y1=$h; foreach($p in $parts){ $x0=[math]::Min($x0,$p[1]);$y0=[math]::Min($y0,$p[2]);$x1=[math]::Max($x1,$p[1]+$p[0].ActualWidth);$y1=[math]::Max($y1,$p[2]+$p[0].ActualHeight) }
 $v=New-Object Windows.Media.DrawingVisual; $dc=$v.RenderOpen(); $dc.PushTransform((New-Object Windows.Media.TranslateTransform (-$x0),(-$y0)))
 $dc.PushClip((New-Object Windows.Media.RectangleGeometry (New-Object Windows.Rect 0,0,$w,$h),10,10)); $dc.DrawImage((Draw $me.RootVisual $w $h),(New-Object Windows.Rect 0,0,$w,$h)); $dc.Pop()
 foreach($p in $parts){ $pw=$p[0].ActualWidth;$ph=$p[0].ActualHeight; $dc.DrawImage((Draw $p[0] $pw $ph),(New-Object Windows.Rect $p[1],$p[2],$pw,$ph)) }; $dc.Pop(); $dc.Close()
 if($parts.Count -eq 1){ Write-Png (Draw $parts[0][0] $parts[0][0].ActualWidth $parts[0][0].ActualHeight) "$name-card" }
 $b=New-Object Windows.Media.Imaging.RenderTargetBitmap ([int](($x1-$x0)*2)),([int](($y1-$y0)*2)),192,192,([Windows.Media.PixelFormats]::Pbgra32); $b.Render($v)
 Write-Png $b $name; "$name $($b.PixelWidth)x$($b.PixelHeight) popups $($parts.Count)" }
function Go($tag){ $nav.SelectedItem=$nav.Items|?{$_.Tag -eq $tag}; Pump 900 }
function Card($button,$name){ Press $window.FindName($button); Pump 1000; Shot $name }
function Shut { (F $window '_choices').Hide(); Pump 500 }
function Yes($view){ $b=@(All ([Windows.PresentationSource]::FromVisual($view).RootVisual) 'Button'|?{$_.Name -eq 'PrimaryButton'})[0]; Press $b; Pump 2600 }
function No { $b=foreach($s in [Windows.PresentationSource]::CurrentSources){ if($s.RootVisual){ All $s.RootVisual 'Button'|?{$_.IsVisible -and "$($_.Content)" -in (T 'Dialog_Cancel'),(T 'Dialog_Close')} } }; if($b){ Press @($b)[0]; Pump 900 } }
$ar=$lang -eq 'ar'
$base="C:\Users\Public\Documents\$(@{'en-dark'='Work';'en-light'='Studio';'ar-dark'='Files';'ar-light'='Office'}["$lang-$th"])"
if(Test-Path $base){ throw "$base is there already, nothing done" }
$names=if($ar){'صور العيلة','فواتير 2026','عملاء','موسيقى','سفر','برمجة'}else{'Family photos','Invoices 2026','Clients','Music','Travel','Projects'}
Add-Type -AssemblyName System.Drawing
function Pic($f,$a,$b,$c){ $m=New-Object Drawing.Bitmap 640,480; $g=[Drawing.Graphics]::FromImage($m); $g.SmoothingMode='AntiAlias'; $br=New-Object Drawing.Drawing2D.LinearGradientBrush (New-Object Drawing.Rectangle 0,0,640,480),([Drawing.ColorTranslator]::FromHtml($a)),([Drawing.ColorTranslator]::FromHtml($b)),75; $g.FillRectangle($br,0,0,640,480); $g.FillEllipse((New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(230,255,250,235))),430,70,96,96)
 $n=0; foreach($q in @(@(0,330,170,200,360,350,640,250),@(0,420,230,290,430,410,640,340))){ $n++; $pts=[Drawing.Point[]]@((New-Object Drawing.Point 0,480),(New-Object Drawing.Point $q[0],$q[1]),(New-Object Drawing.Point $q[2],$q[3]),(New-Object Drawing.Point $q[4],$q[5]),(New-Object Drawing.Point $q[6],$q[7]),(New-Object Drawing.Point 640,480)); $g.FillPolygon((New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(90+110*($n-1),[Drawing.ColorTranslator]::FromHtml($c)))),$pts) }
 $m.Save($f); $g.Dispose(); $m.Dispose() }
try{
$dirs=foreach($n in $names){ (New-Item -ItemType Directory -Force "$base\$n").FullName }
Pic "$($dirs[0])\$(if($ar){'البحيرة'}else{'Lake'}).jpg" '#5BB8F0' '#FFD9A0' '#1F6E5A'; New-Item -ItemType Directory "$($dirs[3])\Album"|Out-Null; Pic "$($dirs[3])\Album\folder.jpg" '#5B2A86' '#F0569B' '#2A1248'; Pic "$($dirs[4])\$(if($ar){'الغروب'}else{'Sunset'}).jpg" '#FF9A5A' '#FFE29A' '#7A2E4D'
$window.Folders.Clear(); $window.Open([string[]]$dirs); Pump 900
$sw=$window.FindName('Swatches'); $sw.SelectedIndex=6; Pump 300
Card 'SuggestButton' 'suggest'; Yes (View 'SuggestView')
Shot 'folders'
Card 'FormButton' 'shapes'; Press (@(All (View 'FormPick') 'Button')[3]); Pump 300; Shut
Card 'MoreButton' 'symbols'; Shut; No
Card 'AdjustButton' 'adjust'; Shut
Press $window.FindName('AnyColorButton'); Pump 1000; $t=@(All (View 'ColorCard') 'ToggleButton'|?{$_.Width -eq 40}); Press $t[2]; Pump 700; Shot 'colors'; Shut
Press $window.FindName('LettersButton'); Pump 1000; Shot 'letters'; $b=@(All (View 'LettersCard') 'TextBox')[0]; $b.Text='2026'; Pump 500; Shut
$fl=$window.FindName('FolderList'); $fl.SelectedItems.Add($window.Folders[1]); $fl.SelectedItems.Add($window.Folders[5]); Pump 300; Press $window.FindName('ApplyButton'); Pump 2500; Shot 'marked'; $fl.UnselectAll(); Pump 200
Card 'CoversButton' 'covers'; $v=View 'SuggestView'; foreach($c in @(All $v 'CheckBox')){ $c.IsChecked=$true }; Pump 300; Shot 'covers'; Yes $v; Shot 'folders2'
Press $window.FindName('CompareButton'); Pump 1200; Shot 'compare'; No
Press $window.FindName('MenuButton'); Pump 1100; Shot 'menu'; Press $window.FindName('MenuButton'); Pump 900
Go 'Library'; $lt=@(All $window.FindName('LibraryPage') 'SlideList')[0]; $lt.SelectedIndex=1; Pump 1600; Shot 'library'
Go 'History'; Shot 'history'
Go 'Settings'; Shot 'settings'; $st=$window.FindName('SettingsPage').FindName('Tabs'); $st.SelectedIndex=3; Pump 700; Shot 'windows'; $st.SelectedIndex=1; Pump 700; Shot 'settings-folders'
Go 'About'; Pump 900; Shot 'about'
$night="$base\$(if($ar){'ليل'}else{'Night'}).jpg"; Copy-Item "$($dirs[3])\Album\folder.jpg" $night; $window.Open([string[]]@((Get-ChildItem $dirs[4] -Filter *.jpg).FullName,(Get-ChildItem $dirs[0] -Filter *.jpg).FullName,$night)); Pump 2200; Shot 'converter'
if($env:CF_MORE){ . $env:CF_MORE } # the website takes its own pieces
}catch{ [IO.File]::WriteAllText("$out\error-$lang-$th.txt","$_ line $($_.InvocationInfo.ScriptLineNumber)") } finally { Get-ChildItem $base -Recurse -Force|%{$_.Attributes='Normal'}; Remove-Item $base -Recurse -Force; "left $(Test-Path $base)" }
$window.Close()
})
Get-ChildItem $data -Recurse -Force | ForEach-Object { $_.Attributes = 'Normal' }; Remove-Item $data -Recurse -Force
