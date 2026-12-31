$ErrorActionPreference='Stop'
& "$PSScriptRoot\build.ps1"
# The two test projects share nothing at run time, so run them side by side.
$jobs=foreach($name in 'Core','Windows'){
  Start-Job -ArgumentList $pwd.Path,$name {
    param($root,$name)
    Set-Location -LiteralPath $root
    dotnet test ".\tests\Afterglow.$name.Tests\Afterglow.$name.Tests.csproj" -c Release --no-build
    if($LASTEXITCODE){throw "$name tests failed"}
  }
}
$jobs | Wait-Job | Receive-Job
if($jobs.State -contains 'Failed'){throw 'Tests failed'}
$jobs | Remove-Job
