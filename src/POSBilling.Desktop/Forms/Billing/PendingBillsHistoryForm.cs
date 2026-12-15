using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Extensions.DependencyInjection;
using POSBilling.Business.DTOs;
using POSBilling.Business.Interfaces;
using POSBilling.Desktop.Helpers;

namespace POSBilling.Desktop.Forms.Billing;

public sealed class PendingBillsHistoryForm : Form
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ISaleService _saleService;

    // Stat metric labels
    private Label _lblTotalBills = null!;
    private Label _lblTotalPaid = null!;
    private Label _lblTotalPending = null!;
    private Label _lblActivePendingCount = null!;

    // Filter controls
    private TextBox _txtSearch = null!;
    private ComboBox _cmbStatus = null!;
    private Button _btnRefresh = null!;

    // Grid & Data
    private DataGridView _gridHistory = null!;
    private List<PendingBillHistoryDto> _allHistory = new();
    private bool _isLoading = false;

    public PendingBillsHistoryForm(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
        _saleService = serviceProvider.GetRequiredService<ISaleService>();

        InitializeComponent();
    }

    private void InitializeComponent()
    {
        Text = "Walk & Wear Mall — Pending Bills History";
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(1200, 740);
        MinimumSize = new Size(1050, 640);
        BackColor = AppTheme.BackgroundDark;
        ForeColor = AppTheme.TextPrimary;
        Font = AppTheme.FontBody;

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
        rootTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 76F)); // Row 1: KPI Stats & Filters
        rootTable.RowStyles.Add(new RowStyle(SizeType.Percent, 100F)); // Row 2: DataGrid

        // ── 1. Header ──────────────────────────────────────────────────────────
        var pnlHeader = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 4) };
        var lblTitle = new Label
        {
            Text = "📜 Pending Bills & Payment Clearance History",
            Font = AppTheme.FontTitle,
            ForeColor = AppTheme.TextPrimary,
            Location = new Point(0, 0),
            AutoSize = true
        };
        var lblSubtitle = new Label
        {
            Text = "Complete chronological audit of all deferred invoices, partial payments collected, remaining pending dues, and payment transaction logs.",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            Location = new Point(0, 32),
            AutoSize = true
        };
        pnlHeader.Controls.Add(lblTitle);
        pnlHeader.Controls.Add(lblSubtitle);

        // ── 2. KPI Cards & Search Toolbar ──────────────────────────────────────
        var toolContainer = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 8) };

        var pnlCards = new FlowLayoutPanel
        {
            Location = new Point(0, 0),
            Height = 72,
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = Color.Transparent
        };

        _lblTotalBills = new Label();
        var cardTotal = BuildStatCard("History Bills", "📋", AppTheme.AccentPrimary, _lblTotalBills);
        cardTotal.Size = new Size(150, 68);

        _lblTotalPaid = new Label();
        var cardPaid = BuildStatCard("Total Paid", "💳", AppTheme.AccentSuccess, _lblTotalPaid);
        cardPaid.Size = new Size(175, 68);

        _lblTotalPending = new Label();
        var cardPending = BuildStatCard("Remaining Due", "⏳", AppTheme.AccentDanger, _lblTotalPending);
        cardPending.Size = new Size(175, 68);

        _lblActivePendingCount = new Label();
        var cardActive = BuildStatCard("Active Pending", "⌛", AppTheme.AccentWarning, _lblActivePendingCount);
        cardActive.Size = new Size(155, 68);

        pnlCards.Controls.Add(cardTotal);
        pnlCards.Controls.Add(cardPaid);
        pnlCards.Controls.Add(cardPending);
        pnlCards.Controls.Add(cardActive);

        // Filters Right Panel
        var pnlFilters = new FlowLayoutPanel
        {
            Height = 48,
            Width = 430,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = Color.Transparent
        };

        _txtSearch = new TextBox
        {
            PlaceholderText = "🔍 Search invoice #, customer...",
            Width = 175,
            Height = 32,
            Font = AppTheme.FontBody,
            BackColor = AppTheme.BackgroundCard,
            ForeColor = AppTheme.TextPrimary,
            BorderStyle = BorderStyle.FixedSingle,
            Margin = new Padding(0, 0, 8, 0)
        };
        _txtSearch.TextChanged += (s, e) => FilterData();

        _cmbStatus = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = 135,
            Height = 32,
            Font = AppTheme.FontSmall,
            BackColor = AppTheme.BackgroundCard,
            ForeColor = AppTheme.TextPrimary,
            FlatStyle = FlatStyle.Flat,
            Margin = new Padding(0, 0, 8, 0)
        };
        _cmbStatus.Items.AddRange(new object[] { "All Statuses", "⏳ Active Pending", "● Partially Paid", "✓ Fully Settled" });
        _cmbStatus.SelectedIndex = 0;
        _cmbStatus.SelectedIndexChanged += (s, e) => FilterData();

        _btnRefresh = new Button
        {
            Text = "🔄 Refresh",
            Width = 90,
            Height = 32,
            Font = AppTheme.FontSmall,
            Cursor = Cursors.Hand,
            Margin = new Padding(0)
        };
        AppTheme.StyleSecondaryButton(_btnRefresh);
        _btnRefresh.Click += async (s, e) => await LoadDataAsync();

        pnlFilters.Controls.Add(_txtSearch);
        pnlFilters.Controls.Add(_cmbStatus);
        pnlFilters.Controls.Add(_btnRefresh);

        toolContainer.Controls.Add(pnlCards);
        toolContainer.Controls.Add(pnlFilters);

        toolContainer.Layout += (s, e) =>
        {
            pnlFilters.Location = new Point(Math.Max(pnlCards.Right + 10, toolContainer.Width - pnlFilters.Width), 16);
        };

        // ── 3. DataGridView ───────────────────────────────────────────────────
        _gridHistory = new DataGridView
        {
            Dock = DockStyle.Fill,
            AutoGenerateColumns = false,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            ReadOnly = true,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
            BackgroundColor = AppTheme.BackgroundPanel,
            BorderStyle = BorderStyle.None,
            CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
            GridColor = AppTheme.BorderDefault,
            RowHeadersVisible = false,
            RowTemplate = { Height = 42 },
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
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
        _gridHistory.CellContentClick += GridHistory_CellContentClick;
        _gridHistory.CellFormatting += GridHistory_CellFormatting;

        rootTable.Controls.Add(pnlHeader, 0, 0);
        rootTable.Controls.Add(toolContainer, 0, 1);
        rootTable.Controls.Add(_gridHistory, 0, 2);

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
        valLabel.Font = new Font("Segoe UI", 12f, FontStyle.Bold);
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
        _gridHistory.Columns.Clear();

        _gridHistory.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "InvoiceNumber",
            HeaderText = "Invoice #",
            DataPropertyName = "InvoiceNumber",
            FillWeight = 110
        });

        _gridHistory.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "CustomerName",
            HeaderText = "Customer Name",
            DataPropertyName = "CustomerName",
            FillWeight = 120
        });

        _gridHistory.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "CustomerPhone",
            HeaderText = "Contact #",
            DataPropertyName = "CustomerPhone",
            FillWeight = 100
        });

        _gridHistory.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "SaleDate",
            HeaderText = "Date & Time",
            DataPropertyName = "FormattedSaleDate",
            FillWeight = 115
        });

        _gridHistory.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "SalesmanName",
            HeaderText = "Salesman",
            DataPropertyName = "SalesmanName",
            FillWeight = 85
        });

        _gridHistory.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "TotalBill",
            HeaderText = "Total Bill",
            DataPropertyName = "FormattedTotal",
            FillWeight = 95
        });

        _gridHistory.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "PaidAmount",
            HeaderText = "Paid So Far",
            DataPropertyName = "FormattedPaid",
            FillWeight = 95
        });

        _gridHistory.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "PendingAmount",
            HeaderText = "Remaining Pending",
            DataPropertyName = "FormattedPending",
            FillWeight = 110
        });

        _gridHistory.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "StatusBadge",
            HeaderText = "Status",
            DataPropertyName = "StatusBadge",
            FillWeight = 100
        });

        var colLogs = new DataGridViewButtonColumn
        {
            Name = "ColLogs",
            HeaderText = "Audit Logs",
            Text = "📜 Logs",
            UseColumnTextForButtonValue = true,
            AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
            Width = 95
        };
        _gridHistory.Columns.Add(colLogs);

        var colDelete = new DataGridViewButtonColumn
        {
            Name = "ColDelete",
            HeaderText = "Delete",
            Text = "🗑️ Delete",
            UseColumnTextForButtonValue = true,
            AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
            Width = 95
        };
        _gridHistory.Columns.Add(colDelete);
    }

    public async Task LoadDataAsync()
    {
        if (_isLoading) return;
        _isLoading = true;

        try
        {
            _btnRefresh.Enabled = false;
            _btnRefresh.Text = "⌛ Loading...";

            var list = await _saleService.GetPendingSalesHistoryAsync();
            _allHistory = list.ToList();

            FilterData();
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Failed to load pending bills history: {ex.Message}");
        }
        finally
        {
            _isLoading = false;
            _btnRefresh.Enabled = true;
            _btnRefresh.Text = "🔄 Refresh";
        }
    }

    private void FilterData()
    {
        var query = _allHistory.AsEnumerable();

        var search = _txtSearch.Text.Trim();
        if (!string.IsNullOrEmpty(search))
        {
            query = query.Where(h =>
                h.InvoiceNumber.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                (h.CustomerName != null && h.CustomerName.Contains(search, StringComparison.OrdinalIgnoreCase)) ||
                (h.CustomerPhone != null && h.CustomerPhone.Contains(search, StringComparison.OrdinalIgnoreCase)) ||
                (h.SalesmanName != null && h.SalesmanName.Contains(search, StringComparison.OrdinalIgnoreCase)));
        }

        var statusChoice = _cmbStatus.SelectedItem?.ToString();
        if (statusChoice == "⏳ Active Pending")
        {
            query = query.Where(h => h.PendingAmount > 0 && h.PaidAmount == 0);
        }
        else if (statusChoice == "● Partially Paid")
        {
            query = query.Where(h => h.PendingAmount > 0 && h.PaidAmount > 0);
        }
        else if (statusChoice == "✓ Fully Settled")
        {
            query = query.Where(h => h.PendingAmount <= 0);
        }

        var filtered = query.ToList();
        _gridHistory.DataSource = filtered;

        // Update KPI Stats
        decimal totalPaid = _allHistory.Sum(h => h.PaidAmount);
        decimal totalPending = _allHistory.Sum(h => h.PendingAmount);
        int activeCount = _allHistory.Count(h => h.PendingAmount > 0);

        _lblTotalBills.Text = _allHistory.Count.ToString();
        _lblTotalPaid.Text = UIHelper.FormatCurrency(totalPaid);
        _lblTotalPending.Text = UIHelper.FormatCurrency(totalPending);
        _lblActivePendingCount.Text = activeCount.ToString();
    }

    private void GridHistory_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex < 0 || e.RowIndex >= _gridHistory.Rows.Count) return;

        var colName = _gridHistory.Columns[e.ColumnIndex].Name;
        var row = _gridHistory.Rows[e.RowIndex];
        if (row.DataBoundItem is not PendingBillHistoryDto item) return;

        if (colName == "PaidAmount")
        {
            e.CellStyle!.ForeColor = AppTheme.AccentSuccess;
            e.CellStyle.Font = new Font(AppTheme.FontBody, FontStyle.Bold);
        }
        else if (colName == "PendingAmount")
        {
            if (item.PendingAmount > 0)
            {
                e.CellStyle!.ForeColor = AppTheme.AccentDanger;
                e.CellStyle.Font = new Font(AppTheme.FontBody, FontStyle.Bold);
            }
            else
            {
                e.CellStyle!.ForeColor = Color.FromArgb(16, 185, 129); // Muted success green
            }
        }
        else if (colName == "StatusBadge")
        {
            if (item.PendingAmount <= 0)
            {
                e.CellStyle!.ForeColor = AppTheme.AccentSuccess;
                e.CellStyle.Font = new Font(AppTheme.FontSmall, FontStyle.Bold);
            }
            else if (item.PaidAmount > 0)
            {
                e.CellStyle!.ForeColor = Color.FromArgb(245, 158, 11); // Amber
                e.CellStyle.Font = new Font(AppTheme.FontSmall, FontStyle.Bold);
            }
            else
            {
                e.CellStyle!.ForeColor = AppTheme.AccentDanger;
                e.CellStyle.Font = new Font(AppTheme.FontSmall, FontStyle.Bold);
            }
        }
        else if (colName == "ColDelete")
        {
            if (item.PendingAmount <= 0)
            {
                e.CellStyle!.ForeColor = AppTheme.AccentDanger;
            }
            else
            {
                e.CellStyle!.ForeColor = AppTheme.TextSecondary;
            }
        }
    }

    private async void GridHistory_CellContentClick(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0 || e.RowIndex >= _gridHistory.Rows.Count) return;

        var row = _gridHistory.Rows[e.RowIndex];
        if (row.DataBoundItem is not PendingBillHistoryDto item) return;

        var colName = _gridHistory.Columns[e.ColumnIndex].Name;

        if (colName == "ColLogs")
        {
            ShowPaymentAuditLogs(item);
        }
        else if (colName == "ColDelete")
        {
            if (item.PendingAmount > 0)
            {
                UIHelper.ShowWarning($"Cannot remove Invoice #{item.InvoiceNumber}.\n\nThere is still an outstanding pending balance of {item.FormattedPending}.\n\nOnly fully settled bills (PKR 0 remaining balance) can be cleared from pending history.");
                return;
            }

            var confirm = MessageBox.Show(
                $"Remove cleared Invoice #{item.InvoiceNumber} from Pending Bills History?\n\nCustomer: {item.CustomerName}\nTotal Bill: {item.FormattedTotal}\n\nNote: This will safely clear the bill from Pending History while keeping all sales and payment records completely intact in Sales History & Reports.",
                "Clear from Pending History",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (confirm == DialogResult.Yes)
            {
                try
                {
                    bool dismissed = await _saleService.DismissPendingBillFromHistoryAsync(item.SaleId);
                    if (dismissed)
                    {
                        UIHelper.ShowSuccess($"Invoice #{item.InvoiceNumber} cleared from Pending History.");
                        await LoadDataAsync();
                    }
                    else
                    {
                        UIHelper.ShowError("Could not update the record. It may not exist.");
                    }
                }
                catch (Exception ex)
                {
                    UIHelper.ShowError($"Failed to clear bill from history: {ex.Message}");
                }
            }
        }
    }

    private void ShowPaymentAuditLogs(PendingBillHistoryDto item)
    {
        using var dlg = new PaymentAuditModal(item);
        dlg.ShowDialog(this);
    }

    // ── Payment Audit Modal ───────────────────────────────────────────────────
    private sealed class PaymentAuditModal : Form
    {
        public PaymentAuditModal(PendingBillHistoryDto bill)
        {
            Text = $"Payment Audit Logs — Inv #{bill.InvoiceNumber}";
            Size = new Size(580, 520);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            BackColor = AppTheme.BackgroundDark;
            ForeColor = AppTheme.TextPrimary;
            Font = AppTheme.FontBody;

            var pnl = new Panel { Dock = DockStyle.Fill, Padding = new Padding(20) };

            var lblHeader = new Label
            {
                Text = $"📜 Payment Breakdown & History for #{bill.InvoiceNumber}",
                Font = AppTheme.FontTitle,
                ForeColor = AppTheme.TextPrimary,
                Location = new Point(20, 16),
                AutoSize = true
            };

            var lblCustomer = new Label
            {
                Text = $"Customer: {bill.CustomerName}  •  Contact: {bill.CustomerPhone}  •  Salesman: {bill.SalesmanName}",
                Font = AppTheme.FontSmall,
                ForeColor = AppTheme.TextSecondary,
                Location = new Point(20, 48),
                AutoSize = true
            };

            // Financial Summary Card
            var summaryCard = new Panel
            {
                Location = new Point(20, 74),
                Size = new Size(520, 64),
                BackColor = AppTheme.BackgroundCard
            };
            summaryCard.Paint += (s, e) =>
            {
                using var pen = new Pen(AppTheme.BorderDefault, 1f);
                e.Graphics.DrawRectangle(pen, 0, 0, summaryCard.Width - 1, summaryCard.Height - 1);
            };

            var tableSummary = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 3,
                RowCount = 1,
                Padding = new Padding(12, 6, 12, 6)
            };
            tableSummary.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.3f));
            tableSummary.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.3f));
            tableSummary.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.4f));

            tableSummary.Controls.Add(BuildMiniCard("Total Bill", bill.FormattedTotal, AppTheme.TextPrimary), 0, 0);
            tableSummary.Controls.Add(BuildMiniCard("Total Paid", bill.FormattedPaid, AppTheme.AccentSuccess), 1, 0);
            tableSummary.Controls.Add(BuildMiniCard("Remaining Due", bill.FormattedPending, bill.PendingAmount > 0 ? AppTheme.AccentDanger : AppTheme.AccentSuccess), 2, 0);
            summaryCard.Controls.Add(tableSummary);

            // Audit List / Grid
            var lblLogsTitle = new Label
            {
                Text = "Payment Transactions Log:",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = AppTheme.TextPrimary,
                Location = new Point(20, 150),
                AutoSize = true
            };

            var gridLogs = new DataGridView
            {
                Location = new Point(20, 175),
                Size = new Size(520, 200),
                AutoGenerateColumns = false,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                ReadOnly = true,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                RowHeadersVisible = false,
                BackgroundColor = AppTheme.BackgroundPanel,
                BorderStyle = BorderStyle.FixedSingle,
                GridColor = AppTheme.BorderDefault,
                RowTemplate = { Height = 32 },
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                EnableHeadersVisualStyles = false,
                DefaultCellStyle = new DataGridViewCellStyle
                {
                    BackColor = AppTheme.BackgroundCard,
                    ForeColor = AppTheme.TextPrimary,
                    Font = AppTheme.FontSmall,
                    SelectionBackColor = AppTheme.AccentPrimary,
                    SelectionForeColor = AppTheme.TextOnAccent
                },
                ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
                {
                    BackColor = AppTheme.NavyPrimary,
                    ForeColor = AppTheme.SecondaryBackground,
                SelectionBackColor = AppTheme.NavyPrimary,
                SelectionForeColor = AppTheme.SecondaryBackground,
                    Font = new Font("Segoe UI", 8.5f, FontStyle.Bold)
                }
            };

            gridLogs.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "#", DataPropertyName = "Index", FillWeight = 25 });
            gridLogs.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Date & Time", DataPropertyName = "DateFormatted", FillWeight = 85 });
            gridLogs.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Amount Paid", DataPropertyName = "AmountFormatted", FillWeight = 65 });
            gridLogs.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Method", DataPropertyName = "Method", FillWeight = 55 });
            gridLogs.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Note / Ref", DataPropertyName = "Reference", FillWeight = 110 });

            var logRows = new List<object>();
            int idx = 1;
            if (bill.Payments.Any())
            {
                foreach (var p in bill.Payments)
                {
                    logRows.Add(new
                    {
                        Index = idx++,
                        DateFormatted = p.PaidAt.ToString("yyyy-MM-dd hh:mm tt"),
                        AmountFormatted = $"PKR {p.Amount:N0}",
                        Method = p.Method.ToString(),
                        Reference = string.IsNullOrWhiteSpace(p.Reference) ? "-" : p.Reference
                    });
                }
            }
            else if (bill.PaidAmount > 0)
            {
                logRows.Add(new
                {
                    Index = idx++,
                    DateFormatted = bill.FormattedSaleDate,
                    AmountFormatted = bill.FormattedPaid,
                    Method = bill.PaymentMethod.ToString(),
                    Reference = "Initial payment at sale creation"
                });
            }
            else
            {
                logRows.Add(new
                {
                    Index = 1,
                    DateFormatted = bill.FormattedSaleDate,
                    AmountFormatted = "PKR 0",
                    Method = "PayLater",
                    Reference = "Bill created on credit / pending"
                });
            }

            gridLogs.DataSource = logRows;

            // Notes area
            var lblNotes = new Label
            {
                Text = string.IsNullOrWhiteSpace(bill.Notes) ? "" : $"Audit Trail Notes: {bill.Notes}",
                Font = new Font("Segoe UI", 8f, FontStyle.Italic),
                ForeColor = AppTheme.TextSecondary,
                Location = new Point(20, 385),
                Size = new Size(520, 35)
            };

            var btnClose = new Button
            {
                Text = "Close",
                Width = 110,
                Height = 36,
                Location = new Point(430, 428),
                Cursor = Cursors.Hand
            };
            AppTheme.StyleSecondaryButton(btnClose);
            btnClose.Click += (s, e) => Close();

            pnl.Controls.AddRange(new Control[]
            {
                lblHeader, lblCustomer, summaryCard,
                lblLogsTitle, gridLogs, lblNotes, btnClose
            });

            Controls.Add(pnl);
        }

        private static Panel BuildMiniCard(string label, string val, Color valColor)
        {
            var pnl = new Panel { Dock = DockStyle.Fill };
            var lblT = new Label { Text = label, Font = AppTheme.FontSmall, ForeColor = AppTheme.TextSecondary, Location = new Point(0, 4), AutoSize = true };
            var lblV = new Label { Text = val, Font = new Font("Segoe UI", 11f, FontStyle.Bold), ForeColor = valColor, Location = new Point(0, 24), AutoSize = true };
            pnl.Controls.Add(lblT);
            pnl.Controls.Add(lblV);
            return pnl;
        }
    }
}
