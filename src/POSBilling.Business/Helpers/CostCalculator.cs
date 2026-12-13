using System;
using System.Globalization;
using System.Text.RegularExpressions;
using POSBilling.Data.Models;

namespace POSBilling.Business.Helpers;

/// <summary>
/// Precision cost and margin calculator for sports products, measurement units, and variants.
/// Accurately handles multipliers for Feet, Kilograms, Grams, Meters, Packs, and custom variant costs.
/// Protects against multiplying discrete units (Pcs, Box, Pair, Set, Dozen) or quantity prefixes ({qty}x).
/// </summary>
public static class CostCalculator
{
    private static readonly Regex QtyPrefixRegex = new(@"^\(?\s*\d+\s*[xX]\s*", RegexOptions.Compiled);
    private static readonly Regex CompositePartRegex = new(@"(\d+)\s*[xX]\s+([^,]+)", RegexOptions.Compiled);
    private static readonly Regex PackRegex = new(@"(?:pack of|pack|\-pack)\s*(\d+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    // Continuous measurement regexes with word boundaries to avoid matching words like "mix" or "medium"
    private static readonly Regex FeetRegex = new(@"\b(\d+(?:\.\d+)?)\s*(?:ft|foot|feet|')\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex KgRegex = new(@"\b(\d+(?:\.\d+)?)\s*(?:kg|kilo|kilograms?)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex GramRegex = new(@"\b(\d+(?:\.\d+)?)\s*(?:g|gm|grams?)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex MeterRegex = new(@"\b(\d+(?:\.\d+)?)\s*(?:m|meter|metres?)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>
    /// Computes the true purchase cost for a single unit of a given size/measurement string based on product base cost and unit.
    /// </summary>
    public static decimal CalculateCostFromSizeAndUnit(decimal basePurchasePrice, string? unit, string? sizeText, decimal? explicitVariantPurchasePrice = null)
    {
        // 1. Explicit variant purchase cost takes highest precedence
        if (explicitVariantPurchasePrice.HasValue && explicitVariantPurchasePrice.Value > 0)
        {
            return explicitVariantPurchasePrice.Value;
        }

        if (basePurchasePrice <= 0) return 0m;
        if (string.IsNullOrWhiteSpace(sizeText)) return basePurchasePrice;

        var u = (unit ?? "Pcs").Trim().ToLowerInvariant();
        var s = sizeText.Trim('(', ')', ' ', '\t');

        // 2. Strip any cart quantity prefix like "30x " or "(1x " so quantity is never treated as a size multiplier
        s = QtyPrefixRegex.Replace(s, "").Trim('(', ')', ' ', '\t');
        if (string.IsNullOrWhiteSpace(s)) return basePurchasePrice;

        var sLower = s.ToLowerInvariant();

        // 3. Pack / Bundle handling (e.g. "Pack of 3", "3 Pcs pack", "3-pack")
        var matchPack = PackRegex.Match(sLower);
        if (matchPack.Success && decimal.TryParse(matchPack.Groups[1].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out var packMult) && packMult > 0)
        {
            return basePurchasePrice * packMult;
        }

        // 4. Check for Continuous Measurement Multipliers (Length, Weight)
        // Rule: Only apply measurement multiplier if the product unit itself indicates a continuous unit (e.g., Ft, Kg, M)

        // Length in Feet (e.g., unit is Ft, or size contains ft)
        var matchFt = FeetRegex.Match(sLower);
        if (matchFt.Success && decimal.TryParse(matchFt.Groups[1].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal ftVal) && ftVal > 0)
        {
            if (u.Contains("ft") || u.Contains("foot") || u.Contains("feet") || u == "'")
            {
                return basePurchasePrice * ftVal;
            }
        }

        // Weight in Kilograms / Grams
        var matchKg = KgRegex.Match(sLower);
        if (matchKg.Success && decimal.TryParse(matchKg.Groups[1].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal kgVal) && kgVal > 0)
        {
            if (u.Contains("kg") || u.Contains("kilo"))
            {
                return basePurchasePrice * kgVal;
            }
        }

        var matchGram = GramRegex.Match(sLower);
        if (matchGram.Success && decimal.TryParse(matchGram.Groups[1].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal gVal) && gVal > 0)
        {
            if (u.Contains("kg") || u.Contains("kilo"))
            {
                return basePurchasePrice * (gVal / 1000m);
            }
        }

        // Length in Meters
        var matchMeter = MeterRegex.Match(sLower);
        if (matchMeter.Success && decimal.TryParse(matchMeter.Groups[1].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal mVal) && mVal > 0)
        {
            if (u == "m" || u.Contains("meter") || u.Contains("metre"))
            {
                return basePurchasePrice * mVal;
            }
        }

        // 5. For discrete units (Pcs, Box, Pair, Set, Dozen, etc.) or standard apparel sizes (e.g. 24\36, 40, 42, M, XL, MIX):
        // The base purchase price is already the unit price for that item.
        return basePurchasePrice;
    }

    /// <summary>
    /// Computes the unit purchase cost for a variant.
    /// </summary>
    public static decimal CalculateVariantCost(decimal basePurchasePrice, string? unit, string? sizeText, decimal? explicitVariantPurchasePrice)
    {
        return CalculateCostFromSizeAndUnit(basePurchasePrice, unit, sizeText, explicitVariantPurchasePrice);
    }

    /// <summary>
    /// Computes historical or snapshot cost for a SaleItem, supporting consolidated variant text like "2x 1kg, 1x 2kg" or "1x 4ft".
    /// </summary>
    public static decimal CalculateHistoricalItemCost(SaleItem item, Product product)
    {
        if (item == null || product == null) return 0m;

        // 1. If line item has a composite SelectedSize string (e.g. "2x White 1box, 2x White 2box" or "2x 1kg, 1x 2kg")
        if (!string.IsNullOrWhiteSpace(item.SelectedSize))
        {
            var matches = CompositePartRegex.Matches(item.SelectedSize);
            if (matches.Count > 0)
            {
                decimal totalCompositeCost = 0m;
                int totalSubQty = 0;
                foreach (Match match in matches)
                {
                    if (int.TryParse(match.Groups[1].Value, out int subQty) && subQty > 0)
                    {
                        var partSize = match.Groups[2].Value.Trim('(', ')', ' ', '\t', ';');
                        decimal unitCost = CalculateCostFromSizeAndUnit(product.PurchasePrice, product.Unit, partSize);
                        totalCompositeCost += unitCost * subQty;
                        totalSubQty += subQty;
                    }
                }
                if (totalSubQty > 0 && totalCompositeCost > 0)
                {
                    return totalCompositeCost;
                }
            }

            // Single size text (e.g. "4ft" or "2.5kg" or "30x blue black green 24\36box")
            decimal singleUnitCost = CalculateCostFromSizeAndUnit(product.PurchasePrice, product.Unit, item.SelectedSize);
            return singleUnitCost * item.Quantity;
        }

        // 2. If single variant entity is linked
        if (item.ProductVariant != null)
        {
            decimal varCost = CalculateVariantCost(product.PurchasePrice, product.Unit, item.ProductVariant.Size, item.ProductVariant.PurchasePrice);
            return varCost * item.Quantity;
        }

        // 3. Standard item fallback
        return item.Quantity * product.PurchasePrice;
    }
}
