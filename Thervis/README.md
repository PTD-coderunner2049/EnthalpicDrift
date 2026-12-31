# Thervis

Visual layer. Reads Thersys state; Thersys never references Thervis.
Code that uses game types goes in `Game\Thervis\`.

`Game\Thervis\ThermalEnergyControlPanelProbe.cs` is a temporary research
prototype. It hooks Avalonia visual attachment/detachment and adds a placeholder
card only to runtime views in the Control Panel's `BlockDetails.Views`
namespace. It does not display thermal values or define final styling. Keep
this probe until the inner detail-view hook and lifecycle are confirmed, then
replace it with a clean reusable UI attachment path.

The intended display locations are the selected block's inner Control Panel
detail view, the welder target UI, and the grinder target UI. Establish a clean
attach/detach path at all three locations before adding shared styling or
binding `ThermalEnergyDisplayData`.
