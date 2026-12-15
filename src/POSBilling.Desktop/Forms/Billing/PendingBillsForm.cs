using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using POSBilling.Business.DTOs;
using POSBilling.Business.Interfaces;
using POSBilling.Common.Enums;
using POSBilling.Desktop.Helpers;
using Microsoft.Extensions.DependencyInjection;

namespace POSBilling.Desktop.Forms.Billing;

public class PendingBillsForm : Form
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ISaleService _saleService;

    private DataGridView _gridPending = null!;
    private TextBox _txtSearch = null!;
    private Label _lblPendingCount = null!;
    private Label _lblPendingAmount = null!;
    private List<SaleDto> _pendingSales = new();
    private bool _isLoading = false;

    public PendingBillsForm(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
        _saleService = serviceProvider.GetRequiredService<ISaleService>();

        InitializeUI();
    }

    private void InitializeUI()
    {
        Text = "Walk & Wear Mall — Pending Bills Management";
        BackColor = AppTheme.BackgroundDark;
        Font = AppTheme.FontBody;
        Size = new Size(1100, 720);
        MinimumSize = new Size(950, 600);

        var rootTable = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = AppTheme.BackgroundDark,
            Padding = new Padding(16),
            Margin = new Padding(0)
        };
        rootTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 55F)); // Row 0: Header
        rootTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 72F)); // Row 1: Filters & Stats
        rootTable.RowStyles.Add(new RowStyle(SizeType.Percent, 100F)); // Row 2: Grid Table

        // 1. Header Panel
        var pnlHeader = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 6) };

        var lblTitle = new Label
        {
            Text = "📋 Pending Bills & Receivables (Pay Later)",
            Font = AppTheme.FontTitle,
            ForeColor = AppTheme.TextPrimary,
            Location = new Point(0, 0),
            AutoSize = true
        };

        var lblSubtitle = new Label
        {
            Text = "Review and settle all outstanding customer invoices and pay-later orders.",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            Location = new Point(0, 32),
            AutoSize = true
        };

        pnlHeader.Controls.Add(lblTitle);
        pnlHeader.Controls.Add(lblSubtitle);

        // 2. Stats & Filter Toolbar
        var toolContainer = new Panel
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 0, 8)
        };

        // Stats Cards (Left)
        _lblPendingCount = new Label();
        var cardCount = BuildStatCard("Pending Invoices", "📋", Color.FromArgb(234, 88, 12), _lblPendingCount);
        cardCount.Location = new Point(0, 0);
        cardCount.Size = new Size(190, 64);

        _lblPendingAmount = new Label();
        var cardAmount = BuildStatCard("Total Outstanding", "₨", AppTheme.AccentDanger, _lblPendingAmount);
        cardAmount.Location = new Point(200, 0);
        cardAmount.Size = new Size(220, 64);

        // Filter / Search (Right)
        var pnlActions = new FlowLayoutPanel
        {
            Location = new Point(430, 10),
            Height = 54,
            FlowDirection = FlowDirection.LeftToRight,
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            AutoSize = true
        };

        _txtSearch = new TextBox { Width = 300, Font = AppTheme.FontBody };
        var pnlSearch = AppTheme.WrapInputPanel(_txtSearch, "🔍 Search invoice, customer or phone...");
        pnlSearch.Width = 300;
        _txtSearch.TextChanged += (s, e) => FilterPending();

        var btnRefresh = new Button { Text = "🔄 Refresh", Height = 40, Width = 110 };
        AppTheme.StyleSecondaryButton(btnRefresh);
        btnRefresh.Click += async (s, e) => await LoadDataAsync();

        pnlActions.Controls.Add(pnlSearch);
        pnlActions.Controls.Add(btnRefresh);

        toolContainer.Controls.Add(cardCount);
        toolContainer.Controls.Add(cardAmount);
        toolContainer.Controls.Add(pnlActions);

        // 3. DataGrid
        _gridPending = new DataGridView
        {
            Dock = DockStyle.Fill,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            ReadOnly = true,
            AutoGenerateColumns = false,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            BackgroundColor = AppTheme.BackgroundCard,
            GridColor = AppTheme.BorderDefault,
            RowTemplate = { Height = 40 },
            ColumnHeadersHeight = 40,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            EnableHeadersVisualStyles = false,
            DefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = AppTheme.BackgroundCard,
                ForeColor = AppTheme.TextPrimary,
                Font = AppTheme.FontBody,
                SelectionBackColor = AppTheme.AccentPrimary,
                SelectionForeColor = AppTheme.TextOnAccent,
                Padding = new Padding(6, 0, 6, 0)
            },
            ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = AppTheme.NavyPrimary,
                ForeColor = AppTheme.SecondaryBackground,
                SelectionBackColor = AppTheme.NavyPrimary,
                SelectionForeColor = AppTheme.SecondaryBackground,
                Font = AppTheme.FontBodyBold,
                Alignment = DataGridViewContentAlignment.MiddleLeft,
                Padding = new Padding(6, 0, 6, 0)
            }
        };

        SetupColumns();
        _gridPending.CellContentClick += GridPending_CellContentClick;
        _gridPending.CellFormatting += GridPending_CellFormatting;

        rootTable.Controls.Add(pnlHeader, 0, 0);
        rootTable.Controls.Add(toolContainer, 0, 1);
        rootTable.Controls.Add(_gridPending, 0, 2);

        Controls.Add(rootTable);
    }

    private static Panel BuildStatCard(string title, string icon, Color accent, Label valLabel)
    {
        var card = new Panel
        {
            BackColor = AppTheme.BackgroundCard,
            Margin = new Padding(0, 0, 10, 0)
        };

        card.Paint += (s, e) =>
        {
            using var accentBrush = new SolidBrush(accent);
            e.Graphics.FillRectangle(accentBrush, 0, 0, 4, card.Height);

            using var borderPen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(borderPen, 0, 0, card.Width - 1, card.Height - 1);
        };

        valLabel.Text = "0";
        valLabel.Font = new Font("Segoe UI", 13f, FontStyle.Bold);
        valLabel.ForeColor = accent;
        valLabel.Location = new Point(12, 10);
        valLabel.AutoSize = true;

        var lblTitle = new Label
        {
            Text = $"{icon}  {title}",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            Location = new Point(12, 38),
            AutoSize = true
        };

        card.Controls.Add(valLabel);
        card.Controls.Add(lblTitle);
        return card;
    }

    private void SetupColumns()
    {
        _gridPending.Columns.Clear();

        _gridPending.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "InvoiceNumber",
            HeaderText = "Invoice #",
            DataPropertyName = "InvoiceNumber",
            FillWeight = 115
        });

        _gridPending.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "CustomerName",
            HeaderText = "Customer Name",
            DataPropertyName = "CustomerName",
            FillWeight = 120
        });

        _gridPending.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "CustomerPhone",
            HeaderText = "Phone / Contact",
            DataPropertyName = "CustomerPhone",
            FillWeight = 105
        });

        _gridPending.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "SaleDate",
            HeaderText = "Date & Time",
            DataPropertyName = "SaleDateFormatted",
            FillWeight = 115
        });

        _gridPending.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "TotalBill",
            HeaderText = "Total Bill",
            DataPropertyName = "TotalBillFormatted",
            FillWeight = 95
        });

        _gridPending.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "PaidAmount",
            HeaderText = "Paid So Far",
            DataPropertyName = "PaidAmountFormatted",
            FillWeight = 95
        });

        _gridPending.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "PendingAmount",
            HeaderText = "Remaining Pending",
            DataPropertyName = "PendingAmountFormatted",
            FillWeight = 115
        });

        _gridPending.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "SalesmanName",
            HeaderText = "Salesman",
            DataPropertyName = "SalesmanName",
            FillWeight = 90
        });

        var colSettle = new DataGridViewButtonColumn
        {
            Name = "ColSettle",
            HeaderText = "Action",
            Text = "💳 Settle / Pay",
            UseColumnTextForButtonValue = true,
            AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
            Width = 130
        };
        _gridPending.Columns.Add(colSettle);

        var colReceipt = new DataGridViewButtonColumn
        {
            Name = "ColReceipt",
            HeaderText = "Receipt",
            Text = "🖨️ Receipt",
            UseColumnTextForButtonValue = true,
            AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
            Width = 95
        };
        _gridPending.Columns.Add(colReceipt);

        var colCancel = new DataGridViewButtonColumn
        {
            Name = "ColCancel",
            HeaderText = "Cancel",
            Text = "❌ Cancel",
            UseColumnTextForButtonValue = true,
            AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
            Width = 85
        };
        _gridPending.Columns.Add(colCancel);
    }

    private void GridPending_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex < 0 || e.RowIndex >= _gridPending.Rows.Count) return;
        
        if (e.ColumnIndex == _gridPending.Columns["PendingAmount"].Index)
        {
            e.CellStyle!.Font = AppTheme.FontBodyBold;
            e.CellStyle.ForeColor = AppTheme.AccentDanger;
            e.CellStyle.SelectionForeColor = Color.Pink;
        }
        else if (e.ColumnIndex == _gridPending.Columns["PaidAmount"].Index)
        {
            e.CellStyle!.ForeColor = AppTheme.AccentSuccess;
        }
    }

    public async Task LoadDataAsync()
    {
        if (_isLoading) return;
        _isLoading = true;
        try
        {
            _pendingSales = (await _saleService.GetPendingSalesAsync()).ToList();

            if (IsHandleCreated && InvokeRequired)
            {
                Invoke(new Action(FilterPending));
            }
            else
            {
                FilterPending();
            }
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Failed to load pending bills: {ex.Message}");
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void FilterPending()
    {
        if (_gridPending == null || _pendingSales == null) return;

        void Populate()
        {
            var text = _txtSearch?.Text?.Trim() ?? "";
            if (text == "Search...") text = "";
            var query = text.ToLower();

            var filtered = _pendingSales.Where(s =>
                string.IsNullOrEmpty(query) ||
                (s.InvoiceNumber != null && s.InvoiceNumber.ToLower().Contains(query)) ||
                (s.CustomerName != null && s.CustomerName.ToLower().Contains(query)) ||
                (s.CustomerPhone != null && s.CustomerPhone.ToLower().Contains(query))
            ).Select(s =>
            {
                decimal remaining = Math.Max(0, s.TotalAmount - s.PaidAmount);
                return new
                {
                    s.Id,
                    s.InvoiceNumber,
                    CustomerName = string.IsNullOrWhiteSpace(s.CustomerName) ? "Walk-in Customer" : s.CustomerName,
                    CustomerPhone = string.IsNullOrWhiteSpace(s.CustomerPhone) ? "—" : s.CustomerPhone,
                    SaleDateFormatted = s.SaleDate.ToString("yyyy-MM-dd HH:mm"),
                    TotalBillFormatted = UIHelper.FormatCurrency(s.TotalAmount),
                    PaidAmountFormatted = UIHelper.FormatCurrency(s.PaidAmount),
                    PendingAmountFormatted = UIHelper.FormatCurrency(remaining),
                    SalesmanName = string.IsNullOrWhiteSpace(s.SalesmanName) ? "—" : s.SalesmanName
                };
            }).ToList();

            _gridPending.DataSource = null;
            _gridPending.DataSource = filtered;

            decimal totalOutstanding = _pendingSales.Sum(s => Math.Max(0, s.TotalAmount - s.PaidAmount));
            _lblPendingCount.Text = _pendingSales.Count.ToString("N0");
            _lblPendingAmount.Text = UIHelper.FormatCurrency(totalOutstanding);
            _gridPending.Refresh();
        }

        if (InvokeRequired)
        {
            Invoke(new Action(Populate));
        }
        else
        {
            Populate();
        }
    }

    private async void GridPending_CellContentClick(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0 || e.RowIndex >= _gridPending.Rows.Count) return;

        var row = _gridPending.Rows[e.RowIndex];
        dynamic item = row.DataBoundItem;
        int saleId = item.Id;
        string invNum = item.InvoiceNumber;

        var sale = _pendingSales.FirstOrDefault(s => s.Id == saleId);
        if (sale == null) return;

        var colName = _gridPending.Columns[e.ColumnIndex].Name;

        if (colName == "ColSettle")
        {
            decimal remaining = Math.Max(0, sale.TotalAmount - sale.PaidAmount);
            using var settleModal = new SettlePaymentDialog(invNum, sale.CustomerName ?? "Walk-in Customer", sale.TotalAmount, sale.PaidAmount, remaining);
            if (settleModal.ShowDialog(this) == DialogResult.OK)
            {
                var method = settleModal.SelectedPaymentMethod;
                var amount = settleModal.SettleAmount;
                try
                {
                    await _saleService.SettlePendingSaleAsync(saleId, method, amount);
                    if (amount >= remaining)
                    {
                        UIHelper.ShowSuccess($"Invoice #{invNum} has been fully settled via {method}!");
                    }
                    else
                    {
                        decimal newRemaining = remaining - amount;
                        UIHelper.ShowSuccess($"Partial payment of {UIHelper.FormatCurrency(amount)} recorded for Invoice #{invNum}!\nRemaining pending balance: {UIHelper.FormatCurrency(newRemaining)}");
                    }
                    await LoadDataAsync();
                }
                catch (Exception ex)
                {
                    UIHelper.ShowError($"Failed to settle invoice: {ex.Message}");
                }
            }
        }
        else if (colName == "ColReceipt")
        {
            try
            {
                var settings = _serviceProvider.GetRequiredService<POSBilling.Data.Context.POSBillingDbContext>().Settings.ToDictionary(s => s.Key, s => s.Value);
                var receiptConfig = POSBilling.Business.DTOs.ReceiptCustomizationDto.FromDictionary(settings);
                var printer = new ReceiptPrinter(
                    sale,
                    settings.GetValueOrDefault("BusinessName", "Walk & Wear Mall") ?? "Walk & Wear Mall",
                    settings.GetValueOrDefault("BusinessPhone", "") ?? "",
                    settings.GetValueOrDefault("BusinessAddress", "") ?? "",
                    receiptConfig.HeaderNote,
                    receiptConfig.FooterNote,
                    settings.GetValueOrDefault("Currency", "PKR") ?? "PKR",
                    settings.GetValueOrDefault("BusinessLogo", "") ?? "",
                    receiptConfig
                );

                printer.Print(preview: true, printerName: null);
            }
            catch (Exception ex)
            {
                UIHelper.ShowError($"Failed to generate receipt preview: {ex.Message}");
            }
        }
        else if (colName == "ColCancel")
        {
            if (UIHelper.Confirm($"Are you sure you want to cancel pending invoice #{invNum}? Items will be returned to inventory."))
            {
                try
                {
                    await _saleService.CancelSaleAsync(saleId);
                    UIHelper.ShowSuccess($"Invoice #{invNum} has been cancelled.");
                    await LoadDataAsync();
                }
                catch (Exception ex)
                {
                    UIHelper.ShowError($"Failed to cancel invoice: {ex.Message}");
                }
            }
        }
    }
}

