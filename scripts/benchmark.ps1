param([switch]$Quick)
$ErrorActionPreference='Stop'
& "$PSScriptRoot\build.ps1"
$arguments='--benchmark'
if($Quick){$arguments+=' --quick'}
$data=Join-Path $pwd 'artifacts\benchmark'
$previous=$env:AFTERGLOW_DATA
try {
  $env:AFTERGLOW_DATA=$data
  $p=Start-Process '.\src\Afterglow.App\bin\Release\net10.0-windows10.0.19041.0\AfterGlow.exe' -ArgumentList $arguments -PassThru -Wait -WindowStyle Hidden
} finally {$env:AFTERGLOW_DATA=$previous}
if($p.ExitCode){throw 'Benchmark failed'}
Get-Content "$data\Bench\metrics.csv"
