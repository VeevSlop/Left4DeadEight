param([switch]$Test)
$ErrorActionPreference='Stop'
Push-Location -LiteralPath $PSScriptRoot
$priorTemp=$env:TEMP
$priorTmp=$env:TMP
try {
    $folder=Join-Path $PSScriptRoot 'work'
    [IO.Directory]::CreateDirectory($folder) | Out-Null
    $env:TEMP=$env:TMP=$folder
    $compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    & $compiler /nologo /codepage:65001 /noconfig /target:winexe /optimize+ /platform:x64 /warnaserror+ /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll '/out:Join Eight.exe' Invite.cs Join.cs Finder.cs ..\src\HomeLan.cs
    if($LASTEXITCODE) { throw 'Join Eight did not compile.' }
    if ($Test) {
        & $compiler /nologo /codepage:65001 /noconfig /target:exe /optimize+ /platform:x64 /warnaserror+ /r:System.dll /r:System.Core.dll /out:work\Fixture.exe Invite.cs Fixture.cs
        if($LASTEXITCODE) { throw 'Test build failed.' }
        & .\work\Fixture.exe
        if($LASTEXITCODE) { throw 'Guest tests failed.' }
    }
    Get-FileHash -LiteralPath '.\Join Eight.exe' | Format-List
} finally {
    $env:TEMP=$priorTemp
    $env:TMP=$priorTmp
    Pop-Location
}
