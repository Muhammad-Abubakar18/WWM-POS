using Microsoft.EntityFrameworkCore;
using POSBilling.Business.DTOs;
using POSBilling.Business.Helpers;
using POSBilling.Business.Interfaces;
using POSBilling.Common.Enums;
using POSBilling.Data.Context;
using POSBilling.Data.Models;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace POSBilling.Business.Services;

public class SalesmanLedgerService : ISalesmanLedgerService
{
    private readonly POSBillingDbContext _context;

    public SalesmanLedgerService(POSBillingDbContext context)
    {
        _context = context;
    }

    public async Task<SalesmanMonthlyStatementDto> GetMonthlyStatementAsync(int salesmanId, int year, int month)
    {
        var salesman = await _context.Salesmen
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == salesmanId)
            ?? throw new KeyNotFoundException($"Salesman {salesmanId} not found.");

        var periodStart = new DateTime(year, month, 1);
        var periodEnd = periodStart.AddMonths(1);

        var ledgerEntries = await _context.SalesmanLedgerEntries
            .AsNoTracking()
            .Where(e => e.SalesmanId == salesmanId && e.EntryDate >= periodStart && e.EntryDate < periodEnd)
            .OrderByDescending(e => e.EntryDate)
            .ThenByDescending(e => e.Id)
            .ToListAsync();

        var validSales = await _context.Sales
            .AsNoTracking()
            .Include(s => s.SaleItems)
                .ThenInclude(si => si.Product)
            .Where(s => s.SalesmanId == salesmanId &&
                        s.SaleDate >= periodStart &&
                        s.SaleDate < periodEnd &&
                        s.Status != SaleStatus.Cancelled &&
                        s.Status != SaleStatus.Returned)
            .OrderByDescending(s => s.SaleDate)
            .ToListAsync();

        var commissionSummary = CommissionCalculator.Calculate(validSales, salesman.CommissionRate, salesman.CommissionBasis);

        var salesBreakdown = new List<SalesmanSaleCommissionDto>();
        foreach (var sale in validSales)
        {
            var singleComm = CommissionCalculator.Calculate(new[] { sale }, salesman.CommissionRate, salesman.CommissionBasis);
            salesBreakdown.Add(new SalesmanSaleCommissionDto(
                SaleId: sale.Id,
                InvoiceNumber: sale.InvoiceNumber,
                SaleDate: sale.SaleDate,
                UnitsSold: singleComm.UnitsSold,
                SaleTotal: sale.TotalAmount,
                SaleProfit: singleComm.Profit,
                CommissionEarned: singleComm.CommissionAmount
            ));
        }

        decimal totalAdvances = ledgerEntries.Where(e => e.EntryType == SalesmanLedgerType.AdvanceSalary).Sum(e => e.Amount);
        decimal totalFines = ledgerEntries.Where(e => e.EntryType == SalesmanLedgerType.Fine).Sum(e => e.Amount);
        decimal totalBonuses = ledgerEntries.Where(e => e.EntryType == SalesmanLedgerType.Bonus).Sum(e => e.Amount);
        decimal totalPaid = ledgerEntries.Where(e => e.EntryType == SalesmanLedgerType.SalaryPaid).Sum(e => e.Amount);

        decimal netPayable = salesman.MonthlySalary
                           + commissionSummary.CommissionAmount
                           + totalBonuses
                           - totalAdvances
                           - totalFines
                           - totalPaid;

        var entryDtos = ledgerEntries.Select(e => new SalesmanLedgerEntryDto(
            e.Id,
            e.SalesmanId,
            salesman.Name,
            e.EntryDate,
            e.EntryType,
            e.Amount,
            e.Notes,
            e.ExpenseId,
            e.CreatedAt
        )).ToList();

