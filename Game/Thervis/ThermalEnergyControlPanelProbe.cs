using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using SE2Core;

namespace EnthalpicDrift.Game.Thervis;

/// <summary>Temporary probe that locates the selected block's inner Control Panel detail view.</summary>
internal static class ThermalEnergyControlPanelProbe
{
    private const string DetailViewNamespace = "Keen.Game2.Client.UI.TerminalScreen.ControlPanel.BlockDetails.Views.";
    private static readonly Dictionary<Control, Border> Attached = new();

    public static void AttachedPostfix(Visual __instance)
    {
        try
        {
            if (__instance is not Control screen
                || screen.GetType().FullName is not { } typeName
                || !typeName.StartsWith(DetailViewNamespace, StringComparison.Ordinal))
                return;
            if (Attached.ContainsKey(screen))
                return;

            if (screen is not UserControl { Content: Panel root })
            {
                string? contentType = (screen as ContentControl)?.Content?.GetType().FullName;
                Log.Write($"Thermal UI probe: detail view {typeName} root content is {contentType ?? "null"}, expected Avalonia Panel; attach skipped.");
                return;
            }

            var card = new Border
            {
                Child = new TextBlock
                {
                    Text = "ThermalEnergy\nUI probe attached\nData binding is next",
                    Foreground = Brushes.White,
                    TextWrapping = TextWrapping.Wrap,
                    FontSize = 13,
                },
                Background = new SolidColorBrush(Color.FromArgb(235, 25, 35, 45)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(80, 180, 210)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(3),
                Padding = new Thickness(12),
                Margin = new Thickness(12),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Bottom,
                MaxWidth = 320,
                IsHitTestVisible = false,
                ZIndex = 1000,
            };
            root.Children.Add(card);
            Attached.Add(screen, card);
            Log.Write($"Thermal UI probe: attached inside selected block detail view {typeName}.");
        }
        catch (Exception ex)
        {
            Log.Write($"Thermal UI probe attach failed: {ex}");
        }
    }

    public static void DetachedPostfix(Visual __instance)
    {
        try
        {
            if (__instance is not Control screen || !Attached.Remove(screen, out var card))
                return;
            if (card.Parent is Panel parent)
                parent.Children.Remove(card);
            Log.Write($"Thermal UI probe: detached from selected block detail view {screen.GetType().FullName}.");
        }
        catch (Exception ex)
        {
            Log.Write($"Thermal UI probe detach failed: {ex}");
        }
    }
}
