param([ValidateSet('Start','Stop','Tree','Settings','About','Updates','Snapshot','Light','Dark','Move','Bounds','Maximize','Restore')][string]$Action='Start', [string]$FixtureDir='')
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$scratch=Join-Path $root '.scratch'
$data=Join-Path $scratch 'ui-data'
$exe=Join-Path $root 'src\Upshift.App\bin\x64\Debug\net8.0-windows10.0.19041.0\win-x64\UpscalerManager.exe'
$pidFile=Join-Path $scratch 'ui-pid.txt'
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes
Add-Type @'
using System; using System.Runtime.InteropServices;
public static class ManagerUiNative {
 [DllImport("user32.dll")] public static extern bool MoveWindow(IntPtr h,int x,int y,int w,int height,bool repaint);
 [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h,out Rect r);
 [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h,int cmd);
 [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h,uint msg,IntPtr wp,IntPtr lp);
 public struct Rect { public int Left,Top,Right,Bottom; }
}
'@
if($Action -eq 'Start') {
 if(!(Test-Path $exe)) { throw 'Build Debug x64 first' }
 if(Test-Path $pidFile) {
  $oldProcess=Get-Process -Id ([int][IO.File]::ReadAllText($pidFile)) -ErrorAction SilentlyContinue
  if($oldProcess -and $oldProcess.Path -eq $exe) { throw 'Isolated UI is already running; use Stop first' }
 }
 New-Item -ItemType Directory -Force $data | Out-Null
 if(!(Test-Path (Join-Path $data 'settings.json'))) {
  $settings=@{Language='zh-CN'; AutoCheckUpdates=$false; AmdnrNoteShownFor='1.8'; UseOptiScalerOnRadeon=$true}
  [IO.File]::WriteAllText((Join-Path $data 'settings.json'),($settings | ConvertTo-Json),[Text.UTF8Encoding]::new($false))
 }
 if($FixtureDir) {
  $fixturePath=[IO.Path]::GetFullPath((Join-Path $root $FixtureDir))
  if(!$fixturePath.StartsWith($scratch+'\',[StringComparison]::OrdinalIgnoreCase)) { throw 'FixtureDir must be inside this repository .scratch directory' }
  $fixture=Get-Item $fixturePath
 } else { $fixture=Get-ChildItem (Join-Path $scratch 'regression-*\second-game') -Directory | Sort-Object LastWriteTime -Descending | Select-Object -First 1 }
 if(!$fixture) { throw 'Run fixture regressions from the repository root first' }
 if(!(Test-Path (Join-Path $fixture.FullName '.upshift\manifest.json'))) { throw 'Fixture must have an isolated install manifest' }
 $sha=[Security.Cryptography.SHA1]::Create()
 try { $stableId=([BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($fixture.FullName.TrimEnd('\','/').ToLowerInvariant())),0,6)).Replace('-','').ToLowerInvariant() }
 finally { $sha.Dispose() }
 $library=@(@{Id=$stableId;Name='FSR Model Lab';Source='Manual';InstallDir=$fixture.FullName;TargetDir=$fixture.FullName;Api='D3D12';Is64Bit=$true;ArtworkMatchingVersion=1;ArtworkMissUtc='2099-01-01T00:00:00Z'})
 [IO.File]::WriteAllText((Join-Path $data 'library.json'),(ConvertTo-Json -InputObject $library -Depth 5),[Text.UTF8Encoding]::new($false))
 $env:UPSHIFT_TEST_DATA=$data
 if(Test-Path (Join-Path $root '.tools\dotnet')) { $env:DOTNET_ROOT=Join-Path $root '.tools\dotnet' }
 $process=Start-Process $exe -PassThru
 [IO.File]::WriteAllText($pidFile,[string]$process.Id)
 $process.WaitForInputIdle(10000) | Out-Null
 Write-Output "Isolated Debug UI started: $($process.Id)"
 exit
}
$process=Get-Process -Id ([int][IO.File]::ReadAllText($pidFile))
if($process.Path -ne $exe) { throw 'PID no longer belongs to the isolated Debug executable' }
$handle=$process.MainWindowHandle
$window=[System.Windows.Automation.AutomationElement]::FromHandle($handle)
switch($Action) {
 'Stop' { [ManagerUiNative]::PostMessage($handle,0x10,[IntPtr]::Zero,[IntPtr]::Zero) | Out-Null }
 'Tree' {
  $items=$window.FindAll([System.Windows.Automation.TreeScope]::Descendants,[System.Windows.Automation.Condition]::TrueCondition)
  $items | ForEach-Object { if($_.Current.Name) { '{0}: {1} [{2}]' -f $_.Current.ControlType.ProgrammaticName,$_.Current.Name,$_.Current.AutomationId } }
 }
 {$_ -in 'Settings','About','Updates'} {
  # Character codes keep this script compatible with Windows PowerShell 5's UTF-8-without-BOM handling.
  $name=switch($Action) {
   'Settings' { [string][char]0x8bbe+[char]0x7f6e }
   'About' { [string][char]0x5173+[char]0x4e8e }
   'Updates' { [string][char]0x66f4+[char]0x65b0 }
  }
  $condition=[System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::NameProperty,$name)
  $item=$window.FindFirst([System.Windows.Automation.TreeScope]::Descendants,$condition)
  if(!$item) { throw 'Chinese navigation item not found; set isolated Language to zh-CN and restart' }
  $item.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
 }
 'Snapshot' { [IO.File]::WriteAllText((Join-Path $data 'snap-request.txt'),(Join-Path $scratch 'ui-snapshot.png')) }
 {$_ -in 'Light','Dark'} { [IO.File]::WriteAllText((Join-Path $data 'theme-request.txt'),$Action.ToLowerInvariant()) }
 'Move' { [ManagerUiNative]::MoveWindow($handle,140,110,1060,740,$true) | Out-Null }
 'Bounds' {
  $rect=[ManagerUiNative+Rect]::new()
  [ManagerUiNative]::GetWindowRect($handle,[ref]$rect) | Out-Null
  $rect | ConvertTo-Json
 }
 'Maximize' { [ManagerUiNative]::ShowWindow($handle,3) | Out-Null }
 'Restore' { [ManagerUiNative]::ShowWindow($handle,9) | Out-Null }
}
