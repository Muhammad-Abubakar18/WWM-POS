using System.Globalization;
using System.Text;
using ClosedXML.Excel;
using POSBilling.Business.DTOs;

namespace POSBilling.Business.Services;

public static class ExcelProductImportService
{
    private static readonly string[] NameKeys = { "Product Name", "Name", "Item", "Item Name", "Title", "Product", "Particulars" };
    private static readonly string[] CategoryKeys = { "Category", "Category Name", "Cat" };
    private static readonly string[] UnitKeys = { "Unit", "UOM", "Measurement" };
    private static readonly string[] PurchaseKeys = { "Purchase Price", "Purchase", "Cost", "Cost Price", "Buy Price", "Rate", "Avg Unit Price (PKR)", "Avg Unit Price" };
    private static readonly string[] GenericPriceKeys = { "Price (PKR)", "Unit Price (PKR)", "Unit Price", "Price" };
    private static readonly string[] SaleKeys = { "Sale Price (Optional)", "Sale Price", "Selling Price", "Retail Price", "MRP" };
    private static readonly string[] StockKeys = { "Stock", "Qty", "Quantity", "Current Stock", "Opening Stock", "Total Stock" };
    private static readonly string[] MinStockKeys = { "Min Stock", "Minimum Stock", "Reorder Level" };
    private static readonly string[] BarcodeKeys = { "Barcode / SKU", "Barcode", "SKU", "Code" };
    private static readonly string[] SizeKeys = { "Size" };
    private static readonly string[] ColorKeys = { "Color", "Colour" };
    private static readonly string[] DescriptionKeys = { "Description", "Notes", "Remarks" };

    public static decimal CalculateFinalPurchasePrice(decimal sheetPurchasePrice, decimal transportChargesPerUnit)
    {
        decimal purchase = Math.Max(0m, sheetPurchasePrice);
        decimal transport = Math.Max(0m, transportChargesPerUnit);
        return Math.Round(purchase + transport, 2, MidpointRounding.AwayFromZero);
    }

    public static decimal CalculateSalePrice(
        decimal finalPurchasePrice,
        decimal profitPerUnit,
        decimal? sheetSellingPrice = null,
        bool useCalculatedSalePrice = true)
    {
        decimal profit = Math.Max(0m, profitPerUnit);
        if (!useCalculatedSalePrice && sheetSellingPrice.HasValue && sheetSellingPrice.Value >= finalPurchasePrice)
        {
            return Math.Round(sheetSellingPrice.Value, 2, MidpointRounding.AwayFromZero);
        }

        return Math.Round(finalPurchasePrice + profit, 2, MidpointRounding.AwayFromZero);
    }

