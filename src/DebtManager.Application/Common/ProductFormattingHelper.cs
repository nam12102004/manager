using System.Globalization;
using DebtManager.Domain.Entities;

namespace DebtManager.Application.Common;

public static class ProductFormattingHelper
{
    public static string FormatStockDisplay(decimal totalStock, ICollection<ProductUnit>? units, string? baseUom)
    {
        var viCulture = CultureInfo.GetCultureInfo("vi-VN");
        var baseName = !string.IsNullOrWhiteSpace(baseUom) ? baseUom : "Cái";
        if (units == null || units.Count <= 1)
        {
            return $"{Math.Round(totalStock, 2).ToString("#,##0.##", viCulture)} {baseName}";
        }

        var sortedUnits = units.OrderBy(u => u.ConversionRate).ToList();
        var parts = new List<string>();
        bool hasBase = sortedUnits.Any(u => u.IsBaseUnit || u.ConversionRate == 1);
        if (!hasBase)
        {
            parts.Add($"{Math.Round(totalStock, 2).ToString("#,##0.##", viCulture)} {baseName}");
        }

        foreach (var u in sortedUnits)
        {
            var rate = u.ConversionRate > 0 ? u.ConversionRate : 1m;
            if (u.IsBaseUnit || rate == 1m)
            {
                parts.Add($"{Math.Round(totalStock, 2).ToString("#,##0.##", viCulture)} {u.UnitName}");
            }
            else
            {
                decimal unitQty = Math.Round(totalStock / rate, 2);
                parts.Add($"{unitQty.ToString("#,##0.##", viCulture)} {u.UnitName}");
            }
        }

        return string.Join(" | ", parts);
    }
}
