# ThermaVis

Visual layer. Reads ThermaSys state; ThermaSys never references ThermaVis.
Code that uses game types goes in `Game\ThermaVis\`.

`Game\ThermaVis\HeatDetailInjector.cs` adds a plain Î”h energy
readout to functional block details, using the same thermal state and display
data as the HUD. The resource node detail view has no active probe injection; probe research remains documented in the project notes.

The floating `BlockIntegrityScreen` has a `Border` root. Its child is a 3-row,
5-column `Grid`; the block status `StackPanel` contains the integrity
`ProgressBar`. The user confirmed a layered strip works in the bar footprint.
The official HUD visualizer is `Game\ThermaVis\HeatGaugeVisualizer.cs`, with
independent lifecycle injection in `HeatGaugeInjector.cs`. It overlays
the HP bar with a ThermalEnergy-colored fill, profile checkpoint markers, a
current-temperature cue positioned from 0 K to T_l, and an editable thermal
status note. The injection reads the first block pair from the HUD view model
and resolves the same placed-block key used by the thermal watcher. It
refreshes on `BlockIntegrityScreenViewModel.Update`, showing current MJ/K and
profile markers for initialized supported targets. Thermal flag logic is not
implemented yet, so the overlay uses the neutral-state color.

The Control Panel research hook is separate and retains the A and C cards with
their current appearance; B and D were removed. The old HUD probe path was
removed. Verify overlay width, profile markers, note updates, target/tool
changes, and detach cleanup in game with the live state binding.
