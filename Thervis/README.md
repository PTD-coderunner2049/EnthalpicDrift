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
5-column `Grid`; the block status `StackPanel` inside it contains the integrity
`ProgressBar`. The probe inserts its uniquely labeled HUD test card immediately
after that bar. The user saw the same screen ID in both welder and grinder
views, indicating a shared screen instance. Verify below-bar placement, target
changes, tool switches, and detach cleanup in game before adding styling or
binding `ThermalEnergyDisplayData`.
