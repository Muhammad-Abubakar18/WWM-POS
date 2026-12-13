namespace POSBilling.Business.DTOs;

public record ProductChartDto(
    string ProductName,
    int TotalQuantitySold,
    decimal TotalRevenue
);
