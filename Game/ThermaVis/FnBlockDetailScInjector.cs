using DeltaEnthalpy.ThermaVis;
using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace DeltaEnthalpy.Game.ThermaVis;

/// <summary>Adds the selected block's thermal energy to its Control Panel details.</summary>
internal static class FnBlockDetailScInjector
{
    // Presentation hook for the Control Panel. The text readout keeps its legacy
    // root-level insertion point; the independent gauge is appended beneath it.
    private const string DetailViewNamespace = "Keen.Game2.Client.UI.TerminalScreen.ControlPanel.BlockDetails.Views.";

    public static void AttachedPostfix(Visual __instance)
    {
        try
        {
            if (__instance is not Control screen || screen.GetType().FullName is not { } typeName
                || !typeName.StartsWith(DetailViewNamespace, StringComparison.Ordinal)
                || !TryGetRoot(screen, out var root))
                return;

            string shortName = typeName[(typeName.LastIndexOf('.') + 1)..];
            if (string.Equals(shortName, "FunctionalBlockDetailScreen", StringComparison.Ordinal))
            {
                HeatDetailVisualizer.Attach(screen, root);
                if (!HeatGaugeDetailVisualizer.TryGet(screen, out _))
                    HeatGaugeDetailVisualizer.Attach(screen, CreateGaugeBar(root), null);
                HeatDetailDataBinder.Refresh(screen);
            }
        }
        catch (Exception ex)
        {
            ThermalAviatorLog.Write($"Thermal Control Panel attach failed: {ex}");
        }
    }

    private static Border CreateGaugeBar(Panel root)
    {
        // Adjust only the detail gauge's footprint here. Its background, frame,
        // fills, markers, and flag cues are owned by HeatGaugeDetailVisualizer.
        var bar = new Border { Height = 11, MinWidth = 160, Margin = new Thickness(12, 0), HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch, IsHitTestVisible = false };
        root.Children.Add(bar);
        return bar;
    }

    public static void DetachedPostfix(Visual __instance)
    {
        try
        {
            if (__instance is not Control screen)
                return;

            HeatDetailVisualizer.Detach(screen);
            if (HeatGaugeDetailVisualizer.TryGet(screen, out var gauge)) gauge.Detach();
        }
        catch (Exception ex)
        {
            ThermalAviatorLog.Write($"Thermal Control Panel detach failed: {ex}");
        }
    }

    /// <summary>Refreshes selected-block values while the Control Panel detail screen is visible.</summary>
    public static void Tick() => HeatDetailDataBinder.Tick();

    /// <summary>Refreshes detail views from the Control Panel's actual selection view model.</summary>
    public static void ControlPanelUpdatedPostfix(object __instance)
    {
        try
        {
            HeatDetailDataBinder.ViewModelUpdated(__instance);
        }
        catch (Exception ex)
        {
            ThermalAviatorLog.Write($"Thermal Control Panel view-model refresh failed: {ex}");
        }
    }

    private static bool TryGetRoot(Control screen, out Panel root)
    {
        if (screen is UserControl { Content: Panel panel })
        {
            root = panel;
            return true;
        }
        root = null!;
        return false;
    }

}

