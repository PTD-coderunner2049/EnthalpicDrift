using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using System.Runtime.CompilerServices;
using SE2Core;

namespace EnthalpicDrift.Game.Thervis;

/// <summary>Temporary probe that locates the selected block's inner Control Panel detail view.</summary>
internal static class ThermalEnergyControlPanelProbe
{
    private const string DetailViewNamespace = "Keen.Game2.Client.UI.TerminalScreen.ControlPanel.BlockDetails.Views.";
    private const string IntegrityScreenName = "Keen.Game2.Client.UI.HUD.Blocks.BlockIntegrityScreen";
    private static readonly Dictionary<Control, Border> Attached = new();
    private static readonly Dictionary<Control, Border> IntegrityScreens = new();

    private static readonly Dictionary<string, (string Key, Color Color, double Offset)> DetailLabels = new(StringComparer.Ordinal)
    {
        ["FunctionalBlockDetailScreen"] = ("A", Color.FromRgb(25, 120, 190), 0),
        ["PowerableBlockDetailScreen"] = ("B", Color.FromRgb(35, 145, 95), 58),
        ["ResourceNodeBlockDetailScreen"] = ("C", Color.FromRgb(180, 105, 25), 116),
        ["ResourceContainerBlockDetailScreen"] = ("D", Color.FromRgb(150, 65, 165), 174),
    };