    public static string NormalizeUnit(string? rawUnit)
    {
        if (string.IsNullOrWhiteSpace(rawUnit))
            return "Pcs";

        var trimmed = rawUnit.Trim();
        if (trimmed.Equals("pair", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Equals("pairs", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Equals("pr", StringComparison.OrdinalIgnoreCase))
        {
            return "Pair";
        }

        return "Pcs";
    }

    public static List<string> GetWorksheetNames(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            return new List<string>();

        string ext = Path.GetExtension(filePath).ToLowerInvariant();
        if (ext != ".xlsx" && ext != ".xlsm")
            return new List<string>();

        using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var workbook = new XLWorkbook(stream);
        return workbook.Worksheets.Select(w => w.Name).ToList();
    }

    public static string? DetectBestWorksheetName(string filePath)
    {
        string ext = Path.GetExtension(filePath).ToLowerInvariant();
        if (ext != ".xlsx" && ext != ".xlsm")
            return null;

        using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var workbook = new XLWorkbook(stream);

        string? bestName = workbook.Worksheets.FirstOrDefault()?.Name;
        int bestScore = -1;

        foreach (var ws in workbook.Worksheets)
        {
            var (_, score) = FindBestHeaderRow(ws);
            if (score > bestScore)
            {
                bestScore = score;
                bestName = ws.Name;
            }
        }

        return bestName;
    }

    public static List<ExcelProductImportRow> ParseFile(string filePath, string? worksheetName = null)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            throw new FileNotFoundException("Selected Excel/CSV file could not be found.", filePath);

        string ext = Path.GetExtension(filePath).ToLowerInvariant();
        if (ext == ".csv")
            return ParseCsv(filePath);

        if (ext == ".xlsx" || ext == ".xlsm")
            return ParseXlsx(filePath, worksheetName);

        throw new NotSupportedException($"Unsupported file format '{ext}'. Please select an .xlsx, .xlsm, or .csv file.");
    }

    public static void CreateSampleTemplate(string filePath)
    {
        using var workbook = new XLWorkbook();
        var ws = workbook.Worksheets.Add("Products");

        string[] headers =
        {
            "Product Name",
            "Category",
            "Unit",
            "Purchase Price",
            "Stock",
            "Barcode / SKU",
            "Size",
            "Color",
            "Min Stock",
            "Sale Price (Optional)"
        };

        for (int i = 0; i < headers.Length; i++)
        {
            var cell = ws.Cell(1, i + 1);
            cell.Value = headers[i];
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#1B263B");
            cell.Style.Font.FontColor = XLColor.White;
            cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        }

        // Sample Row 1
        ws.Cell(2, 1).Value = "Classic Leather Jacket";
        ws.Cell(2, 2).Value = "Jackets";
        ws.Cell(2, 3).Value = "Pcs";
        ws.Cell(2, 4).Value = 400;
        ws.Cell(2, 5).Value = 15;
        ws.Cell(2, 6).Value = "";
        ws.Cell(2, 7).Value = "L";
        ws.Cell(2, 8).Value = "Black";
        ws.Cell(2, 9).Value = 5;
        ws.Cell(2, 10).Value = "";

        // Sample Row 2
        ws.Cell(3, 1).Value = "Oxford Formal Shoes";
        ws.Cell(3, 2).Value = "Shoes";
        ws.Cell(3, 3).Value = "Pair";
        ws.Cell(3, 4).Value = 1200;
        ws.Cell(3, 5).Value = 10;
        ws.Cell(3, 6).Value = "WWM-SHOE01";
        ws.Cell(3, 7).Value = "42";
        ws.Cell(3, 8).Value = "Brown";
        ws.Cell(3, 9).Value = 3;
        ws.Cell(3, 10).Value = "";

        ws.Columns().AdjustToContents();
        workbook.SaveAs(filePath);
    }

    private static (int HeaderRowNumber, int Score) FindBestHeaderRow(IXLWorksheet ws)
    {
        var usedRange = ws.RangeUsed();
        if (usedRange == null)
            return (1, 0);

        int firstRow = usedRange.FirstRow().RowNumber();
        int lastRow = Math.Min(usedRange.LastRow().RowNumber(), firstRow + 20);
        int firstCol = usedRange.FirstColumn().ColumnNumber();
        int lastCol = usedRange.LastColumn().ColumnNumber();

        int bestRow = firstRow;
        int bestScore = -1;

        for (int r = firstRow; r <= lastRow; r++)
        {
            var headers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int c = firstCol; c <= lastCol; c++)
            {
                string h = NormalizeHeader(ws.Cell(r, c).GetFormattedString());
                if (!string.IsNullOrEmpty(h))
                    headers.Add(h);
            }

            if (headers.Count == 0) continue;

            int score = 0;
            bool hasName = NameKeys.Any(k => headers.Contains(NormalizeHeader(k)));
            bool hasPurchase = PurchaseKeys.Any(k => headers.Contains(NormalizeHeader(k))) ||
                               GenericPriceKeys.Any(k => headers.Contains(NormalizeHeader(k)));
            bool hasStock = StockKeys.Any(k => headers.Contains(NormalizeHeader(k)));
            bool hasCategory = CategoryKeys.Any(k => headers.Contains(NormalizeHeader(k)));
            bool hasBarcode = BarcodeKeys.Any(k => headers.Contains(NormalizeHeader(k)));

            if (hasName) score += 5;
            if (hasPurchase) score += 3;
            if (hasStock) score += 2;
            if (hasCategory) score += 1;
            if (hasBarcode) score += 1;

            // Slight bonus for sheets that aren't summary-only
            if (headers.Contains(NormalizeHeader("Appearances (Bills)")))
                score -= 1;

            if (score > bestScore)
            {
                bestScore = score;
                bestRow = r;
            }
        }

        return (bestRow, bestScore);
    }

