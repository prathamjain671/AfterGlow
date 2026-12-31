# Builds the standalone EXE and a release ZIP in artifacts\release.
# -SkipTests is for CI, where the tests already ran in their own job.
param([switch]$SkipTests)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath (Split-Path $PSScriptRoot)
if(!$SkipTests){& "$PSScriptRoot\test.ps1"}
$stage=Join-Path "$pwd\artifacts" ("publish-"+[Guid]::NewGuid().ToString('N'))
# The publish lock file matches the pinned SDK. A newer SDK carries a newer
# runtime, so it restores without the lock instead of failing with NU1004.
$pinned=(Get-Content -Raw .\global.json | ConvertFrom-Json).sdk.version
if((dotnet --version) -eq $pinned){$restore='-p:NuGetLockFilePath=packages.publish.lock.json','-p:RestoreLockedMode=true'}
else{$restore=,'-p:RestorePackagesWithLockFile=false'}
dotnet publish .\src\Afterglow.App\Afterglow.App.csproj -c Release -r win-x64 --self-contained true @restore -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:PublishTrimmed=false -p:DebugType=None -p:DebugSymbols=false -o $stage
if($LASTEXITCODE){throw 'Publish failed'}
if((Get-ChildItem -LiteralPath $stage -Force).Count -ne 1){throw 'Unexpected publish contents'}

# Launch the EXE alone, from a path with spaces, with its own data folder.
$folder=Join-Path $env:TEMP ("AfterGlow Release "+[Guid]::NewGuid().ToString('N'))
$data=Join-Path $folder 'data'
[IO.Directory]::CreateDirectory($data) | Out-Null
$test=Join-Path $folder 'AfterGlow.exe'
Copy-Item -LiteralPath (Join-Path $stage 'AfterGlow.exe') -Destination $test
$previous=$env:AFTERGLOW_DATA
try {
  $env:AFTERGLOW_DATA=$data
  $p=Start-Process -FilePath $test -WorkingDirectory $folder -ArgumentList '--self-test' -PassThru -Wait -WindowStyle Hidden
} finally {$env:AFTERGLOW_DATA=$previous}
Get-Content (Join-Path $data 'self-test.txt') -Encoding UTF8
if($p.ExitCode){throw 'Isolated self test failed'}

$release=Join-Path $pwd 'artifacts\release'
$package=Join-Path $release 'AfterGlow'
[IO.Directory]::CreateDirectory($package) | Out-Null
Copy-Item -LiteralPath (Join-Path $stage 'AfterGlow.exe'),'LICENSE','THIRD-PARTY-NOTICES.md','PRIVACY.md' -Destination $package -Force
Copy-Item -LiteralPath 'licenses' -Destination $package -Recurse -Force
$version=([xml](Get-Content -Raw .\src\Afterglow.App\Afterglow.App.csproj)).Project.PropertyGroup.Version
$zip=Join-Path $release "AfterGlow-$version-win-x64.zip"
Compress-Archive -LiteralPath $package -DestinationPath $zip -Force
$hash=(Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
[IO.File]::WriteAllText("$zip.sha256","$hash  $(Split-Path $zip -Leaf)`n")
Get-Item -LiteralPath $zip
Write-Host "SHA-256 $hash"
