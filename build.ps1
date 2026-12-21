$ErrorActionPreference="Stop"
Set-Location $PSScriptRoot
dotnet publish -c Release
if ($LASTEXITCODE) { throw "Publish failed" }
$app="bin\Release\net10.0-windows\win-x64\publish\AuraAudio.exe"
$check=Start-Process -FilePath $app -ArgumentList '--self-test' -PassThru -Wait
if ($check.ExitCode -ne 0) { throw "Preference test failed" }
wix build Setup.wxs -arch x64 -o bin\AuraAudio.msi
if ($LASTEXITCODE) { throw "MSI build failed" }
