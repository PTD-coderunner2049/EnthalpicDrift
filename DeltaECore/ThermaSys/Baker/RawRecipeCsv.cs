using System.Globalization;
using System.Text;

namespace DeltaEnthalpy.ThermaSys.Baker;

/// <summary>Writes the review files. UTF-8 with BOM and '.' decimals, whatever the PC's locale.</summary>
public static class RawRecipeCsv
{
    public const string CompositionsFile = "BlockCompositions.csv";
    public const string IssuesFile = "Contaminated.csv";

    public static void Write(string folder, BakeResult result)
    {
        Directory.CreateDirectory(folder);

        var rows = new StringBuilder("BlockName,BlockId,RawMaterial,MassKg\r\n");
        foreach (var block in result.Compositions)
            foreach (var m in block.Materials)
                rows.Append(Cell(block.BlockName)).Append(',').Append(Cell(block.BlockId)).Append(',')
                    .Append(Cell(m.Name)).Append(',')
                    .Append(m.MassKg.ToString("0.###", CultureInfo.InvariantCulture)).Append("\r\n");

        var issues = new StringBuilder("Kind,Subject,Detail\r\n");
        foreach (var i in result.Issues)
            issues.Append(Cell(i.Kind)).Append(',').Append(Cell(i.Subject)).Append(',').Append(Cell(i.Detail)).Append("\r\n");

        var utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);
        File.WriteAllText(Path.Combine(folder, CompositionsFile), rows.ToString(), utf8);
        File.WriteAllText(Path.Combine(folder, IssuesFile), issues.ToString(), utf8);
    }

    private static string Cell(string value) =>
        value.IndexOfAny([',', '"', '\r', '\n']) < 0 ? value : "\"" + value.Replace("\"", "\"\"") + "\"";
}
