# Delta Enthalpy

A Space Engineers 2 prototype plugin following Keen Software House's PrototypeEngineers project layout. The design (Module 1: ThermaSys, a heat system) is in `docs\`. The project currently contains the plugin scaffold; gameplay features have not yet been added.

## Build and run

- Open `DeltaEnthalpy.slnx` or `DeltaEnthalpy.csproj` in Visual Studio, or run `dotnet build .\DeltaEnthalpy.csproj` from this folder.
- The game runs on .NET 9; the project targets `net9.0`. Use .NET SDK 9 or newer.
- `Game2Dir.local.props` stores this machine's game path and is ignored by source control. `tools\find-game.ps1` can discover the retail Steam install if needed.
- Close any running game before deployment. Run `run-game.ps1 -NoLaunch` to build and deploy only, or `run-game.ps1` to build, deploy, and launch through Steam.
- The deployed DLL and Harmony dependency go under `bin\Deploy`. Steam Launch Options can use `-plugins:"C:\full\path\to\DeltaEnthalpy.dll"` with the deployed DLL path.
- Plugin logs are under `%APPDATA%\SpaceEngineers2\DeltaEnthalpy\`. To confirm it is active, open the newest log for the game process and find `PROTOTYPE ACTIVE: game-thread tick is running.`; `Plugin loaded; waiting for the game engine.` alone does not confirm the game tick started.

Back up worlds before testing new behavior. To disable the plugin, start the game without its `-plugins:` argument.

## Project layout

```
DeltaEnthalpyPlugin.cs   entry point
Game/                     the only place that reads or writes SE2 (hooks, adapters)
DeltaECore/ThermaSys/      logic: heat calculation
  Shared/                 block state, thresholds, flags, material tables
  Enthalpy/               recipe -> thresholds C_z, C_f, C_s, C_m, C_l
  Baker/                  block recipe -> ore masses, CSV export
  Temperature/            stored energy -> temperature
  Radiance/               heat lost to surroundings (WIP in the design doc)
  Conduction/             heat between neighbours (WIP in the design doc)
  HeatSimulation.cs       runs one step and combines the aspects
DeltaECore/ThermaVis/      visuals (backlog)
DeltaECore/ThermaEve/      events (backlog)
tests/ThermaSys.Tests/      checks ThermaSys without the game
SE2Core/                  shared core from Keen's skill, do not edit
docs/                     design notes
tools/                    game finder, launcher, Harmony licence
```

It builds as one plugin DLL. `DeltaECore/ThermaSys/`, `DeltaECore/ThermaVis/` and `DeltaECore/ThermaEve/` are parts of the same mod.

**Settings** live next to the deployed DLL (`bin\Deploy`): `config.jsonc` (toggles, modifiers, ore names; created on first run, reloaded on save). The file is shared by every world using this deployed plugin. Set `Toggles.SimBreaker` to `true` to stop the mod, or `false` to resume it. If the file is malformed or contains unknown keys, it is rebuilt with defaults. Set `Toggles.ResetParameter` to `true` and save to reset all settings once; the toggle clears itself. Comments and trailing commas are supported.

**Shared data** for other features is in `DeltaECore/ThermaSys/Shared/`: `ThermaSysThermalTable` (c(T), E(T)), `RawBakerStore` (block to kg per material) and `SharedConfig`.

**Status:** on world load every block's ore bill is baked and written to `%APPDATA%\SpaceEngineers2\DeltaEnthalpy_SimulationLog\Bakers\RawBaker\` (see `docs\BlockCompositionBake_TechnicalSolution.txt`). The raw bake cache is stored under `%APPDATA%\SpaceEngineers2\DeltaEnthalpy_SimulationLog\Caches\RawBaker\`. Thresholds are then baked into block thermal profiles (`DeltaECore/ThermaSys/Shared/BlockThermalProfileStore`, exported as `BlockThermalProfiles.csv`). Flags, radiance and conduction are not written yet.

## Code rules

- Code that uses `Keen.*` game types goes in `Game/` (for example `Game/ThermaSys/`). The build enforces this. Exceptions: `SE2Core/`, `PluginKeys.cs` and the plugin file. The `Keen.VRage.Library.Mathematics` namespace is allowed anywhere.
- Aspects use `Shared/`, not each other. `HeatSimulation` combines them.
- `DeltaECore/ThermaSys/` never references `DeltaECore/ThermaVis/` or `DeltaECore/ThermaEve/`; they read from it.
- The last two rules are conventions. The compiler does not check them.
- `PluginKeys.cs` is the skill's key helper and stays at the root.
- `SE2Core/` is refreshed only with the skill's `update-core.ps1`.

## Tests

Run `dotnet run --project tests\ThermaSys.Tests`. It needs no game install. Add a line to `tests\ThermaSys.Tests\Program.cs` for each new test.

## .NET and build

The project targets the game's .NET 9 runtime and references installed game assemblies without copying them. `run-game.ps1` builds, deploys a separate copy, and optionally launches; `package.ps1` creates a distributable zip in `dist\`.
