# DiscoLingua

A runtime bilingual learning mod for Disco Elysium: The Final Cut (Windows x64, Unity IL2CPP).

Features: bilingual dialogue and descriptive UI, offline English-to-Chinese dictionary with lemma lookup, original voice replay, and native font handling.

## Install

1. Install the game and Python 3.12 or newer. Close the game.
2. Download and extract DiscoLingua-win-x64.zip from Releases.
3. Open PowerShell in the extracted directory and run:

    powershell -ExecutionPolicy Bypass -File .\install.ps1 -GamePath "C:\Path\To\DiscoElysium"

The installer creates local language files from the installed game, obtains the pinned BepInEx 6 IL2CPP build and ECDICT Ultimate SQLite database, compacts the dictionary and copies the plugin. It creates a private Python environment if UnityPy 1.25.2 is not available. No .NET SDK is needed to install a release.

To reuse downloaded dependencies, pass -BepInExZip and -DictionaryDb (or -DictionaryZip). Close the game before upgrading. Existing DiscoLingua files are moved into a backup under .install-cache. The cache contains game-derived data and downloads; it is not part of the release and must not be redistributed.

Launch the game. The first BepInEx launch generates interop assemblies and downloads matching Unity base libraries. Select two different languages in the game settings.

## Compatibility

Tested with the Windows Epic Games edition, BepInEx 6.0.0-be.793+dbc82f0 and 13 official language files. Other game builds and stores require separate validation.

## Uninstall

Close the game and remove DiscoLingua.dll, DiscoLingua.languages and DiscoLingua.dictionary from BepInEx/plugins. Leave BepInEx in place if other plugins use it.

## Development

See DEVELOPMENT.md. Original game assets, translation tables, fonts, audio, dictionary data and third-party binaries are not included. ECDICT Ultimate is MIT-licensed by its upstream authors; its notice is retained. No project-wide license has been selected.

Version 0.4.34 is the first release candidate. Check-result replay and the revised skill-label policy still need targeted in-game regression testing.
