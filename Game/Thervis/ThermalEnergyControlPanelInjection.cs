using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using EnthalpicDrift.Game.Thersys;
using EnthalpicDrift.Thersys.Shared;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace EnthalpicDrift.Game.Thervis;

/// <summary>Adds the selected block's thermal energy to its Control Panel details.</summary>
internal static class ThermalEnergyControlPanelInjection
{
    private const string DetailViewNamespace = "Keen.Game2.Client.UI.TerminalScreen.ControlPanel.BlockDetails.Views.";
    private static readonly Dictionary<Control, TextBlock> EnergyReadouts = new();
    private static readonly Dictionary<Control, Border> ResourceNodeCards = new();
    private const BindingFlags ReflectionFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static PropertyInfo? _modelProperty;
    private static FieldInfo? _blocksField;
    private static bool _modelAccessResolved;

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
                if (!EnergyReadouts.ContainsKey(screen))
                {
                    var style = FindTextStyle(root);
                    var readout = new TextBlock
                    {
                        FontSize = style?.FontSize ?? 14,
                        FontWeight = style?.FontWeight ?? FontWeight.Normal,
                        Foreground = style?.Foreground ?? Brushes.White,
                        TextWrapping = TextWrapping.NoWrap,
                        IsHitTestVisible = false,
                        HorizontalAlignment = HorizontalAlignment.Right,
                        VerticalAlignment = VerticalAlignment.Bottom,
                        Margin = new Thickness(12),
                    };
                    if (style is not null)
                        readout.FontFamily = style.FontFamily;
                    root.Children.Add(readout);
                    EnergyReadouts.Add(screen, readout);
                }
                Refresh(screen);
            }
            else if (string.Equals(shortName, "ResourceNodeBlockDetailScreen", StringComparison.Ordinal)
                && !ResourceNodeCards.ContainsKey(screen))
            {
                var card = CreateResourceNodeCard();
                root.Children.Add(card);
                ResourceNodeCards.Add(screen, card);
            }
        }
        catch (Exception ex)
        {
            ThermalAviationUiLog.Write($"Thermal Control Panel attach failed: {ex}");
        }
    }

    public static void DetachedPostfix(Visual __instance)
    {
        try
        {
            if (__instance is not Control screen)
                return;

            if (EnergyReadouts.Remove(screen, out var readout) && readout.Parent is Panel readoutParent)
                readoutParent.Children.Remove(readout);
            if (ResourceNodeCards.Remove(screen, out var card) && card.Parent is Panel cardParent)
                cardParent.Children.Remove(card);
        }
        catch (Exception ex)
        {
            ThermalAviationUiLog.Write($"Thermal Control Panel detach failed: {ex}");
        }
    }

    /// <summary>Refreshes selected-block values while the Control Panel detail screen is visible.</summary>
    public static void Tick()
    {
        foreach (var screen in EnergyReadouts.Keys.ToArray())
        {
            try { Refresh(screen); }
            catch (Exception ex) { ThermalAviationUiLog.Write($"Thermal Control Panel refresh failed: {ex}"); }
        }
    }

    private static void Refresh(Control screen)
    {
        if (!EnergyReadouts.TryGetValue(screen, out var readout))
            return;
        if (screen.DataContext is not { } viewModel || !TryGetFirstTargetBlock(viewModel, out var block)
            || !BlockThermalEnergyWatch.TryGetBlockKey(block, out string key))
        {
            readout.Text = "Δh : unavailable";
            return;
        }

        if (!BlockThermalProfileStore.TryGet(block.Definition.Guid.ToString(), out var profile)
            || !BlockThermalStateStore.TryGet(key, out var state))
        {
            readout.Text = "Δh : unavailable";
            return;
        }

        var display = ThermalEnergyDisplayData.Create(state, profile);
        readout.Text = display.IsAvailable
            ? $"Δh : {display.FormatEnergy()} ({display.FormatTemperature()})"
            : "Δh : unavailable";
    }

    private static bool TryGetFirstTargetBlock(object viewModel, out CubeBlockComponent block)
    {
        if (!_modelAccessResolved)
        {
            _modelProperty = viewModel.GetType().GetProperty("Model", ReflectionFlags);
            _blocksField = _modelProperty?.PropertyType.GetField("Blocks", ReflectionFlags);
            _modelAccessResolved = true;
        }

        object? model = _modelProperty?.GetValue(viewModel);
        if (model is not null && _blocksField?.GetValue(model) is IEnumerable blockPairs)
        {
            foreach (object? pair in blockPairs)
            {
                if (pair is ITuple tuple && tuple.Length > 0 && tuple[0] is CubeBlockComponent target)
                {
                    block = target;
                    return true;
                }
            }
        }

        block = null!;
        return false;
    }

    private static TextBlock? FindTextStyle(Control root)
    {
        if (root is TextBlock text)
            return text;
        if (root is Panel panel)
        {
            foreach (var child in panel.Children.OfType<Control>())
                if (FindTextStyle(child) is { } found)
                    return found;
        }
        else if (root is Decorator { Child: { } child })
            return FindTextStyle(child);
        return null;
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

    // Keep the existing C research card intact while the A/B/D prototype cards are retired.
    private static Border CreateResourceNodeCard() => new()
    {
        Child = new StackPanel
        {
            Spacing = 2,
            Children =
            {
                new TextBlock { Text = "PROBE C", Foreground = Brushes.White, FontSize = 16, FontWeight = FontWeight.Bold },
                new TextBlock { Text = "ResourceNodeBlockDetailScreen", Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap, FontSize = 11 },
            },
        },
        Background = new SolidColorBrush(Color.FromArgb(245, 25, 35, 45)),
        BorderBrush = new SolidColorBrush(Color.FromRgb(180, 105, 25)),
        BorderThickness = new Thickness(2),
        CornerRadius = new CornerRadius(3),
        Padding = new Thickness(9, 6),
        Margin = new Thickness(12, 12, 12, 128),
        HorizontalAlignment = HorizontalAlignment.Right,
        VerticalAlignment = VerticalAlignment.Bottom,
        MaxWidth = 250,
        IsHitTestVisible = false,
        ZIndex = 1000,
    };
}
