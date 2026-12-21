param([switch]$Network)
$ErrorActionPreference='Stop'
Push-Location -LiteralPath (Split-Path -Parent $PSScriptRoot)
try{
    [void][IO.Directory]::CreateDirectory((Join-Path $PWD 'build'))
    $csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    & $csc /nologo /platform:x64 /codepage:65001 /warnaserror+ /target:exe /out:build\LanTests.exe tests\LanTests.cs src\HomeLan.cs src\LanHost.cs guest\Finder.cs guest\Invite.cs
    if($LASTEXITCODE){throw 'Compile failed'}
    if($Network){& .\build\LanTests.exe --network}else{& .\build\LanTests.exe}
    if($LASTEXITCODE){throw 'LAN tests failed'}
}finally{Pop-Location}