    private static List<ExcelProductImportRow> ParseXlsx(string filePath, string? worksheetName)
    {
        using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var workbook = new XLWorkbook(stream);

        IXLWorksheet? ws = null;
        if (!string.IsNullOrWhiteSpace(worksheetName))
        {
            ws = workbook.Worksheets.FirstOrDefault(w => w.Name.Equals(worksheetName, StringComparison.OrdinalIgnoreCase));
        }

        if (ws == null)
        {
            int bestScore = -1;
            foreach (var candidate in workbook.Worksheets)
            {
                var (_, score) = FindBestHeaderRow(candidate);
                if (score > bestScore)
                {
                    bestScore = score;
                    ws = candidate;
                }
            }
            ws ??= workbook.Worksheets.FirstOrDefault();
        }

        if (ws == null)
            throw new InvalidOperationException("The Excel workbook does not contain any worksheets.");

        var usedRange = ws.RangeUsed();
        if (usedRange == null)
            return new List<ExcelProductImportRow>();

        var (headerRow, _) = FindBestHeaderRow(ws);
        int lastRow = usedRange.LastRow().RowNumber();
        int firstCol = usedRange.FirstColumn().ColumnNumber();
        int lastCol = usedRange.LastColumn().ColumnNumber();

        var headerMap = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int col = firstCol; col <= lastCol; col++)
        {
            string headerText = NormalizeHeader(ws.Cell(headerRow, col).GetFormattedString());
            if (!string.IsNullOrEmpty(headerText) && !headerMap.ContainsKey(headerText))
            {
                headerMap[headerText] = col;
            }
        }

        bool hasExplicitPurchaseCol = PurchaseKeys.Any(k => headerMap.ContainsKey(NormalizeHeader(k)));

        var rows = new List<ExcelProductImportRow>();
        for (int r = headerRow + 1; r <= lastRow; r++)
        {
            bool allBlank = true;
            for (int c = firstCol; c <= lastCol; c++)
            {
                if (!string.IsNullOrWhiteSpace(ws.Cell(r, c).GetFormattedString()))
                {
                    allBlank = false;
                    break;
                }
            }
            if (allBlank) continue;

            string GetCell(params string[] keys)
            {
                foreach (var k in keys)
                {
                    if (headerMap.TryGetValue(NormalizeHeader(k), out int colIdx))
                    {
                        var cell = ws.Cell(r, colIdx);
                        string formatted = cell.GetFormattedString().Trim();
                        if (!string.IsNullOrEmpty(formatted))
                            return formatted;
                        return cell.Value.ToString().Trim();
                    }
                }
                return string.Empty;
            }

            string name = GetCell(NameKeys);
            if (IsSummaryOrTotalRow(name))
                continue;

            string purchaseRaw = GetCell(PurchaseKeys);
            if (string.IsNullOrWhiteSpace(purchaseRaw) && !hasExplicitPurchaseCol)
                purchaseRaw = GetCell(GenericPriceKeys);

            if (string.IsNullOrWhiteSpace(name) && string.IsNullOrWhiteSpace(purchaseRaw))
            {
                bool isFooterRow = false;
                for (int c = firstCol; c <= lastCol; c++)
                {
                    if (IsSummaryOrTotalRow(ws.Cell(r, c).GetFormattedString()))
                    {
                        isFooterRow = true;
                        break;
                    }
                }
                if (isFooterRow)
                    continue;
            }

            string saleRaw = GetCell(SaleKeys);

            rows.Add(BuildRow(
                r,
                name,
                GetCell(CategoryKeys),
                GetCell(UnitKeys),
                purchaseRaw,
                saleRaw,
                GetCell(StockKeys),
                GetCell(MinStockKeys),
                GetCell(BarcodeKeys),
                GetCell(SizeKeys),
                GetCell(ColorKeys),
                GetCell(DescriptionKeys)
            ));
        }

