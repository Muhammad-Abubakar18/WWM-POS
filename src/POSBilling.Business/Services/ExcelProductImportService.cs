using System.Globalization;
using System.Text;
using ClosedXML.Excel;
using POSBilling.Business.DTOs;

namespace POSBilling.Business.Services;

public static class ExcelProductImportService
{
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

    public static List<ExcelProductImportRow> ParseFile(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            throw new FileNotFoundException("Selected Excel/CSV file could not be found.", filePath);

        string ext = Path.GetExtension(filePath).ToLowerInvariant();
        if (ext == ".csv")
            return ParseCsv(filePath);

        if (ext == ".xlsx" || ext == ".xlsm")
            return ParseXlsx(filePath);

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

    private static List<ExcelProductImportRow> ParseXlsx(string filePath)
    {
        using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var workbook = new XLWorkbook(stream);
        var ws = workbook.Worksheets.FirstOrDefault()
            ?? throw new InvalidOperationException("The Excel workbook does not contain any worksheets.");

        var usedRange = ws.RangeUsed();
        if (usedRange == null)
            return new List<ExcelProductImportRow>();

        int firstRow = usedRange.FirstRow().RowNumber();
        int lastRow = usedRange.LastRow().RowNumber();
        int firstCol = usedRange.FirstColumn().ColumnNumber();
        int lastCol = usedRange.LastColumn().ColumnNumber();

        var headerMap = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int col = firstCol; col <= lastCol; col++)
        {
            string headerText = NormalizeHeader(ws.Cell(firstRow, col).GetFormattedString());
            if (!string.IsNullOrEmpty(headerText) && !headerMap.ContainsKey(headerText))
            {
                headerMap[headerText] = col;
            }
        }

        var rows = new List<ExcelProductImportRow>();
        for (int r = firstRow + 1; r <= lastRow; r++)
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
                        return ws.Cell(r, colIdx).GetFormattedString().Trim();
                    }
                }
                return string.Empty;
            }

            rows.Add(BuildRow(
                r,
                GetCell("Product Name", "Name", "Item", "Item Name", "Title", "Product"),
                GetCell("Category", "Category Name", "Cat"),
                GetCell("Unit", "UOM", "Measurement"),
                GetCell("Purchase Price", "Purchase", "Cost", "Cost Price", "Buy Price", "Rate"),
                GetCell("Sale Price (Optional)", "Sale Price", "Selling Price", "Retail Price", "MRP", "Price"),
                GetCell("Stock", "Qty", "Quantity", "Current Stock", "Opening Stock"),
                GetCell("Min Stock", "Minimum Stock", "Reorder Level"),
                GetCell("Barcode / SKU", "Barcode", "SKU", "Code"),
                GetCell("Size"),
                GetCell("Color", "Colour"),
                GetCell("Description", "Notes", "Remarks")
            ));
        }

        return rows;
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

            rows.Add(BuildRow(
                r + 1,
                GetCol("Product Name", "Name", "Item", "Item Name", "Title", "Product"),
                GetCol("Category", "Category Name", "Cat"),
                GetCol("Unit", "UOM", "Measurement"),
                GetCol("Purchase Price", "Purchase", "Cost", "Cost Price", "Buy Price", "Rate"),
                GetCol("Sale Price (Optional)", "Sale Price", "Selling Price", "Retail Price", "MRP", "Price"),
                GetCol("Stock", "Qty", "Quantity", "Current Stock", "Opening Stock"),
                GetCol("Min Stock", "Minimum Stock", "Reorder Level"),
                GetCol("Barcode / SKU", "Barcode", "SKU", "Code"),
                GetCol("Size"),
                GetCol("Color", "Colour"),
                GetCol("Description", "Notes", "Remarks")
            ));
        }

        return rows;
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
