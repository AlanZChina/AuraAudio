$ErrorActionPreference="Stop"
Set-Location $PSScriptRoot
dotnet publish -c Release
if ($LASTEXITCODE) { throw "Publish failed" }
$app="bin\Release\net10.0-windows10.0.19041.0\win-x64\publish\EZSound.exe"
$check=Start-Process -FilePath $app -ArgumentList '--self-test' -PassThru -Wait
if ($check.ExitCode -ne 0) { throw "Preference test failed" }
wix build Setup.wxs -arch x64 -o bin\EZSound.msi
if ($LASTEXITCODE) { throw "MSI build failed" }