        return ConsolidateDuplicateRows(rows);
    }

    private static bool IsSummaryOrTotalRow(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return false;

        string t = name.Trim();
        return t.Equals("TOTAL", StringComparison.OrdinalIgnoreCase)
            || t.Equals("GRAND TOTAL", StringComparison.OrdinalIgnoreCase)
            || t.Equals("SUBTOTAL", StringComparison.OrdinalIgnoreCase)
            || t.StartsWith("TOTAL ", StringComparison.OrdinalIgnoreCase);
    }

    private static List<ExcelProductImportRow> ParseCsv(string filePath)
    {
        var lines = File.ReadAllLines(filePath);
        if (lines.Length < 2)
            return new List<ExcelProductImportRow>();

        var headers = SplitCsvLine(lines[0]);
        var headerMap = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < headers.Count; i++)
        {
            string norm = NormalizeHeader(headers[i]);
            if (!string.IsNullOrEmpty(norm) && !headerMap.ContainsKey(norm))
                headerMap[norm] = i;
        }

        bool hasExplicitPurchaseCol = PurchaseKeys.Any(k => headerMap.ContainsKey(NormalizeHeader(k)));

        var rows = new List<ExcelProductImportRow>();
        for (int r = 1; r < lines.Length; r++)
        {
            if (string.IsNullOrWhiteSpace(lines[r])) continue;
            var cols = SplitCsvLine(lines[r]);

            string GetCol(params string[] keys)
            {
                foreach (var k in keys)
                {
                    if (headerMap.TryGetValue(NormalizeHeader(k), out int idx) && idx < cols.Count)
                        return cols[idx].Trim();
                }
                return string.Empty;
            }

            string name = GetCol(NameKeys);
            if (IsSummaryOrTotalRow(name))
                continue;

            string purchaseRaw = GetCol(PurchaseKeys);
            if (string.IsNullOrWhiteSpace(purchaseRaw) && !hasExplicitPurchaseCol)
                purchaseRaw = GetCol(GenericPriceKeys);

            rows.Add(BuildRow(
                r + 1,
                name,
                GetCol(CategoryKeys),
                GetCol(UnitKeys),
                purchaseRaw,
                GetCol(SaleKeys),
                GetCol(StockKeys),
                GetCol(MinStockKeys),
                GetCol(BarcodeKeys),
                GetCol(SizeKeys),
                GetCol(ColorKeys),
                GetCol(DescriptionKeys)
            ));
        }

        return ConsolidateDuplicateRows(rows);
    }

    public static List<ExcelProductImportRow> ConsolidateDuplicateRows(List<ExcelProductImportRow> rows)
    {
        var consolidated = new List<ExcelProductImportRow>();
        var indexByKey = new Dictionary<string, ExcelProductImportRow>(StringComparer.OrdinalIgnoreCase);

        foreach (var row in rows)
        {
            if (!row.IsValid || string.IsNullOrWhiteSpace(row.Name))
            {
                consolidated.Add(row);
                continue;
            }

            string key = string.Join("|",
                row.Name.Trim().ToUpperInvariant(),
                row.SheetPurchasePrice.ToString("0.####", CultureInfo.InvariantCulture),
                (row.Barcode ?? string.Empty).Trim().ToUpperInvariant(),
                (row.Size ?? string.Empty).Trim().ToUpperInvariant(),
                (row.Color ?? string.Empty).Trim().ToUpperInvariant());

            if (indexByKey.TryGetValue(key, out var existing))
            {
                existing.Stock += Math.Max(0, row.Stock);
                existing.MergedCount += Math.Max(1, row.MergedCount);
                existing.MinimumStock = Math.Max(existing.MinimumStock, row.MinimumStock);
                if (string.IsNullOrWhiteSpace(existing.CategoryName) && !string.IsNullOrWhiteSpace(row.CategoryName))
                    existing.CategoryName = row.CategoryName;
                if (!existing.SheetSellingPrice.HasValue && row.SheetSellingPrice.HasValue)
                    existing.SheetSellingPrice = row.SheetSellingPrice;
            }
            else
            {
                indexByKey[key] = row;
                consolidated.Add(row);
            }
        }

        return consolidated;
    }

    private static ExcelProductImportRow BuildRow(
        int rowNumber,
        string name,
        string category,
        string unit,
        string purchaseStr,
        string sellingStr,
        string stockStr,
        string minStockStr,
        string barcode,
        string size,
        string color,
        string description)
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(name))
            errors.Add("Product Name is required");

        decimal purchasePrice = 0m;
        if (!TryParseDecimal(purchaseStr, out purchasePrice) || purchasePrice < 0m)
            errors.Add("Invalid Purchase Price");

        decimal? sellingPrice = null;
        if (!string.IsNullOrWhiteSpace(sellingStr))
        {
            if (TryParseDecimal(sellingStr, out decimal sp) && sp >= 0m)
                sellingPrice = sp;
            else
                errors.Add("Invalid Sale Price");
        }

        int stock = 0;
        if (!string.IsNullOrWhiteSpace(stockStr))
        {
            if (!TryParseInt(stockStr, out stock) || stock < 0)
                errors.Add("Invalid Stock");
        }

        int minStock = 5;
        if (!string.IsNullOrWhiteSpace(minStockStr))
        {
            if (!TryParseInt(minStockStr, out minStock) || minStock < 0)
                minStock = 5;
        }

        return new ExcelProductImportRow
        {
            RowNumber = rowNumber,
            Name = name.Trim(),
            CategoryName = category.Trim(),
            Unit = NormalizeUnit(unit),
            SheetPurchasePrice = purchasePrice,
            SheetSellingPrice = sellingPrice,
            Stock = stock,
            MinimumStock = minStock,
            Barcode = string.IsNullOrWhiteSpace(barcode) ? null : barcode.Trim(),
            Size = string.IsNullOrWhiteSpace(size) ? null : size.Trim(),
            Color = string.IsNullOrWhiteSpace(color) ? null : color.Trim(),
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            ValidationError = errors.Count > 0 ? string.Join("; ", errors) : null
        };
    }

    private static string NormalizeHeader(string header)
    {
        var sb = new StringBuilder();
        foreach (char ch in header.Trim().ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(ch))
                sb.Append(ch);
        }
        return sb.ToString();
    }

    private static bool TryParseDecimal(string raw, out decimal value)
    {
        string cleaned = raw.Replace("PKR", "", StringComparison.OrdinalIgnoreCase)
            .Replace("Rs.", "", StringComparison.OrdinalIgnoreCase)
            .Replace("Rs", "", StringComparison.OrdinalIgnoreCase)
            .Replace(",", "")
            .Trim();

        return decimal.TryParse(cleaned, NumberStyles.Any, CultureInfo.InvariantCulture, out value)
            || decimal.TryParse(cleaned, NumberStyles.Any, CultureInfo.CurrentCulture, out value);
    }

    private static bool TryParseInt(string raw, out int value)
    {
        string cleaned = raw.Replace(",", "").Trim();
        if (int.TryParse(cleaned, NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
            return true;

        if (decimal.TryParse(cleaned, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal d))
        {
            value = (int)Math.Round(d, 0, MidpointRounding.AwayFromZero);
            return true;
        }

        value = 0;
        return false;
    }

    private static List<string> SplitCsvLine(string line)
    {
        var result = new List<string>();
        var current = new StringBuilder();
        bool inQuotes = false;

        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (c == '"')
            {
                if (inQuotes && i + 1 < line.Length && line[i + 1] == '"')
                {
                    current.Append('"');
                    i++;
                }
                else
                {
                    inQuotes = !inQuotes;
                }
            }
            else if (c == ',' && !inQuotes)
            {
                result.Add(current.ToString());
                current.Clear();
            }
            else
            {
                current.Append(c);
            }
        }
        result.Add(current.ToString());
        return result;
    }
}
