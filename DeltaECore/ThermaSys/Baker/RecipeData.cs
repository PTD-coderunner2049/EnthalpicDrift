namespace DeltaEnthalpy.ThermaSys.Baker;

// Plain copies of the game's definitions, so the baking logic runs without the game.

public sealed record ItemAmountData(string ItemId, double Amount);

/// <param name="IsRaw">An ore: expansion stops here.</param>
/// <param name="MassPerUnit">Kilograms per unit; null when it could not be read.</param>
public sealed record ItemData(string Id, string Name, bool IsRaw, double? MassPerUnit);

public sealed record RecipeData(string Id, IReadOnlyList<ItemAmountData> Inputs, IReadOnlyList<ItemAmountData> Outputs);

public sealed record BlockData(string Id, string Name, IReadOnlyList<ItemAmountData> Components);

public sealed record RawMaterialMass(string ItemId, string Name, double MassKg);

public sealed record BlockComposition(string BlockId, string BlockName, IReadOnlyList<RawMaterialMass> Materials);

public sealed record BakeIssue(string Kind, string Subject, string Detail);

public sealed record BakeResult(IReadOnlyList<BlockComposition> Compositions, IReadOnlyList<BakeIssue> Issues);
