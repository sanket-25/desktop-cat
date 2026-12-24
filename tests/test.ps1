# Drives the real Cat class: every menu item, petting, dragging, saving, quitting.
#   tests\test.ps1                          tests the source code
#   tests\test.ps1 -Exe dist\TinyCat.exe    tests the built app
param([string]$Exe)
$ErrorActionPreference='Stop'
$refs='PresentationCore','PresentationFramework','WindowsBase','System.Xaml','System.Windows.Forms','System.Drawing'
Add-Type -AssemblyName $refs
if($Exe){ $asm=[Reflection.Assembly]::LoadFile((Resolve-Path $Exe).Path) }
else { $code=Get-Content -LiteralPath (Join-Path $PSScriptRoot '..\TinyCat.cs') -Raw -Encoding UTF8
  Add-Type -TypeDefinition $code -ReferencedAssemblies $refs; $asm=('TinyCat.Cat' -as [type]).Assembly }
$dir=Join-Path ([IO.Path]::GetTempPath()) ('TinyCatTest'+[guid]::NewGuid().ToString('N'))
$app=New-Object Windows.Application; $app.ShutdownMode='OnExplicitShutdown'
$script:cat=$asm.GetType('TinyCat.Cat').GetConstructor([type[]]@([string])).Invoke([object[]]@([string]$dir))
$fl=[Reflection.BindingFlags]'NonPublic,Public,Instance'
function Get-F($n){ ,$script:cat.GetType().GetField($n,$fl).GetValue($script:cat) }
function Set-F($n,$v){ $script:cat.GetType().GetField($n,$fl).SetValue($script:cat,$v) }
function Invoke-M($n){ [void]$script:cat.GetType().GetMethod($n,$fl).Invoke($script:cat,@()) }
function Wait-Ms($ms){ $fr=New-Object Windows.Threading.DispatcherFrame; $tm=New-Object Windows.Threading.DispatcherTimer
  $tm.Interval=[timespan]::FromMilliseconds($ms); $tm.add_Tick({$tm.Stop();$fr.Continue=$false}.GetNewClosure()); $tm.Start(); [Windows.Threading.Dispatcher]::PushFrame($fr) }
$script:bad=0
function Check($n,$ok,$info){ if(-not $ok){$script:bad++}; "$(if($ok){'PASS'}else{'FAIL'}) $n $info" }
function Mood { (Get-F 'view').Mood.ToString() }
Invoke-M 'Start'; Wait-Ms 300
Check 'greets' ((Mood) -eq 'Happy') (Mood)
$m=Get-F 'menu'
function Click($text){ ($m.Items | ? Text -eq $text).PerformClick(); Wait-Ms 150 }
Click 'Play with the ball'; Check 'ball' ((Mood) -in 'Ball','Crouch','Leap' -and (Get-F 'ballWin').IsVisible) (Mood)
Click 'Chase my mouse'; Check 'chase' ((Mood) -in 'Chase','Crouch','Leap') (Mood)
Check 'ball put away' (-not (Get-F 'ballWin').IsVisible) ''
Click 'Take a nap'; Check 'nap' ((Mood) -eq 'Sleep') (Mood)
Click 'Come here'; Check 'come' ((Mood) -in 'Run','Sit') (Mood)
$w=Get-F 'win'
function Send-Mouse($name){ $a=New-Object Windows.Input.MouseButtonEventArgs([Windows.Input.Mouse]::PrimaryDevice,0,[Windows.Input.MouseButton]::Left)
  $a.RoutedEvent=[Windows.UIElement]::$name; $w.RaiseEvent($a) }
Click 'Take a nap'; Send-Mouse MouseLeftButtonDownEvent; Send-Mouse MouseLeftButtonUpEvent; Wait-Ms 100
Check 'click pets' ((Mood) -eq 'Happy') (Mood)
# drag: button down, then pointer 200px away from where it was pressed
Set-F 'pressed' $true; $p=Get-F 'cursor'; Set-F 'pressAt' (New-Object Windows.Point(($p.X+200),$p.Y)); Wait-Ms 150
Check 'drag holds' ((Mood) -eq 'Held') (Mood)
Invoke-M 'Release'; Wait-Ms 100; Check 'drop' ((Mood) -eq 'Sit') (Mood)
foreach($g in 'Colour','Size'){ $i=0; foreach($it in ($m.Items | ? Text -eq $g).DropDownItems){ $it.PerformClick(); Wait-Ms 60
  $v=(Get-Content "$dir\settings.txt").Split(' ')[$(if($g -eq 'Colour'){0}else{1})]; Check "$g $($it.Text)" ($v -eq "$i") ''; $i++ } }
Click 'Chases the mouse by itself'; Check 'setting saved' ((Get-Content "$dir\settings.txt") -eq '3 2 0') (Get-Content "$dir\settings.txt")
$c2=$asm.GetType('TinyCat.Cat').GetConstructor([type[]]@([string])).Invoke([object[]]@([string]$dir)); [void]$c2.GetType().GetMethod('LoadSettings',$fl).Invoke($c2,@())
Check 'setting reloaded' ($c2.GetType().GetField('coat',$fl).GetValue($c2) -eq 3 -and -not $c2.GetType().GetField('follow',$fl).GetValue($c2)) ''
$script:quitClicked=$false
$wd=New-Object Windows.Threading.DispatcherTimer; $wd.Interval=[timespan]::FromSeconds(8); $wd.add_Tick({ 'FAIL quit did not end the app'; [Environment]::Exit(99) }); $wd.Start()
$go=New-Object Windows.Threading.DispatcherTimer; $go.Interval=[timespan]::FromMilliseconds(300); $go.add_Tick({ $go.Stop(); $script:quitClicked=$true; ($m.Items | ? Text -eq 'Goodbye (quit)').PerformClick() }); $go.Start()
[void]$app.Run(); Check 'quit' $script:quitClicked ''
Remove-Item -Recurse -Force $dir
"failures: $script:bad"; exit $script:bad
