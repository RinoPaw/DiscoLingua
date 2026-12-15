param(
    [Parameter(Mandatory=$true)][string]$GamePath,
    [string]$Python='python',
    [string]$BepInExZip,
    [string]$DictionaryDb,
    [string]$DictionaryZip
)
$ErrorActionPreference='Stop'
$root=$PSScriptRoot
$game=(Resolve-Path -LiteralPath $GamePath).Path
if(!(Test-Path "$game\Disco Elysium.exe") -or !(Test-Path "$game\GameAssembly.dll")){throw 'Invalid Disco Elysium installation'}
if(Get-Process 'Disco Elysium' -ErrorAction SilentlyContinue){throw 'Close the game before installation'}
$dll=Join-Path $root 'DiscoLingua.dll'
if(!(Test-Path $dll)){$dll=Join-Path $root 'DiscoLingua\DiscoLingua.dll'}
if(!(Test-Path $dll)){throw 'Use the release ZIP, or build the plugin first'}
$cache=Join-Path $root '.install-cache'
New-Item -ItemType Directory -Force $cache | Out-Null
function Download($url,$dest){
    if(!(Test-Path $dest)){
        & curl.exe --fail --location --retry 2 --output "$dest.part" $url
        if($LASTEXITCODE -ne 0){throw "Download failed: $url"}
        Move-Item "$dest.part" $dest
    }
}
function RunPython([string[]]$arguments){
    & $script:pythonExe @arguments
    if($LASTEXITCODE -ne 0){throw "Python step failed: $($arguments[0])"}
}
$script:pythonExe=$Python
& $script:pythonExe -c "import UnityPy; assert UnityPy.__version__ == '1.25.2'" 2>$null
if($LASTEXITCODE -ne 0){
    $venv=Join-Path $cache 'venv'
    RunPython @('-m','venv',$venv)
    $script:pythonExe=Join-Path $venv 'Scripts\python.exe'
    RunPython @('-m','pip','install','UnityPy==1.25.2')
}
$env:DISCOLINGUA_GAME=$game
$stage=Join-Path $cache 'stage'
$language=Join-Path $stage 'DiscoLingua.languages'
$dict=Join-Path $stage 'DiscoLingua.dictionary'
New-Item -ItemType Directory -Force $language,$dict | Out-Null
RunPython @("$root\build_runtime_languages.py",'--output',$language)
if(!(Test-Path "$language\English.bin") -or !(Test-Path "$language\Chinese.bin")){throw 'Missing language output'}
if(!$DictionaryDb){
    if(!$DictionaryZip){
        $DictionaryZip=Join-Path $cache 'ecdict-ultimate-sqlite.zip'
        Download 'https://github.com/skywind3000/ECDICT-ultimate/releases/download/1.0.0/ecdict-ultimate-sqlite.zip' $DictionaryZip
        if((Get-Item $DictionaryZip).Length -ne 297225412){throw 'Unexpected dictionary download size'}
    }
    $unpack=Join-Path $cache 'ecdict-source'
    Expand-Archive -LiteralPath $DictionaryZip -DestinationPath $unpack -Force
    $dbs=@(Get-ChildItem $unpack -Recurse -File -Filter '*.db')
    if($dbs.Count -ne 1){throw 'Expected one SQLite database in the archive'}
    $DictionaryDb=$dbs[0].FullName
}
RunPython @("$root\DiscoLingua\dictionary\build_lookup.py",'--source',$DictionaryDb,'--output',"$dict\ecdict.db")
RunPython @("$root\DiscoLingua\build_ipa_charset.py",'--source',"$dict\ecdict.db",'--output',"$dict\ipa-characters.txt")
Copy-Item "$root\DiscoLingua\dictionary\LICENSE" $dict -Force
if(!(Test-Path "$game\BepInEx\core\BepInEx.Unity.IL2CPP.dll")){
    if(!$BepInExZip){
        $BepInExZip=Join-Path $cache 'bepinex-793.zip'
        Download 'https://builds.bepinex.dev/projects/bepinex_be/793/BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.793%2Bdbc82f0.zip' $BepInExZip
    }
    $expected='5B63D7D0E92A2448CCD13B738FF95FF1CC1026C6D718555D4DF8E6C824953AC4'
    if((Get-FileHash -LiteralPath $BepInExZip).Hash -ne $expected){throw 'Unexpected BepInEx archive hash'}
    $loader=Join-Path $cache 'bepinex'
    Expand-Archive -LiteralPath $BepInExZip -DestinationPath $loader -Force
    if(!(Test-Path "$loader\BepInEx\core\BepInEx.Unity.IL2CPP.dll")){throw 'Invalid BepInEx archive'}
    $entries=@(Get-ChildItem $loader -Force | Where-Object {$_.Name -ne 'changelog.txt'})
    foreach($entry in $entries){if(Test-Path (Join-Path $game $entry.Name)){throw "Existing loader file or directory: $($entry.Name). Resolve the conflict before installation."}}
    foreach($entry in $entries){Copy-Item -LiteralPath $entry.FullName -Destination $game -Recurse -Force}
}
if(!(Test-Path "$game\winhttp.dll") -or !(Test-Path "$game\doorstop_config.ini")){throw 'BepInEx bootstrap files missing'}
if(Get-Process 'Disco Elysium' -ErrorAction SilentlyContinue){throw 'Close the game before installing the plugin'}
$plugins=Join-Path $game 'BepInEx\plugins'
New-Item -ItemType Directory -Force $plugins | Out-Null
$backup=Join-Path $cache ('backup-'+[guid]::NewGuid().ToString('N'))
foreach($name in 'DiscoLingua.dll','DiscoLingua.languages','DiscoLingua.dictionary'){
    $old=Join-Path $plugins $name
    if(Test-Path $old){New-Item -ItemType Directory -Force $backup | Out-Null;Move-Item -LiteralPath $old -Destination $backup}
}
Copy-Item -LiteralPath $dll -Destination $plugins
New-Item -ItemType Directory -Force "$plugins\DiscoLingua.languages" | Out-Null
Copy-Item "$language\*.bin" "$plugins\DiscoLingua.languages"
Copy-Item -LiteralPath $dict -Destination $plugins -Recurse
Write-Host 'Installation complete. Launch Disco Elysium; the first BepInEx launch generates interop.'
Write-Host "Existing plugin backup (if any): $backup"
