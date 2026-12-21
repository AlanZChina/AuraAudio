# Isolated build only. Does not install, sign, register or load anything.
param([Parameter(Mandatory)][string]$Work,[switch]$VerifyLdac)
$ErrorActionPreference='Stop'
$Work=[IO.Path]::GetFullPath($Work)
$src="$Work\ldac-a2dp-windows"
$rev='b616e01a514af840e99d454051175b4a50518f54'
function Assert-BuildResult {if($LASTEXITCODE){throw "Build step failed: $LASTEXITCODE"}}
if(!(Test-Path "$src\.git")){
    git clone https://github.com/yariktop133/ldac-a2dp-windows.git $src
    Assert-BuildResult
}
New-Item -ItemType Directory -Force "$Work\kits","$Work\engine","$Work\lab-bin"|Out-Null
Copy-Item "$PSScriptRoot\Kits.xml" "$Work\kits\kits.csproj" -Force
dotnet restore "$Work\kits\kits.csproj" --packages "$Work\kits\packages"
Assert-BuildResult
git -C $src archive $rev --format=zip -o "$Work\engine.zip" -- avdtp driver service third_party tools/ldacenc CMakeLists.txt LICENSE NOTICE
Assert-BuildResult
Expand-Archive "$Work\engine.zip" "$Work\engine" -Force
Set-Location "$Work\engine"
foreach($file in 'service/settings.cpp','service/winsvc.cpp','service/svc.h','driver/LdacA2dp/LdacA2dp.inx'){
    $s=Get-Content $file -Raw
    if($file -like '*.inx'){
        $s=$s.Replace('000102b0_PID&0000','0002054c_PID&0df0').Replace('JBL Live 780NC (DeviceID VID 0x02B0 from the SIG namespace, PID 0x0000)','WH-1000XM5 test target').Replace('$ARCH$','amd64').Replace('$KMDFVERSION$','1.31').Replace("DriverVer   =","DriverVer   = 01/01/2026,0.6.0.0").Replace('LDAC A2DP Project','EZ Sound Lab')
        $s=$s -replace '(?m)^; Test machines.*$', '; Modified for EZ Sound Lab. Unsigned, offline validation only.'
        $file="$Work\lab-bin\EzA2dp.inf"
    } else {$s="// Modified for EZ Sound Lab: isolated service and settings paths.`n"+$s}
    $s.Replace('LdacA2dp','EzA2dp').Replace('LdacSvc','EzA2dpSvc')|Set-Content $file -Encoding utf8NoBOM
}
$mf="$Work\open-a2dp"
if(!(Test-Path "$mf\.git")){
    git clone https://github.com/RafiMota/open-a2dp.git $mf
    Assert-BuildResult
}
git -C $mf archive 167ebc0e2c89fec570eec535fefdade72bd9e416 --format=zip -o "$Work\mf.zip" -- core/include codecs/include codecs/src/enc_aac_mf.cpp core/src/media.c core/src/a2dp_codecs.c LICENSE
Assert-BuildResult
Expand-Archive "$Work\mf.zip" mf -Force
Copy-Item "$PSScriptRoot\EzAac.cpp" . -Force
python "$PSScriptRoot\Adapt.py"
Assert-BuildResult
$vs=& "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
$vc=(Get-ChildItem "$vs\VC\Tools\MSVC" -Directory|Sort-Object Name -Descending|Select-Object -First 1).FullName
$ver='10.0.26100.0'
$pk="$Work\kits\packages\microsoft.windows"
$sdk="$pk.sdk.cpp\10.0.26100.6584\c"
$libs="$pk.sdk.cpp.x64\10.0.26100.6584\c"
$wdk="$pk.wdk.x64\10.0.26100.6584\c"
$inc="$sdk\Include\$ver"
$env:PATH="$vc\bin\Hostx64\x64;$sdk\bin\$ver\x64;$env:PATH"
$env:INCLUDE="$vc\include;$inc\ucrt;$inc\shared;$inc\um;$inc\winrt"
$env:LIB="$vc\lib\x64;$libs\ucrt\x64;$libs\um\x64"
if($VerifyLdac){
    # Separate verification tool, never linked or packaged with the service.
    git -C $src archive $rev --format=zip -o "$Work\decoder.zip" -- tools/ldacverify third_party/libldac/inc
    Assert-BuildResult
    Expand-Archive "$Work\decoder.zip" "$Work\decoder" -Force
    python -I "$Work\decoder\tools\ldacverify\build-ldacdec.py"
    Assert-BuildResult
}
cmake -S . -B user -G 'NMake Makefiles' -DCMAKE_BUILD_TYPE=Release
Assert-BuildResult
cmake --build user --clean-first
Assert-BuildResult
ctest --test-dir user --output-on-failure
Assert-BuildResult
Copy-Item user/ldacsvc.exe "$Work\lab-bin\EzA2dpSvc.exe"
$km="$wdk\Include\$ver\km"
$env:INCLUDE="$km;$km\crt;$wdk\Include\wdf\kmdf\1.31;$km\acx\km\1.1;$wdk\Include\$ver\shared;$inc\shared;$inc\um;$vc\include"
$env:LIB="$wdk\Lib\$ver\km\x64;$wdk\Lib\wdf\kmdf\x64\1.31"
$files=(Get-ChildItem driver/LdacA2dp/*.c,avdtp/src/*.c).FullName
cl.exe /nologo /kernel /c /O2 /GS /Zp8 /W4 /utf-8 /Gz /Zl /D_AMD64_ /DAMD64 /D_WIN64 /D_WIN32_WINNT=0x0A00 /DNTDDI_VERSION=0x0A00000C /DKMDF_VERSION_MAJOR=1 /DKMDF_VERSION_MINOR=31 /DACX_VERSION_MAJOR=1 /DACX_VERSION_MINOR=1 /Iavdtp/include $files
Assert-BuildResult
link.exe /nologo /driver /kernel /entry:FxDriverEntry /subsystem:native /nodefaultlib /dynamicbase /nxcompat /integritycheck /out:"$Work\lab-bin\EzA2dp.sys" *.obj ntoskrnl.lib hal.lib wmilib.lib BufferOverflowFastFailK.lib wdfdriverentry.lib wdfldr.lib acx\km\1.1\acxstub.lib ksguid.lib vhfkm.lib
Assert-BuildResult
& "$wdk\bin\$ver\x86\Inf2Cat.exe" "/driver:$Work\lab-bin" /os:10_NI_X64
Assert-BuildResult
