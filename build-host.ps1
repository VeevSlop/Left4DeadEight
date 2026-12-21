$ErrorActionPreference='Stop'
Push-Location -LiteralPath $PSScriptRoot
try{
    $compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    $flags=@('/nologo','/codepage:65001','/platform:x64','/optimize+','/warnaserror+','/r:System.Drawing.dll','/r:System.Windows.Forms.dll')
    & $compiler @flags '/target:winexe' '/out:Left 4 Dead Eight.exe' src\Host.cs src\Window.cs src\HomeLan.cs src\LanHost.cs
    if($LASTEXITCODE){throw 'Build failed'}
}finally{Pop-Location}
