# The pieces of the program that the website is made of. site\pieces.js runs it inside tools\pictures.ps1.
Go 'Folders'
if($th -eq 'dark'){
$rects=[ordered]@{}; $k=[Windows.PresentationSource]::FromVisual($window).CompositionTarget.TransformToDevice.M11; $o=[Rc]::Of([Windows.PresentationSource]::FromVisual($window).Handle)
function Rect($n,$e){ $a=$e.PointToScreen((New-Object Windows.Point 0,0)); $b=$e.PointToScreen((New-Object Windows.Point $e.ActualWidth,$e.ActualHeight)); $rects[$n]=@((([math]::Min($a.X,$b.X)-$o[0])/$k),(($a.Y-$o[1])/$k),([math]::Abs($b.X-$a.X)/$k),(($b.Y-$a.Y)/$k)) }
$side=$window.FindName('FoldersSide'); $ch=$window.FindName('LookChoices').Children
$card=$window.FindName('LookScroll'); while($card.GetType().Name -ne 'Border' -or $card.ActualWidth -lt 300){ $card=[Windows.Media.VisualTreeHelper]::GetParent($card) }
$parts=[ordered]@{ list=$window.FindName('DropCard'); opts=$side.Children[1]; stage=$window.FindName('Stage'); color=$ch[0]; sym=$ch[1]; ways=$ch[2]; apply=$window.FindName('ApplyButton'); side=$window.FindName('Side'); card=$card }
foreach($n in $parts.Keys){ Rect $n $parts[$n] }
foreach($n in 'list','opts','stage','color','sym','ways'){ $parts[$n].Opacity=0 }; $window.FindName('ButtonsPanel').Opacity=0; Shot 'base'
foreach($n in 'list','opts','stage','color','sym','ways'){ $parts[$n].Opacity=1 }; $window.FindName('ButtonsPanel').Opacity=1
[IO.File]::WriteAllText("$out\$lang-rects.json",(ConvertTo-Json $rects))
}
if($lang -eq 'en' -and $th -eq 'dark'){
$L=$pr.GetType('CrystalFolders.Looks'); $all=@{}; foreach($c in $L.GetProperty('All').GetValue($null)){ if($c.Glyph){ $all[$c.Key]=$c } }
$keys='Star Heart Home People Person Calendar Mail Phone Key Tag Gift Idea Fire Globe Work Document Archive Money Building Cart Shield Study Book Science Trophy Image Video Music Camera Paint Headphones Code Computer Data Download Cloud Settings Tools Food Coffee Health Sport Games Animals Plant Travel Car Rocket Bookmark Flag Pin Bell Crown Diamond Sparkle Umbrella Smile Lightning Receipt Wallet Chart Guitar Pizza Cake Tree Sun Moon Cat Puzzle Compass'.Split(' ')
$texts='2026',[char]::ConvertFromUtf32(0x1F680),[char]::ConvertFromUtf32(0x1F3A7),[char]::ConvertFromUtf32(0x1F3AE),[char]::ConvertFromUtf32(0x1F355),[char]::ConvertFromUtf32(0x1F3A8),[char]::ConvertFromUtf32(0x1F308),[char]::ConvertFromUtf32(0x1F431),[char]::ConvertFromUtf32(0x26BD),[char]::ConvertFromUtf32(0x1F382),[char]::ConvertFromUtf32(0x1F525),[char]::ConvertFromUtf32(0x1F3C6),[char]::ConvertFromUtf32(0x1F48E)
$cells=@(); $v=New-Object Windows.Media.DrawingVisual; $dc=$v.RenderOpen(); $white=[Windows.Media.Colors]::White; $let=$pr.GetType('CrystalFolders.Lettering')
foreach($n in $keys){ $c=$all[$n]; if(!$c){ "no $n"; continue }; $i=$cells.Count; $cells+=$n; $x=160*($i%12)+80; $y=160*[math]::Floor($i/12)+80
 $f=New-Object Windows.Media.FormattedText $c.Glyph,([Globalization.CultureInfo]::InvariantCulture),'LeftToRight',(New-Object Windows.Media.Typeface $c.Font,([Windows.FontStyles]::Normal),([Windows.FontWeights]::Normal),([Windows.FontStretches]::Normal)),138,([Windows.Media.Brushes]::White),1; $dc.DrawText($f,(New-Object Windows.Point ($x-$f.Width/2),($y-$f.Height/2))) }
foreach($n in $texts){ $i=$cells.Count; $cells+=$n; $let.GetMethod('Draw').Invoke($null,@($dc,[string]$n,$white,[Windows.Point]::new(160*($i%12)+80,160*[math]::Floor($i/12)+80),[double]150,[double]134)) }
$dc.Close(); $b=New-Object Windows.Media.Imaging.RenderTargetBitmap 1920,1120,96,96,([Windows.Media.PixelFormats]::Pbgra32); $b.Render($v); Write-Png $b 'signs'
[IO.File]::WriteAllText("$out\signs.json",(ConvertTo-Json $cells))
# the eight shapes of a folder, as the program draws them
$FA=$pr.GetType('CrystalFolders.FolderArt'); $FI=$pr.GetType('CrystalFolders.Finish'); $FF=$pr.GetType('CrystalFolders.FolderForm'); $draw=$FA.GetMethods()|?{$_.Name -eq 'Draw' -and $_.IsStatic -and $_.GetParameters().Count -ge 8}|select -First 1
$v=New-Object Windows.Media.DrawingVisual; $dc=$v.RenderOpen(); $col={param($h)[Windows.Media.ColorConverter]::ConvertFromString($h)}; $two=@(@('#1787E0','#22B8D6'),@('#E5569B','#9B5DE0'),@('#12A594','#3FAE55'),@('#5B6CE0','#22B8D6'),@('#F9812A','#E5484D'),@('#FFC83D','#F9812A'),@('#9B5DE0','#5B6CE0'),@('#22B8D6','#5B6CE0')); $gl='Star Heart Leaf Cloud Fire Document Music Moon'.Split(' '); $gl[2]='Plant'
for($i=0;$i -lt 8;$i++){ $fin=[Activator]::CreateInstance($FI,@(100,4,'',$null,[Enum]::ToObject($FF,$i))); $dc.PushTransform((New-Object Windows.Media.TranslateTransform (512*($i%4)),(440*[math]::Floor($i/4)))); $c=$all[$gl[$i]]; $draw.Invoke($null,[object[]]@($dc,[double]440,(& $col $two[$i][0]).PSObject.BaseObject,$c.Glyph,$c.Font,$null,$false,$fin.PSObject.BaseObject,(& $col $two[$i][1]).PSObject.BaseObject)); $dc.Pop() }
$dc.Close(); $b=New-Object Windows.Media.Imaging.RenderTargetBitmap 2048,880,96,96,([Windows.Media.PixelFormats]::Pbgra32); $b.Render($v); Write-Png $b 'forms'
Pic "$out\photo0.jpg" '#5BB8F0' '#FFD9A0' '#1F6E5A'; Pic "$out\photo1.jpg" '#FF9A5A' '#FFE29A' '#7A2E4D'; Pic "$out\photo2.jpg" '#5B2A86' '#F0569B' '#2A1248'; Pic "$out\photo3.jpg" '#2A86C8' '#9FE8E0' '#0F4C6B'; Pic "$out\photo4.jpg" '#F47C7C' '#FFD0B0' '#5A2A4A'
}
