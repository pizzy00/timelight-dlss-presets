# TimeLight DLSS Presets [MeitouClient Only]

Requires official stable MeitouClient (`>=0.29.0 <0.44.0`, verified against `0.29.0`, `0.32.0`, `0.33.0`, and `0.43.3`). See [README.txt](README.txt) for installation, settings, benchmark scope and rollback. This is an active beta / work in progress. Bugs are possible. Built with AI-assisted coding and tooling under GPL-3.0-or-later. Report bugs on the [MeitouClient Modding Discord](https://discord.gg/uz6HxCxSWx).

## Build and check

Use Python 3.10+, a .NET SDK supporting net9.0 and the .NET 11 runtime used by the stable game. Point GAME_DIR to the extracted official stable client folder containing MeitouClient.dll, 0Harmony.dll and System.Private.CoreLib.dll. Keep the original distribution together. No game files belong in the ZIP.

    python pack.py GAME_DIR

This builds the mod and offline checks, tests the extracted ZIP in a temporary directory with and without the environment override and writes the install ZIP, source ZIP and SHA256SUMS under dist/. To run the checks directly after a build, use the following command from this folder.

    dotnet run --project tests/Checks.csproj -c Release -- GAME_DIR out/TimeLightDlssPresets

The harness loads the client as a managed library, parses the manifest, initializes the mod and installs the real Harmony hook. It exercises the setting and command paths and calls the postfix with synthetic NGX, Streamline and FSR inputs. It never starts the game or renders frames. The optional third argument selects another stable client DLL for API checks.

## Design

The game passes a new UpscaleInputs record to the chosen external upscaler. The Harmony postfix replaces just Preset on a copy for NGX and Streamline requests. The manifest marks timelight-vr-perf as incompatible because both mods own this input. The default Game mode also preserves any value from the game menu. The ordinary MeitouClient mod settings store handles persistence.

Before publishing, test the standalone mod in game. Check Game, E and F at fixed render scale, reopen after a settings save, inspect a pan and a camera cut, switch to SMAA and FSR, and verify a clean game log. Record a separate usage clip. The supplied comparison measures the original VR-Perf implementation.
