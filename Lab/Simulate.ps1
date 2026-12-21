param([Parameter(Mandatory)][string]$Work)
$ErrorActionPreference='Stop'
$Work=[IO.Path]::GetFullPath($Work)
$env:ProgramData="$Work\simulated"
New-Item -ItemType Directory -Force "$env:ProgramData\EzA2dp"|Out-Null
Set-Location $env:ProgramData
ffmpeg -loglevel error -y -f lavfi -i "sine=frequency=997:duration=3:sample_rate=48000" -ac 2 -c:a pcm_s16le input.wav
if($LASTEXITCODE){throw "fixture"}
foreach($codec in 'SBC','LDAC','AAC'){
    $settings=@{devices=@{'02:00:00:00:00:01'=@{codec=$codec;rate44=$false;rate48=$true;rate88=$false;rate96=$false;quality='HQ';adaptive=$false}}}
    $settings|ConvertTo-Json -Depth 4|Set-Content EzA2dp/settings.json -Encoding utf8NoBOM
    $log=& "$Work\lab-bin\EzA2dpSvc.exe" --source wav:input.wav --sink null --address 02:00:00:00:00:01 --dump "$codec.bin" --seconds 3
    $log
    if($LASTEXITCODE -or !($log -match "link: .*$codec 48000") -or (Get-Item "$codec.bin").Length -lt 30000){throw "No $codec output"}
}
ffmpeg -loglevel error -xerror -y -f sbc -i SBC.bin decoded.wav
if($LASTEXITCODE){throw "SBC decode"}
$verify=@()
if(Test-Path "$Work\decoder\build\ldacdec_wav.exe"){
    & "$Work\decoder\build\ldacdec_wav.exe" LDAC.bin ldac.wav
    if($LASTEXITCODE){throw "LDAC decode"}
    ffmpeg -loglevel error -xerror -y -i ldac.wav -c:a pcm_s16le decoded-ldac.wav
    if($LASTEXITCODE){throw "LDAC conversion"}
    $verify+= 'decoded-ldac.wav'
}
python "$PSScriptRoot\Verify.py" @verify
if($LASTEXITCODE){throw "AAC or SBC verification"}
Get-Item *.bin,decoded.wav |Select-Object Name,Length
