# Build the two Windows release archives. Only the files below enter the packages.
$ErrorActionPreference='Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    Add-Type -AssemblyName System.IO.Compression,System.IO.Compression.FileSystem
    $output=Join-Path $PSScriptRoot 'dist'
    $build=Join-Path $PSScriptRoot 'build'
    [void][IO.Directory]::CreateDirectory($output)
    [void][IO.Directory]::CreateDirectory($build)
    function Write-EightArchive([string]$Path,[hashtable]$Entries){
        $file=[IO.File]::Open($Path,[IO.FileMode]::Create,[IO.FileAccess]::Write,[IO.FileShare]::None)
        try {
            $zip=[IO.Compression.ZipArchive]::new($file,[IO.Compression.ZipArchiveMode]::Create)
            try {
                foreach($entry in @($Entries.Keys | Sort-Object)){
                    $item=Get-Item -LiteralPath (Join-Path $PSScriptRoot $Entries[$entry])
                    if($item.Attributes -band [IO.FileAttributes]::ReparsePoint){throw "Unexpected link at $entry"}
                    [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,$item.FullName,$entry.Replace('\','/'),[IO.Compression.CompressionLevel]::Optimal)
                }
            } finally { $zip.Dispose() }
        } finally { $file.Dispose() }
    }
    & .\build-host.ps1
    & .\guest\build.ps1 -Test
    & .\tests\test-lan.ps1
    & .\build-update.ps1 -Test
    $guest=@{'Join Eight.exe'='guest\Join Eight.exe';'Join Eight.txt'='guest\Join Eight.txt'}
    $files=@{'Left 4 Dead Eight.exe'='Left 4 Dead Eight.exe';'Start here.md'='docs\PLAYING.md'
        'Licenses/COPYING.txt'='plugins\COPYING.txt';'Licenses/SourceMod-LICENSE.txt'='plugins\SourceMod-LICENSE.txt'}
    foreach($name in $guest.Keys){$files["For players/$name"]=$guest[$name]}
    $game='server/left4dead2'
    $sm="$game/addons/sourcemod"
    $files["$game/cfg/server.cfg"]='src\server.cfg'
    $files["$game/cfg/eight_settings.cfg"]='src\eight_settings.cfg'
    $files["$game/cfg/sourcemod/l4dmultislots.cfg"]='src\l4dmultislots.cfg'
    foreach($name in @('eight_cast.sp','eight_session.sp','eight_director.sp','eight_pairs.sp','eight_strength.inc')){
        $files["$sm/scripting/$name"]="src\$name"
    }
    foreach($name in @(
        'left4dhooks.sp','l4d_CreateSurvivorBot.sp','l4dmultislots.sp',
        'include/l4d_CreateSurvivorBot.inc','include/left4dhooks_anim.inc','include/left4dhooks_lux_library.inc',
        'include/left4dhooks_silver.inc','include/left4dhooks_stocks.inc','include/left4dhooks.inc',
        'include/multicolors.inc','include/multicolors/colors.inc','include/multicolors/morecolors.inc',
        'l4dd/l4dd_forwards.sp','l4dd/l4dd_gamedata.sp','l4dd/l4dd_natives.sp','l4dd/l4dd_setup.sp',
        'l4dd/l4dd_targetfilters.sp','l4dd/left4dhooks_changelog.txt'
    )){$files["$sm/scripting/$name"]="plugins/$name"}
    foreach($name in @('data/left4dhooks.l4d2.cfg','gamedata/l4d_CreateSurvivorBot.txt','gamedata/left4dhooks.l4d2.txt',
        'gamedata/lux_library.txt','translations/l4dmultislots.phrases.txt')){
        $files["$sm/$name"]="plugins/$name"
    }
    Write-EightArchive "$build\host.zip" $files
    $compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    & $compiler /nologo /codepage:65001 /platform:x64 /target:winexe /optimize+ /warnaserror+ /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:Microsoft.CSharp.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll "/resource:$build\host.zip,host.zip" "/out:$build\Install Left 4 Dead Eight.exe" setup\Setup.cs setup\Online.cs
    if($LASTEXITCODE){throw 'Host setup build failed.'}
    $setup=@{'Install Left 4 Dead Eight.exe'='build\Install Left 4 Dead Eight.exe';'Start here.md'='docs\PLAYING.md'}
    Write-EightArchive "$output\Left4DeadEight-Host.zip" $setup
    Write-EightArchive "$output\Left4DeadEight-Guest.zip" $guest
    Copy-Item -LiteralPath '.\guest\Join Eight.exe' -Destination "$output\Join-Eight.exe" -Force
    Copy-Item -LiteralPath "$build\Update Left 4 Dead Eight.exe" -Destination "$output\Update-Left-4-Dead-Eight.exe" -Force
    @('Left4DeadEight-Host.zip','Left4DeadEight-Guest.zip','Join-Eight.exe','Update-Left-4-Dead-Eight.exe') | ForEach-Object {
        (Get-FileHash -LiteralPath "$output\$_" -Algorithm SHA256).Hash.ToLowerInvariant()+'  '+$_
    } | Set-Content -LiteralPath "$output\SHA256SUMS.txt" -Encoding ASCII
    Get-Content -LiteralPath "$output\SHA256SUMS.txt"
} finally {Pop-Location}
