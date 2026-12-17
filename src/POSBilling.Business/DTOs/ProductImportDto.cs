namespace POSBilling.Business.DTOs;

public enum BulkImportDuplicateMode
{
    SkipDuplicates = 0,
    UpdatePriceAndAddStock = 1
}

public class ExcelProductImportRow
{
    public int RowNumber { get; set; }
    public string Name { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public string Unit { get; set; } = "Pcs";
    public decimal SheetPurchasePrice { get; set; }
    public decimal? SheetSellingPrice { get; set; }
    public int Stock { get; set; }
    public int MinimumStock { get; set; } = 5;
    public string? Barcode { get; set; }
    public string? Size { get; set; }
    public string? Color { get; set; }
    public string? Description { get; set; }
    public string? ValidationError { get; set; }
    public string? StatusNote { get; set; }
    public int MergedCount { get; set; } = 1;

    public bool IsValid => string.IsNullOrWhiteSpace(ValidationError);
}

public record BulkImportProductRequest(
    List<ExcelProductImportRow> Rows,
    decimal TransportChargesPerUnit,
    decimal ProfitPerUnit,
    bool UseCalculatedSalePrice = true,
    BulkImportDuplicateMode DuplicateMode = BulkImportDuplicateMode.SkipDuplicates,
    bool CreateMissingCategories = true,
    int? FallbackCategoryId = null,
    int? UserId = null
);

public record BulkImportProductResult(
    int InsertedCount,
    int UpdatedCount,
    int SkippedCount,
    int CreatedCategoriesCount,
    List<string> Errors
);
