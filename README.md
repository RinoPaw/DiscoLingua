# DiscoLingua

A runtime bilingual learning mod for Disco Elysium: The Final Cut (Windows x64, Unity IL2CPP).

Features: bilingual dialogue and descriptive UI, offline English-to-Chinese dictionary with lemma lookup, original voice replay, and native font handling.

The dictionary tooltip includes a hollow copy icon. Click it to copy only the selected original word, without definitions or phonetics.

## Install

1. Install the game and Python 3.12 or newer. Close the game.
2. Download and extract DiscoLingua-win-x64.zip from Releases.
3. Open PowerShell in the extracted directory and run:

    powershell -ExecutionPolicy Bypass -File .\install.ps1 -GamePath "C:\Path\To\DiscoElysium"

The installer creates local language files from the installed game, obtains the pinned BepInEx 6 IL2CPP build and ECDICT Ultimate SQLite database, compacts the dictionary and copies the plugin. It creates a private Python environment if UnityPy 1.25.2 is not available. No .NET SDK is needed to install a release.

To reuse downloaded dependencies, pass -BepInExZip and -DictionaryDb (or -DictionaryZip). Close the game before upgrading. Existing DiscoLingua files are moved into a backup under .install-cache. The cache contains game-derived data and downloads; it is not part of the release and must not be redistributed.

Launch the game. The first BepInEx launch generates interop assemblies and downloads matching Unity base libraries. Select two different languages in the game settings.

## Additional downloads

Install [64-bit Python 3.12+](https://www.python.org/downloads/windows/) yourself and ensure python works in the terminal. The game, Windows PowerShell and curl.exe must be available.

| Automatically downloaded dependency | Size |
| --- | ---: |
| [BepInEx IL2CPP x64 build 793](https://builds.bepinex.dev/projects/bepinex_be/793/BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.793%2Bdbc82f0.zip) | 34.3 MB |
| [ECDICT Ultimate SQLite 1.0.0](https://github.com/skywind3000/ECDICT-ultimate/releases/download/1.0.0/ecdict-ultimate-sqlite.zip) | 297.2 MB |
| [UnityPy 1.25.2](https://pypi.org/project/UnityPy/1.25.2/) and dependencies | Varies |
| [Unity base libraries](https://unity.bepinex.dev/libraries/2020.3.12.zip), first game launch | 1.45 MB (tested version) |

Fixed-size downloads total approximately 333 MB, excluding Python and its packages. Allow at least 3 GB of additional free disk space for extraction, generated files and cache, more when upgrading with backups. The tested installed BepInEx, bundled runtime and plugin data occupy approximately 551 MB, including 243 MB of compact dictionary and 143 MB of locally generated language files.

Existing dependencies can be reused. If downloads fail, obtain the linked archives and pass -BepInExZip and -DictionaryZip (or -DictionaryDb for the extracted SQLite file). Python packages and Unity base libraries may still require internet access. No separate .NET SDK or runtime is required.

## Compatibility

Tested with the Windows Epic Games edition, BepInEx 6.0.0-be.793+dbc82f0 and 13 official language files. Other game builds and stores require separate validation.

## Uninstall

Close the game and remove DiscoLingua.dll, DiscoLingua.languages and DiscoLingua.dictionary from BepInEx/plugins. Leave BepInEx in place if other plugins use it.

## Development

See DEVELOPMENT.md. Original game assets, translation tables, fonts, audio, dictionary data and third-party binaries are not included. ECDICT Ultimate is MIT-licensed by its upstream authors; its notice is retained. No project-wide license has been selected.

Version 0.4.36 retains the on-demand dictionary glyph fallback introduced in v0.4.35. Check-result replay and the revised skill-label policy still need targeted in-game regression testing.