    public static void AttachedPostfix(Visual __instance)
    {
        try
        {
            if (__instance is not Control screen || screen.GetType().FullName is not { } typeName)
                return;

            if (string.Equals(typeName, IntegrityScreenName, StringComparison.Ordinal))
            {
                if (IntegrityScreens.ContainsKey(screen))
                    return;

                if (screen is UserControl { Content: Border hudRoot })
                {
                    int screenId = RuntimeHelpers.GetHashCode(screen);
                    if (hudRoot.Child is not { } content || !TryFindIntegrityStack(content, out var statusStack, out int progressIndex))
                    {
                        Log.Write($"Thermal UI probe: {typeName} instance={screenId}; no StackPanel containing ProgressBar found; tree={DescribeTree(hudRoot.Child)}.");
                        return;
                    }

                    var hudCard = CreateHudCard(screenId);
                    statusStack.Children.Insert(progressIndex + 1, hudCard);
                    IntegrityScreens.Add(screen, hudCard);
                    Log.Write($"Thermal UI probe: inserted [HUD #{screenId}] below integrity ProgressBar; instance={screenId}; dataContext={screen.DataContext?.GetType().FullName ?? "null"}; statusChildren={string.Join(",", statusStack.Children.Select(child => child.GetType().Name))}.");
                }
                else
                {
                    Log.Write($"Thermal UI probe: {typeName} instance={RuntimeHelpers.GetHashCode(screen)} attached, but expected Border content root; content={(screen as ContentControl)?.Content?.GetType().FullName ?? "null"}.");
                }
                return;
            }

            if (!typeName.StartsWith(DetailViewNamespace, StringComparison.Ordinal))
                return;
            if (Attached.ContainsKey(screen))
                return;

            if (!TryGetRoot(screen, out var root))
            {
                string? contentType = (screen as ContentControl)?.Content?.GetType().FullName;
                Log.Write($"Thermal UI probe: detail view {typeName} root content is {contentType ?? "null"}, expected Avalonia Panel; attach skipped.");
                return;
            }

            string shortName = typeName[(typeName.LastIndexOf('.') + 1)..];
            var label = DetailLabels.TryGetValue(shortName, out var knownLabel)
                ? knownLabel
                : ("?", Color.FromRgb(90, 90, 110), 232);
            var card = CreateCard(label.Key, shortName, label.Color, label.Offset);
            root.Children.Add(card);
            Attached.Add(screen, card);
            Log.Write($"Thermal UI probe: attached [{label.Key}] inside detail view {typeName}; instance={RuntimeHelpers.GetHashCode(screen)}; parent={screen.Parent?.GetType().FullName ?? "null"}; root={root.GetType().FullName}; children={DescribeChildren(root)}.");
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
            if (__instance is not Control screen)
                return;
            if (IntegrityScreens.Remove(screen, out var hudCard))
            {
                if (hudCard.Parent is Panel hudParent)
                    hudParent.Children.Remove(hudCard);
                Log.Write($"Thermal UI discovery: detached BlockIntegrityScreen instance {RuntimeHelpers.GetHashCode(screen)}.");
                return;
            }
            if (!Attached.Remove(screen, out var card))
                return;
            if (card.Parent is Panel parent)
                parent.Children.Remove(card);
            Log.Write($"Thermal UI probe: detached [{GetCardKey(card)}] from detail view {screen.GetType().FullName}.");
        }
        catch (Exception ex)
        {
            Log.Write($"Thermal UI probe detach failed: {ex}");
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

    private static bool TryFindIntegrityStack(Control root, out StackPanel statusStack, out int progressIndex)
    {
        if (root is StackPanel stack)
        {
            int index = stack.Children.IndexOf(stack.Children.OfType<ProgressBar>().FirstOrDefault()!);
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
        else if (root is Decorator { Child: { } child } && TryFindIntegrityStack(child, out statusStack, out progressIndex))
        {
            return true;
        }

        statusStack = null!;
        progressIndex = -1;
        return false;
    }

    private static Border CreateHudCard(int screenId)
    {
        return new Border
        {
            Child = new StackPanel
            {
                Spacing = 2,
                Children =
                {
                    new TextBlock { Text = $"THERMAL PROBE #{screenId}", Foreground = Brushes.White, FontSize = 14, FontWeight = FontWeight.Bold },
                    new TextBlock { Text = "BELOW INTEGRITY BAR", Foreground = Brushes.White, FontSize = 10 },
                },
            },
            Background = new SolidColorBrush(Color.FromArgb(245, 25, 35, 45)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(205, 75, 45)),
            BorderThickness = new Thickness(2),
            CornerRadius = new CornerRadius(3),
            Padding = new Thickness(7, 4),
            Margin = new Thickness(0, 4),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            MaxWidth = 250,
            IsHitTestVisible = false,
        };
    }

    private static Border CreateCard(string key, string description, Color color, double offset)
    {
        return new Border
        {
            Child = new StackPanel
            {
                Spacing = 2,
                Children =
                {
                    new TextBlock { Text = $"PROBE {key}", Foreground = Brushes.White, FontSize = 16, FontWeight = FontWeight.Bold },
                    new TextBlock { Text = description, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap, FontSize = 11 },
                },
            },
            Background = new SolidColorBrush(Color.FromArgb(245, 25, 35, 45)),
            BorderBrush = new SolidColorBrush(color),
            BorderThickness = new Thickness(2),
            CornerRadius = new CornerRadius(3),
            Padding = new Thickness(9, 6),
            Margin = new Thickness(12, 12, 12, 12 + offset),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom,
            MaxWidth = 250,
            IsHitTestVisible = false,
            ZIndex = 1000,
        };
    }

    private static string DescribeChildren(Panel root)
    {
        return string.Join(",", root.Children.Select(child => child.GetType().Name));
    }

    private static string DescribeTree(Control? root)
    {
        if (root is null)
            return "null";

        var lines = new List<string>();
        Visit(root, 0, lines);
        return string.Join(" | ", lines);

        static void Visit(Control control, int depth, List<string> lines)
        {
            if (depth > 4)
                return;

            string layout = control is Grid grid
                ? $" grid={grid.RowDefinitions.Count}r×{grid.ColumnDefinitions.Count}c"
                : string.Empty;
            if (control is Panel panel)
            {
                string slots = string.Join(",", panel.Children.Select(child =>
                    $"{child.GetType().Name}[r{Grid.GetRow(child)},c{Grid.GetColumn(child)},rs{Grid.GetRowSpan(child)},cs{Grid.GetColumnSpan(child)}]"));
                lines.Add($"{new string(' ', depth * 2)}{control.GetType().Name}{layout}({slots})");
                foreach (var child in panel.Children.OfType<Control>())
                    Visit(child, depth + 1, lines);
            }
            else
            {
                lines.Add($"{new string(' ', depth * 2)}{control.GetType().Name}{layout}");
                if (control is Decorator { Child: { } child })
                    Visit(child, depth + 1, lines);
            }
        }
    }

    private static string GetCardKey(Border card)
    {
        return (card.Child as StackPanel)?.Children.OfType<TextBlock>().FirstOrDefault()?.Text ?? "?";
    }
}
