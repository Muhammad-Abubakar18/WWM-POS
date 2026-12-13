namespace POSBilling.Business.DTOs;

public record ExpenseDto(
    int Id,
    string Description,
    string Category,
    decimal Amount,
    DateTime ExpenseDate,
    string? Notes,
    bool IsAdjusted,
    string? AdjustedFrom,
    DateTime? AdjustedAt,
    DateTime CreatedAt
);

public record CreateExpenseDto(
    string Description,
    string Category,
    decimal Amount,
    DateTime ExpenseDate,
    string? Notes
);
