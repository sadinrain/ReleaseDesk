param([string]$Tag, [string]$Dotnet = 'dotnet', [switch]$NoRestore, [switch]$Local)
$ErrorActionPreference='Stop'
$PSNativeCommandUseErrorActionPreference=$true
Set-Location (Split-Path $PSScriptRoot -Parent)
$version=([xml](Get-Content src/ReleaseDesk.csproj -Raw)).Project.PropertyGroup.Version
if(!$Tag){$Tag="v$version"}
if($Tag -notmatch '^v[0-9]+\.[0-9]+\.[0-9]+$' -or $Tag -ne "v$version"){throw 'Tag/version mismatch'}
$folder="ReleaseDesk-$version-win-x64"
$stage="artifacts/build-$([guid]::NewGuid().ToString('N'))/$folder"
$outputDir=if($Local){'dist/local'}else{'dist'}
New-Item -ItemType Directory -Path $stage,$outputDir -Force|Out-Null
if(!$NoRestore){& $Dotnet restore src --locked-mode}
& $Dotnet publish src -c Release --no-restore -o "artifacts/bin"
Copy-Item -LiteralPath artifacts/bin/ReleaseDesk.exe -Destination "$stage/ReleaseDesk.exe" -Force
Copy-Item -LiteralPath 使用说明.txt,THIRD-PARTY.md -Destination $stage -Force
New-Item -ItemType Directory "$stage/licenses" -Force|Out-Null
Copy-Item -Path licenses/*.txt,licenses/*.md -Destination "$stage/licenses" -Force
if(Get-ChildItem $stage -Recurse -Force | Where-Object {($_.PSIsContainer -and $_.Name -ne 'licenses') -or (!$_.PSIsContainer -and $_.Name -ne 'ReleaseDesk.exe' -and $_.Extension -notin '.txt','.md')}){throw 'Unexpected package contents'}
python ./scripts/aria2.py $stage
if($LASTEXITCODE -ne 0){throw "aria2 bundle failed"}
Copy-Item -LiteralPath "$stage/ReleaseDesk.exe" -Destination $outputDir -Force
Compress-Archive -LiteralPath $stage -DestinationPath "$outputDir/$folder.zip" -CompressionLevel NoCompression -Force
$files=@("$outputDir/$folder.zip","$outputDir/ReleaseDesk.exe")
$files | ForEach-Object { $f=Get-FileHash -LiteralPath $_ -Algorithm SHA256; $f.Hash.ToLowerInvariant()+'  '+(Split-Path -Leaf $f.Path) } | Set-Content -LiteralPath "$outputDir/SHA256SUMS.txt" -Encoding ascii
