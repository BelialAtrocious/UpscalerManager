<# Build, run fixture regressions, and produce the independently branded Velopack installer. #>
param([string]$OutDir = '')
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
Push-Location $root
try {
 if(Test-Path '.tools\dotnet\dotnet.exe') {
  $env:DOTNET_CLI_HOME=Join-Path $root '.tools\dotnet-home'
  $env:NUGET_PACKAGES=Join-Path $root '.tools\nuget'
  $env:PATH=(Join-Path $root '.tools\dotnet')+';'+$env:PATH
 }
 $version=([xml][IO.File]::ReadAllText((Join-Path $root 'Directory.Build.props'))).Project.PropertyGroup.Version
 if(!$OutDir) { $OutDir="releases\$version" }
 $publishDir="releases\.publish-$version-$([guid]::NewGuid().ToString('N'))"
 & dotnet build Upshift.sln -p:Platform=x64 -p:TreatWarningsAsErrors=true -nologo -v:minimal
 if($LASTEXITCODE -ne 0) { throw 'Debug build failed' }
 & dotnet run --project tests/Upshift.Regression
 if($LASTEXITCODE -ne 0) { throw 'Fixture regression failed' }
 & powershell -NoProfile -ExecutionPolicy Bypass -File build/package.ps1 -OutDir $OutDir -PublishDir $publishDir
 if($LASTEXITCODE -ne 0) { throw 'Installer packaging failed' }
 $outPath=[IO.Path]::GetFullPath((Join-Path $root $OutDir))
 $sums=Get-ChildItem $outPath -File | Where-Object { $_.Extension -in '.exe','.zip','.nupkg' } | ForEach-Object {
  '{0}  {1}' -f (Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant(),$_.Name
 }
 [IO.File]::WriteAllLines((Join-Path $outPath 'SHA256SUMS.txt'),[string[]]$sums,[Text.UTF8Encoding]::new($false))
 Write-Output "Installer ready: $outPath\UpscalerManager-Setup-x64.exe"
}
finally { Pop-Location }
