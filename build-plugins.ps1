param([string]$InstallDir=$PSScriptRoot,[switch]$Dependencies,[switch]$TestPlugins)
$ErrorActionPreference='Stop'
$sm=Join-Path $InstallDir 'server\left4dead2\addons\sourcemod'
$sp=Join-Path $sm 'scripting'
function Build-EightPlugin([string]$Path,[string]$Out,[switch]$Strict) {
    $options=@("-i$sp\include","-o$sm\plugins\$Out.smx")
    if($Strict){$options+='-E'}
    & "$sp\spcomp64.exe" @options $Path
    if($LASTEXITCODE -ne 0){throw "Failed to compile $Path"}
}
if($Dependencies) {
    foreach($item in @('left4dhooks','l4d_CreateSurvivorBot','l4dmultislots')) {
        Build-EightPlugin "$PSScriptRoot\plugins\$item.sp" $item
    }
}
Get-ChildItem -LiteralPath "$PSScriptRoot\src" -Filter '*.sp' -File | ForEach-Object {
    Build-EightPlugin $_.FullName $_.BaseName -Strict
}
if($TestPlugins) {
    Get-ChildItem -LiteralPath "$PSScriptRoot\tests" -Filter '*.sp' -File | ForEach-Object {
        Build-EightPlugin $_.FullName ('disabled\'+$_.BaseName) -Strict
    }
}
