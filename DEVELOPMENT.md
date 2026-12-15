# Development

Generated data and local diagnostics are excluded from Git. Set the game path in PowerShell before building:

    $env:DISCOLINGUA_GAME = 'C:\Path\To\DiscoElysium'
    python -m pip install UnityPy==1.25.2
    python build_runtime_languages.py
    .\DiscoLingua\build.ps1

The game's BepInEx IL2CPP runtime and generated interop references must already exist. Use pristine game localization assets. For dictionary phonetic character coverage, run python DiscoLingua/build_ipa_charset.py after installing the dictionary.
