<# Save the entire local customization, including untracked source, without changing the real Git index or author identity. #>
param([string]$OutDir = '', [string]$BaseRef = '')
$ErrorActionPreference = 'Stop'
$root=Split-Path $PSScriptRoot -Parent
Push-Location $root
$previousIndex=$env:GIT_INDEX_FILE
try {
 $git=if(Test-Path '.tools\git\cmd\git.exe') { Join-Path $root '.tools\git\cmd\git.exe' } else { 'git' }
 $baseline=Get-Content customization-baseline.json -Raw -Encoding UTF8 | ConvertFrom-Json
 if(!$BaseRef) { $BaseRef=$baseline.upstreamRef }
 if(!$OutDir) { $OutDir="releases\$($baseline.version)\source" }
 $destination=[IO.Path]::GetFullPath((Join-Path $root $OutDir))
 New-Item -ItemType Directory -Force $destination | Out-Null
 New-Item -ItemType Directory -Force .scratch | Out-Null
 $baseCommit=(& $git rev-parse "$BaseRef^{commit}" | Out-String).Trim()
 if($LASTEXITCODE -ne 0) { throw 'Upstream baseline is missing; fetch the referenced tag first' }
 $head=(& $git rev-parse HEAD | Out-String).Trim()
 $branch=(& $git branch --show-current | Out-String).Trim()
 $env:GIT_INDEX_FILE=Join-Path $root ('.scratch\export-index-'+[guid]::NewGuid().ToString('N'))
 & $git read-tree HEAD
 if($LASTEXITCODE -ne 0) { throw 'Cannot initialize export index' }
 & $git add --all
 if($LASTEXITCODE -ne 0) { throw 'Cannot snapshot working source' }
 & $git diff --cached --check $baseCommit
 if($LASTEXITCODE -ne 0) { throw 'Source whitespace check failed' }
 $tree=(& $git write-tree | Out-String).Trim()
 if($LASTEXITCODE -ne 0) { throw 'Cannot snapshot source tree' }
 $patch=Join-Path $destination 'UpscalerManager-customizations.patch'
 & $git diff --cached --binary --full-index "--output=$patch" $baseCommit
 if($LASTEXITCODE -ne 0) { throw 'Cannot export customization patch' }
 & $git archive --format=zip --prefix=UpscalerManager/ "--output=$(Join-Path $destination 'UpscalerManager-source.zip')" $tree
 if($LASTEXITCODE -ne 0) { throw 'Cannot export source archive' }
 & $git read-tree $baseCommit
 & $git apply --cached --check $patch
 if($LASTEXITCODE -ne 0) { throw 'Exported patch does not apply cleanly to its baseline' }
 $record=@{product=$baseline.product;version=$baseline.version;baseRef=$BaseRef;baseCommit=$baseCommit;headCommit=$head;sourceTree=$tree;branch=$branch;utc=[DateTime]::UtcNow.ToString('o')}
 [IO.File]::WriteAllText((Join-Path $destination 'snapshot.json'),($record | ConvertTo-Json),[Text.UTF8Encoding]::new($false))
 $sums=Get-ChildItem $destination -File | Where-Object Name -ne 'SHA256SUMS.txt' | ForEach-Object {
  '{0}  {1}' -f (Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant(),$_.Name
 }
 [IO.File]::WriteAllLines((Join-Path $destination 'SHA256SUMS.txt'),[string[]]$sums,[Text.UTF8Encoding]::new($false))
 Write-Output "Source snapshot and verified patch: $destination"
}
finally { $env:GIT_INDEX_FILE=$previousIndex; Pop-Location }
