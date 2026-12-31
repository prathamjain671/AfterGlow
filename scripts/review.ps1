$ErrorActionPreference='Stop'
& "$PSScriptRoot\build.ps1"
$previous=$env:AFTERGLOW_DATA
try {
  $env:AFTERGLOW_DATA=Join-Path $pwd 'artifacts\review-data'
  $p=Start-Process '.\src\Afterglow.App\bin\Release\net10.0-windows10.0.19041.0\AfterGlow.exe' -ArgumentList '--review' -PassThru -Wait -WindowStyle Hidden
} finally {$env:AFTERGLOW_DATA=$previous}
if($p.ExitCode){throw 'Check artifacts\review\error.txt'}
Get-Content -Encoding UTF8 .\artifacts\review\arc.txt
