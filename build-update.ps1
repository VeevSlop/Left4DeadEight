param([switch]$Test)
$ErrorActionPreference='Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    $compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    $build=Join-Path $PSScriptRoot 'build'
    [void][IO.Directory]::CreateDirectory($build)
    $hostApp=Get-Item -LiteralPath '.\Left 4 Dead Eight.exe'
    $guestApp=Get-Item -LiteralPath '.\guest\Join Eight.exe'
    foreach($app in @($hostApp,$guestApp)) {
        if(($app.Attributes -band [IO.FileAttributes]::ReparsePoint) -or
           $app.VersionInfo.FileVersion -ne '1.3.0.0' -or
           $app.VersionInfo.ProductName -ne 'Left 4 Dead Eight' -or
           $app.VersionInfo.OriginalFilename -ne $app.Name) {
            throw "Build the 1.3 host and guest launchers before packaging the update. Check $($app.Name)."
        }
    }
    $flags=@('/nologo','/codepage:65001','/platform:x64','/optimize+','/warnaserror+',
        '/r:System.Windows.Forms.dll','/r:System.Drawing.dll',
        "/resource:$($hostApp.FullName),host.exe","/resource:$($guestApp.FullName),guest.exe")
    if($Test) {
        & $compiler @flags /target:exe /main:EightUpdate.UpdateTests "/out:$build\UpdateTests.exe" setup\Update.cs tests\UpdateTests.cs
        if($LASTEXITCODE){throw 'Updater test build failed.'}
        & "$build\UpdateTests.exe"
        if($LASTEXITCODE){throw 'Updater fixture checks failed.'}
    }
    & $compiler @flags /target:winexe "/out:$build\Update Left 4 Dead Eight.exe" setup\Update.cs
    if($LASTEXITCODE){throw 'Host update build failed.'}
    Get-FileHash -LiteralPath "$build\Update Left 4 Dead Eight.exe" | Format-List
} finally { Pop-Location }
