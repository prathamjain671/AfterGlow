$ErrorActionPreference='Stop'
Set-Location -LiteralPath (Split-Path $PSScriptRoot)
dotnet --info
if($LASTEXITCODE){throw 'SDK unavailable'}
dotnet restore .\Afterglow.slnx --locked-mode
if($LASTEXITCODE){throw 'Restore failed'}
dotnet build .\Afterglow.slnx -c Release --no-restore
if($LASTEXITCODE){throw 'Build failed'}

