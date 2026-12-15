param([string]$GamePath=$env:DISCOLINGUA_GAME)
$ErrorActionPreference='Stop'
$w=$PSScriptRoot
$p=$GamePath
if(!$p -or !(Test-Path -LiteralPath $p)){throw 'Set DISCOLINGUA_GAME or pass -GamePath to an installed game.'}
$p=(Resolve-Path -LiteralPath $p).Path
$sdkLine=dotnet --list-sdks | Select-Object -Last 1
if($sdkLine -notmatch '^(\S+) \[(.+)\]$'){throw 'No .NET SDK found.'}
$csc=Join-Path (Join-Path $Matches[2] $Matches[1]) 'Roslyn/bincore/csc.dll'
$runtime=Get-ChildItem "$p\dotnet" -Filter '*.dll' | Where-Object {$_.Name -like 'System.*' -or $_.Name -in 'mscorlib.dll','netstandard.dll'} | Where-Object {try{[void][Reflection.AssemblyName]::GetAssemblyName($_.FullName);$true}catch{$false}}
$interop=@('Il2Cppmscorlib.dll','UnityEngine.CoreModule.dll','UnityEngine.AssetBundleModule.dll','UnityEngine.TextCoreModule.dll','UnityEngine.InputLegacyModule.dll','UnityEngine.UI.dll','UnityEngine.UIModule.dll','UnityEngine.IMGUIModule.dll','UnityEngine.TextRenderingModule.dll','Unity.TextMeshPro.dll','DialogueSystem.dll','l2Localization.dll','InControl.dll','Assembly-CSharp.dll','PageSystem.dll')
$core=@('0Harmony.dll','BepInEx.Core.dll','BepInEx.Unity.IL2CPP.dll','BepInEx.Unity.Common.dll','Il2CppInterop.Runtime.dll','Il2CppInterop.Common.dll')
$refs=@($runtime | ForEach-Object {'-r:'+$_.FullName})+@($interop | ForEach-Object {'-r:'+"$p\BepInEx\interop\$_"})+@($core | ForEach-Object {'-r:'+"$p\BepInEx\core\$_"})
& dotnet $csc -nologo -nostdlib+ -target:library -optimize+ -langversion:latest "-out:$w\DiscoLingua.dll" @refs "$w\DiscoLingua.cs" "$w\EnglishDictionary.cs" "$w\Bilingual.cs" "$w\BilingualFonts.cs" "$w\FontResidency.cs" "$w\UnderlineSnap.cs" "$w\SheetTextPolicy.cs" "$w\OrbHoverHold.cs" "$w\DialogueReplay.cs" "$w\DialogueRoots.cs" "$w\LanguageFonts.cs" "$w\InventoryTextPolicy.cs"
if($LASTEXITCODE -ne 0){exit $LASTEXITCODE}
Get-Item "$w\DiscoLingua.dll" | Select Name,Length
