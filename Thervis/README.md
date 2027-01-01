# Thervis

Visual layer. Reads Thersys state; Thersys never references Thervis.
Code that uses game types goes in `Game\Thervis\`.

`Game\Thervis\ThermalEnergyControlPanelProbe.cs` is a temporary research
prototype. It hooks Avalonia visual attachment/detachment and adds labeled
placeholder cards to Control Panel detail views (A: functional, B: powerable,
C: resource node, D: resource container). The current placement decision is A
for a future heat bar near functional status and C for future wasted-heat
information.

The floating `BlockIntegrityScreen` has a `Border` root. Its child is a 3-row,
5-column `Grid`; the block status `StackPanel` contains the integrity
`ProgressBar`. The user confirmed a layered strip works in the bar footprint.
The official HUD visual is `Game\Thervis\ThermalEnergyHudVisual.cs`, with
independent lifecycle injection in `ThermalEnergyHudInjection.cs`. It overlays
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