        return new SalesmanMonthlyStatementDto(
            SalesmanId: salesman.Id,
            SalesmanName: salesman.Name,
            Phone: salesman.Phone,
            Year: year,
            Month: month,
            BaseSalary: salesman.MonthlySalary,
            CommissionRate: salesman.CommissionRate,
            CommissionBasis: salesman.CommissionBasis,
            TotalSalesCount: validSales.Count,
            TotalUnitsSold: commissionSummary.UnitsSold,
            TotalSalesRevenue: commissionSummary.NetSaleRevenue,
            TotalSalesProfit: commissionSummary.Profit,
            CommissionEarned: commissionSummary.CommissionAmount,
            TotalAdvances: totalAdvances,
            TotalFines: totalFines,
            TotalBonuses: totalBonuses,
            TotalSalaryPaid: totalPaid,
            NetPayable: netPayable,
            LedgerEntries: entryDtos,
            SalesBreakdown: salesBreakdown
        );
    }

    public async Task<SalesmanLedgerEntryDto> AddEntryAsync(CreateSalesmanLedgerEntryDto dto)
    {
        if (dto.Amount <= 0m)
            throw new InvalidOperationException("Amount must be greater than zero.");

        var salesman = await _context.Salesmen
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == dto.SalesmanId)
            ?? throw new KeyNotFoundException($"Salesman {dto.SalesmanId} not found.");

        var ownsTransaction = _context.Database.CurrentTransaction == null;
        await using var transaction = ownsTransaction ? await _context.Database.BeginTransactionAsync() : null;

        try
        {
            int? linkedExpenseId = null;

            // Fines are salary deductions (not cash paid out), while Advances, Bonuses & SalaryPaid can sync to Expenses
            if (dto.RecordAsExpense && dto.EntryType != SalesmanLedgerType.Fine)
            {
                string typeLabel = dto.EntryType switch
                {
                    SalesmanLedgerType.AdvanceSalary => "Advance Salary",
                    SalesmanLedgerType.Bonus => "Staff Bonus",
                    SalesmanLedgerType.SalaryPaid => "Salary Settlement",
                    _ => "Staff Payment"
                };

                var expense = new Expense
                {
                    Description = $"{typeLabel} — {salesman.Name}",
                    Category = "Salaries",
                    Amount = dto.Amount,
                    ExpenseDate = dto.EntryDate.Date,
                    Notes = string.IsNullOrWhiteSpace(dto.Notes) ? $"Recorded from Salesman Ledger ({typeLabel})" : dto.Notes.Trim(),
                    IsAdjusted = false,
                    CreatedAt = DateTime.Now
                };
                _context.Expenses.Add(expense);
                await _context.SaveChangesAsync();
                linkedExpenseId = expense.Id;
            }

            var entry = new SalesmanLedgerEntry
            {
                SalesmanId = dto.SalesmanId,
                EntryDate = dto.EntryDate,
                EntryType = dto.EntryType,
                Amount = dto.Amount,
                Notes = string.IsNullOrWhiteSpace(dto.Notes) ? null : dto.Notes.Trim(),
                ExpenseId = linkedExpenseId,
                CreatedByUserId = dto.CreatedByUserId,
                CreatedAt = DateTime.Now
            };

            _context.SalesmanLedgerEntries.Add(entry);
            await _context.SaveChangesAsync();

            if (transaction != null)
                await transaction.CommitAsync();

            return new SalesmanLedgerEntryDto(
                entry.Id,
                entry.SalesmanId,
                salesman.Name,
                entry.EntryDate,
                entry.EntryType,
                entry.Amount,
                entry.Notes,
                entry.ExpenseId,
                entry.CreatedAt
            );
        }
        catch
        {
            if (transaction != null)
                await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task DeleteEntryAsync(int entryId)
    {
        var ownsTransaction = _context.Database.CurrentTransaction == null;
        await using var transaction = ownsTransaction ? await _context.Database.BeginTransactionAsync() : null;

        try
        {
            var entry = await _context.SalesmanLedgerEntries
                .FirstOrDefaultAsync(e => e.Id == entryId)
                ?? throw new KeyNotFoundException($"Ledger entry {entryId} not found.");

            int? expenseId = entry.ExpenseId;
            _context.SalesmanLedgerEntries.Remove(entry);
            await _context.SaveChangesAsync();

            if (expenseId.HasValue)
            {
                var linkedExpense = await _context.Expenses.FirstOrDefaultAsync(ex => ex.Id == expenseId.Value);
                if (linkedExpense != null)
                {
                    _context.Expenses.Remove(linkedExpense);
                    await _context.SaveChangesAsync();
                }
            }

            if (transaction != null)
                await transaction.CommitAsync();
        }
        catch
        {
            if (transaction != null)
                await transaction.RollbackAsync();
            throw;
        }
    }

    public byte[] GenerateMonthlyStatementPdf(SalesmanMonthlyStatementDto st, string storeName = "Walk & Wear Mall")
    {
        QuestPDF.Settings.License = LicenseType.Community;
        string monthTitle = new DateTime(st.Year, st.Month, 1).ToString("MMMM yyyy");

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(24);
                page.DefaultTextStyle(x => x.FontSize(9.5f).FontColor("#1E293B"));

                page.Header().Column(col =>
                {
                    col.Item().Row(row =>
                    {
                        row.RelativeItem().Column(c =>
                        {
                            c.Item().Text(storeName).FontSize(16).Bold().FontColor("#1B263B");
                            c.Item().Text($"Salesman Monthly Payroll & Ledger Statement — {monthTitle}").FontSize(10.5f).FontColor("#475569");
                        });
                        row.ConstantItem(180).AlignRight().Column(c =>
                        {
                            c.Item().Text($"Salesman: {st.SalesmanName}").Bold();
                            if (!string.IsNullOrWhiteSpace(st.Phone))
                                c.Item().Text($"Phone: {st.Phone}").FontSize(8.5f).FontColor("#64748B");
                            c.Item().Text($"Generated: {DateTime.Now:yyyy-MM-dd HH:mm}").FontSize(8).FontColor("#64748B");
                        });
                    });
                    col.Item().PaddingTop(6).LineHorizontal(1.5f).LineColor("#1B263B");
                });

                page.Content().PaddingTop(10).Column(col =>
                {
                    // Summary table
                    col.Item().Table(t =>
                    {
                        t.ColumnsDefinition(cols =>
                        {
                            cols.RelativeColumn();
                            cols.RelativeColumn();
                            cols.RelativeColumn();
                            cols.RelativeColumn();
                            cols.RelativeColumn();
                        });

                        void AddKpi(string title, string val, string color)
                        {
                            t.Cell().Border(1).BorderColor("#CBD5E1").Background("#F8FAFC").Padding(6).Column(k =>
                            {
                                k.Item().Text(title).FontSize(8).FontColor("#64748B");
                                k.Item().Text(val).FontSize(10.5f).Bold().FontColor(color);
                            });
                        }

                        AddKpi("Base Salary", $"PKR {st.BaseSalary:N0}", "#1E293B");
                        AddKpi($"Commission ({st.TotalSalesCount} bills)", $"PKR {st.CommissionEarned:N0}", "#0F766E");
                        AddKpi("Advances + Fines", $"-PKR {st.TotalAdvances + st.TotalFines:N0}", "#B91C1C");
                        AddKpi("Already Paid", $"-PKR {st.TotalSalaryPaid:N0}", "#475569");
                        AddKpi("Net Payable", $"PKR {st.NetPayable:N0}", st.NetPayable >= 0 ? "#1D4ED8" : "#B91C1C");
                    });

                    col.Item().PaddingTop(12).Text("Ledger Entries (Advances, Fines, Bonuses & Payments)").Bold().FontSize(11).FontColor("#1B263B");
                    col.Item().PaddingTop(4).Table(t =>
                    {
                        t.ColumnsDefinition(c =>
                        {
                            c.ConstantColumn(80);
                            c.ConstantColumn(105);
                            c.ConstantColumn(90);
                            c.RelativeColumn();
                        });

                        t.Header(h =>
                        {
                            foreach (var hdr in new[] { "Date", "Type", "Amount", "Notes / Reason" })
                                h.Cell().Background("#1B263B").Padding(5).Text(hdr).FontColor("#FFFFFF").Bold().FontSize(8.5f);
                        });

                        if (st.LedgerEntries.Count == 0)
                        {
                            t.Cell().ColumnSpan(4).BorderBottom(1).BorderColor("#E2E8F0").Padding(6).Text("No ledger entries for this month.").FontColor("#64748B");
                        }
                        else
                        {
                            foreach (var e in st.LedgerEntries)
                            {
                                string sign = e.EntryType == SalesmanLedgerType.Bonus ? "+" : "-";
                                string typeStr = e.EntryType switch
                                {
                                    SalesmanLedgerType.AdvanceSalary => "Advance Salary",
                                    SalesmanLedgerType.Fine => "Fine Imposed",
                                    SalesmanLedgerType.Bonus => "Bonus",
                                    SalesmanLedgerType.SalaryPaid => "Salary Paid",
                                    _ => e.EntryType.ToString()
                                };
                                t.Cell().BorderBottom(1).BorderColor("#E2E8F0").Padding(5).Text(e.EntryDate.ToString("yyyy-MM-dd"));
                                t.Cell().BorderBottom(1).BorderColor("#E2E8F0").Padding(5).Text(typeStr);
                                t.Cell().BorderBottom(1).BorderColor("#E2E8F0").Padding(5).Text($"{sign}PKR {e.Amount:N0}");
                                t.Cell().BorderBottom(1).BorderColor("#E2E8F0").Padding(5).Text(e.Notes ?? "—");
                            }
                        }
                    });

                    col.Item().PaddingTop(14).Text($"Sales & Commission Breakdown ({st.TotalSalesCount} Completed Sales)").Bold().FontSize(11).FontColor("#1B263B");
                    col.Item().PaddingTop(4).Table(t =>
                    {
                        t.ColumnsDefinition(c =>
                        {
                            c.RelativeColumn(1.4f);
                            c.ConstantColumn(80);
                            c.ConstantColumn(50);
                            c.ConstantColumn(90);
                            c.ConstantColumn(90);
                        });

                        t.Header(h =>
                        {
                            foreach (var hdr in new[] { "Invoice #", "Date", "Units", "Sale Total", "Commission" })
                                h.Cell().Background("#1B263B").Padding(5).Text(hdr).FontColor("#FFFFFF").Bold().FontSize(8.5f);
                        });

                        if (st.SalesBreakdown.Count == 0)
                        {
                            t.Cell().ColumnSpan(5).BorderBottom(1).BorderColor("#E2E8F0").Padding(6).Text("No sales recorded for this month.").FontColor("#64748B");
                        }
                        else
                        {
                            foreach (var s in st.SalesBreakdown)
                            {
                                t.Cell().BorderBottom(1).BorderColor("#E2E8F0").Padding(5).Text(s.InvoiceNumber);
                                t.Cell().BorderBottom(1).BorderColor("#E2E8F0").Padding(5).Text(s.SaleDate.ToString("yyyy-MM-dd"));
                                t.Cell().BorderBottom(1).BorderColor("#E2E8F0").Padding(5).Text(s.UnitsSold.ToString());
                                t.Cell().BorderBottom(1).BorderColor("#E2E8F0").Padding(5).Text($"PKR {s.SaleTotal:N0}");
                                t.Cell().BorderBottom(1).BorderColor("#E2E8F0").Padding(5).Text($"PKR {s.CommissionEarned:N0}");
                            }
                        }
                    });
                });

                page.Footer().AlignCenter().Text("Walk & Wear Mall POS — Payroll & Ledger Statement").FontSize(8).FontColor("#94A3B8");
            });
        }).GeneratePdf();
    }
}
