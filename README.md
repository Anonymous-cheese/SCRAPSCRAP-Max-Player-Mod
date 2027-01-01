# SCRAPSCRAP Max Player Mod

A Windows x64 installer for ScrapMore 0.2.0. The host picks the total number of players, including themselves. The default is **8**, and the mod accepts **2–127**. Actual multiplayer capacity depends on the game.

**[Download SCRAPSCRAP-Max-Player-Mod.exe](https://github.com/Anonymous-cheese/SCRAPSCRAP-Max-Player-Mod/releases/latest/download/SCRAPSCRAP-Max-Player-Mod.exe)** · [Release notes](https://github.com/Anonymous-cheese/SCRAPSCRAP-Max-Player-Mod/releases/latest) · [Report a bug](https://github.com/Anonymous-cheese/SCRAPSCRAP-Max-Player-Mod/issues/new?template=bug_report.yml)

![SCRAPSCRAP Max Player Mod with the eight-player preset selected](docs/installer.png)

## Install

1. Close SCRAPSCRAP and run **SCRAPSCRAP-Max-Player-Mod.exe**. The single executable includes the mod and its BepInEx loader.
2. Check the detected Steam game folder. Select a player-count tile or choose **Custom** to enter 2–127, then click **Install mod**. If the folder is missing, click **Browse** and select **scrapscrap.exe**. Steam opens the folder from **Manage → Browse local files**.
3. On a fresh installation, setup installs BepInEx and saves your player count. Click **Open game in Steam**, wait for the title screen, then exit the game. This first launch can take several minutes and BepInEx may download Unity libraries. Setup finishes automatically if you leave it open. If you closed it, reopen it and click **Install mod** to finish with your saved count.
4. When setup confirms the files and player count, launch SCRAPSCRAP and host a new lobby. The mod's guide says guests can join the host with an unmodified game. After hosting, look for **4/4 cap checks patched** in the current **BepInEx/LogOutput.log**.

## Change or remove

Close the game and reopen the installer. **Apply settings** changes the player count for the next launch. **Remove mod** removes the bundled version of ScrapMore.dll and preserves the loader, configuration and other plugins. If setup finds a conflicting or older player-limit plugin, it shows the path so you can move it outside **BepInEx/plugins**.

## Build on Windows

The repository includes both build inputs. From a PowerShell prompt at the repository root, run

~~~powershell
.\Build.ps1 -Test
~~~

The build uses the 64-bit .NET Framework compiler and produces **bin/SCRAPSCRAP-Max-Player-Mod.exe**. The checks use temporary game folders under **bin**. They cover fresh loader setup, first-launch detection, plugin installation, configuration, conflict handling, rollback and removal.

| Build input | SHA-256 |
| --- | --- |
| payload/ScrapMore.dll | ba6330acd7187c8dc7eb9d0dbaba307d259bf83c06de0528b11d06c91ca748eb |
| payload/BepInEx-793-win-x64.zip | 5b63d7d0e92a2448ccd13b738ff95ff1cc1026c6d718555d4df8e6c824953ac4 |

The loader is the unmodified Windows x64 IL2CPP distribution of BepInEx 6.0.0-be.793. The installer includes the BepInEx license and installs a copy with the loader. [Official build](https://builds.bepinex.dev/projects/bepinex_be/793/BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.793%2Bdbc82f0.zip) · [Matching BepInEx source](https://github.com/BepInEx/BepInEx/tree/dbc82f05b8ea34833de5b6a723eb60dd8398e0b1) · [License](notices/BepInEx-LICENSE.txt)
