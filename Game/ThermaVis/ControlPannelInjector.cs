using DeltaEnthalpy.ThermaVis;
using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using System.Runtime.CompilerServices;

namespace DeltaEnthalpy.Game.ThermaVis;

/// <summary>Lifecycle adapter for the HUD visualizer; kept separate from Control Panel research probes.</summary>
internal static class ControlPannelInjector
{
    // Presentation hook for the HUD: locates the game's integrity row, inserts
    // a gauge immediately below it, and passes those controls to the HUD visualizer.
    private const string IntegrityScreenName = "Keen.Game2.Client.UI.HUD.Blocks.BlockIntegrityScreen";
    public static void AttachedPostfix(Visual __instance)
    {
        try
        {
            if (__instance is not Control screen
                || !string.Equals(screen.GetType().FullName, IntegrityScreenName, StringComparison.Ordinal)
                || screen is not UserControl { Content: Border { Child: { } root } })
                return;

            if (HeatGaugeHUBVisualizer.TryGet(screen, out var existingVisualizer))
            {
                existingVisualizer.SetUnavailable();
                ThermalAviatorLog.Write($"Thermal HUD: reused overlay for BlockIntegrityScreen {RuntimeHelpers.GetHashCode(screen)}.");
                HeatGaugeDataBinder.Refresh(screen, screen.DataContext);
                return;
            }

            if (!TryFindIntegrityStack(root, out var stack, out int barIndex))
            {
                ThermalAviatorLog.Write($"Thermal HUD: no integrity ProgressBar found for screen {RuntimeHelpers.GetHashCode(screen)}.");
                return;
            }

            TextBlock? status = stack.Children.OfType<TextBlock>()
                .FirstOrDefault(text => text.Text?.StartsWith("Status:", StringComparison.OrdinalIgnoreCase) == true);
            Border gaugeBar = CreateGaugeBar(stack, barIndex);
            TextBlock? note = AddStatusNote(stack, status);
            HeatGaugeHUBVisualizer.Attach(screen, gaugeBar, note);
            HeatGaugeDataBinder.RegisterViewModel(screen);
            HeatGaugeDataBinder.Refresh(screen, screen.DataContext);
            ThermalAviatorLog.Write($"Thermal HUD: attached overlay to BlockIntegrityScreen {RuntimeHelpers.GetHashCode(screen)}.");
        }
        catch (Exception ex)
        {
            ThermalAviatorLog.Write($"Thermal HUD attach failed: {ex}");
        }
    }

    private static Border CreateGaugeBar(StackPanel stack, int integrityIndex)
    {
        var native = (ProgressBar)stack.Children[integrityIndex];
        // Change insertion position, width, height, and margins here; visual colors
        // and threshold rendering belong to HeatGaugeHUBVisualizer.
        var bar = new Border { Height = Math.Max(2, native.Bounds.Height * 0.4), Width = Math.Max(1, native.Bounds.Width), Margin = native.Margin, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center, IsHitTestVisible = false };
        native.SizeChanged += (_, _) => { bar.Width = Math.Max(1, native.Bounds.Width); bar.Height = Math.Max(3, native.Bounds.Height * 0.4); };
        stack.Children.Insert(integrityIndex + 1, bar);
        return bar;
    }

    private static TextBlock? AddStatusNote(StackPanel stack, TextBlock? status)
    {
        if (status is null) return null;
        int index = stack.Children.IndexOf(status);
        var note = new TextBlock { FontSize = status.FontSize, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center, IsHitTestVisible = false };
        var row = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 0 };
        stack.Children.Remove(status); row.Children.Add(status); row.Children.Add(note); stack.Children.Insert(index, row);
        return note;
    }

    /// <summary>Refreshes the visible HUD from the model's first targeted block after its game update.</summary>
    public static void ViewModelUpdatePostfix(object __instance)
    {
        try
        {
            HeatGaugeDataBinder.ViewModelUpdated(__instance);
        }
        catch (Exception ex)
        {
            ThermalAviatorLog.Write($"Thermal HUD target refresh failed: {ex}");
        }
    }

    public static void DetachedPostfix(Visual __instance)
    {
        try
        {
            if (__instance is Control screen && HeatGaugeHUBVisualizer.TryGet(screen, out var visualizer))
            {
                // Avalonia invokes this while unrooting the containing HUD. Keep
                // the modified subtree intact for a possible reattach; restoring
                // children here can throw because its visual root is already gone.
                visualizer.SetUnavailable();
                ThermalAviatorLog.Write($"Thermal HUD: BlockIntegrityScreen {RuntimeHelpers.GetHashCode(screen)} detached; overlay reset for reuse.");
            }
        }
        catch (Exception ex)
        {
            ThermalAviatorLog.Write($"Thermal HUD detach failed: {ex}");
        }
    }

    private static bool TryFindIntegrityStack(Control root, out StackPanel statusStack, out int progressIndex)
    {
        if (root is StackPanel stack)
        {
            var progressBar = stack.Children.OfType<ProgressBar>().FirstOrDefault();
            int index = progressBar is null ? -1 : stack.Children.IndexOf(progressBar);
            if (index >= 0)
            {
                statusStack = stack;
                progressIndex = index;
                return true;
            }
        }

        if (root is Panel panel)
        {
            foreach (var child in panel.Children.OfType<Control>())
            {
                if (TryFindIntegrityStack(child, out statusStack, out progressIndex))
                    return true;
            }
        }
        else if (root is Decorator { Child: { } child }
            && TryFindIntegrityStack(child, out statusStack, out progressIndex))
        {
            return true;
        }

        statusStack = null!;
        progressIndex = -1;
        return false;
    }

}

