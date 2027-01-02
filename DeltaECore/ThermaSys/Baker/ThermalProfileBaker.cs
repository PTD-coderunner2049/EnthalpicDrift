using System.Globalization;
using System.Text;
using DeltaEnthalpy.ThermaSys.Enthalpy;
using DeltaEnthalpy.ThermaSys.Shared;
using DeltaEnthalpy.ThermaSys.Temperature;

namespace DeltaEnthalpy.ThermaSys;

/// <summary>Combines Enthalpy and Temperature: material masses to block thermal profiles, and their review CSV.</summary>
internal static class ThermalProfileBaker
{
    public const string FileName = "BlockThermalProfiles.csv";

    public static List<BlockThermalProfile> Bake(IEnumerable<BlockRawMaterials> blocks, Modifiers modifiers)
    {
        var table = ThermaSysThermalTable.Default;
        var profiles = new List<BlockThermalProfile>();
        foreach (var block in blocks)
        {
            if (block.Incompatible != null || block.TotalKg <= 0)
                continue;
            var t = ThresholdCalculator.Calculate(block.MassKg, table, modifiers.X, modifiers.O);
            profiles.Add(new(block.BlockId, block.BlockName, block.TotalKg, t,
                TemperatureLookup.FromEnergy(t.C_s, block.MassKg, table),
                table.BlockEnergy(table.RowAt(293.15), block.MassKg)));
        }
        return profiles;
    }

    public static void WriteCsv(string folder, IEnumerable<BlockThermalProfile> profiles)
    {
        var rows = new StringBuilder("BlockName,BlockId,MassKg,C_z,C_f,C_s,C_m,C_l,T_s,T_l\r\n");
        foreach (var p in profiles.OrderBy(p => p.BlockName, StringComparer.Ordinal).ThenBy(p => p.BlockId, StringComparer.Ordinal))
        {
            var t = p.Thresholds;
            rows.Append('"').Append(p.BlockName.Replace("\"", "\"\"")).Append("\",").Append(p.BlockId);
            foreach (var value in new[] { p.TotalKg, t.C_z, t.C_f, t.C_s, t.C_m, t.C_l, p.T_s, t.T_l })
                rows.Append(',').Append(value.ToString("0.###", CultureInfo.InvariantCulture));
            rows.Append("\r\n");
        }
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, FileName), rows.ToString(), new UTF8Encoding(true));
    }
}
