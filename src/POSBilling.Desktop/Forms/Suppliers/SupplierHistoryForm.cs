using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using POSBilling.Business.DTOs;
using POSBilling.Business.Interfaces;
using POSBilling.Desktop.Helpers;
using Microsoft.Extensions.DependencyInjection;

namespace POSBilling.Desktop.Forms.Suppliers;

public sealed class SupplierHistoryForm : Form
{
    private readonly IServiceProvider _serviceProvider;

    private Label _lblTotalClearedCount = null!;
    private Label _lblTotalClearedAmount = null!;
    private Label _lblTotalRemainingAmount = null!;
    private TextBox _txtSearch = null!;
    private DataGridView _gridHistory = null!;
    private List<SupplierHistoryDto> _allHistories = new();
    private bool _isLoading = false;

    public SupplierHistoryForm(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;

        InitializeComponent();
    }

    private void InitializeComponent()
    {
        Text = "Walk & Wear Mall — Supplier Clearance History";
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(1180, 720);
        MinimumSize = new Size(1024, 640);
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
        rootTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 74F)); // Row 1: KPI Stats & Filters
        rootTable.RowStyles.Add(new RowStyle(SizeType.Percent, 100F)); // Row 2: DataGrid

        // ── 1. Header Panel ──────────────────────────────────────────
        var header = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 6) };
        var lblTitle = new Label
        {
            Text = "📜 Supplier History & Payment Clearance Audit",
            Font = AppTheme.FontTitle,
            ForeColor = AppTheme.TextPrimary,
            Location = new Point(0, 0),
            AutoSize = true
        };
        var lblSubtitle = new Label
        {
            Text = "Audit trail recording all partial and full payment disbursements, recipient names, and remaining balances.",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            Location = new Point(0, 32),
            AutoSize = true
        };
        header.Controls.Add(lblTitle);
        header.Controls.Add(lblSubtitle);

        // ── 2. KPI Stats & Filter Toolbar ────────────────────────────
        var toolContainer = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 8) };

        _lblTotalClearedCount = new Label();
        var cardCount = BuildStatCard("Clearance Logs", "📜", AppTheme.AccentPrimary, _lblTotalClearedCount);
        cardCount.Location = new Point(0, 0);
        cardCount.Size = new Size(160, 66);

        _lblTotalClearedAmount = new Label();
        var cardCleared = BuildStatCard("Total Cleared Cash", "💳", AppTheme.AccentSuccess, _lblTotalClearedAmount);
        cardCleared.Location = new Point(170, 0);
        cardCleared.Size = new Size(200, 66);

        _lblTotalRemainingAmount = new Label();
        var cardRemaining = BuildStatCard("Remaining Balance", "⏳", AppTheme.AccentWarning, _lblTotalRemainingAmount);
        cardRemaining.Location = new Point(380, 0);
        cardRemaining.Size = new Size(200, 66);

        // Search & Refresh (Right)
        var pnlRight = new FlowLayoutPanel
        {
            Location = new Point(590, 10),
            Height = 56,
            FlowDirection = FlowDirection.LeftToRight,
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            AutoSize = true
        };

        _txtSearch = new TextBox { Width = 250, Font = AppTheme.FontBody };
        var pnlSearch = AppTheme.WrapInputPanel(_txtSearch, "🔍 Search supplier, receiver...");
        pnlSearch.Width = 250;
        _txtSearch.TextChanged += (s, e) => FilterHistory();

        var btnRefresh = new Button { Text = "🔄 Refresh", Width = 95, Height = 40 };
        AppTheme.StyleSecondaryButton(btnRefresh);
        btnRefresh.Click += async (s, e) => await LoadHistoryAsync();

        pnlRight.Controls.Add(pnlSearch);
        pnlRight.Controls.Add(btnRefresh);

        toolContainer.Controls.Add(cardCount);
        toolContainer.Controls.Add(cardCleared);
        toolContainer.Controls.Add(cardRemaining);
        toolContainer.Controls.Add(pnlRight);

        // ── 3. DataGridView ──────────────────────────────────────────
        _gridHistory = new DataGridView
        {
            Dock = DockStyle.Fill,
            BackgroundColor = AppTheme.BackgroundCard,
            BorderStyle = BorderStyle.None,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            AutoGenerateColumns = false,
            ReadOnly = true,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
            RowHeadersVisible = false,
            EnableHeadersVisualStyles = false,
            GridColor = AppTheme.BorderDefault,
            RowTemplate = { Height = 42 },
            ColumnHeadersHeight = 42,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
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

        SetupGridColumns();
        _gridHistory.CellFormatting += GridHistory_CellFormatting;
        _gridHistory.CellContentClick += GridHistory_CellContentClick;

        rootTable.Controls.Add(header, 0, 0);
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

    private void SetupGridColumns()
    {
        _gridHistory.Columns.Clear();

        _gridHistory.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "SupplierName",
            HeaderText = "Supplier Name",
            DataPropertyName = "SupplierName",
            FillWeight = 140
        });

        _gridHistory.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "SupplierOf",
            HeaderText = "Supplier Of",
            DataPropertyName = "SupplierOfDisplay",
            FillWeight = 120
        });

        _gridHistory.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "Phone",
            HeaderText = "Contact / Phone",
            DataPropertyName = "PhoneDisplay",
            FillWeight = 100
        });

        _gridHistory.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "TotalAmount",
            HeaderText = "Total Amount",
            DataPropertyName = "TotalAmountFormatted",
            FillWeight = 110
        });

        _gridHistory.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "ClearedAmount",
            HeaderText = "Cleared Cash",
            DataPropertyName = "ClearedAmountFormatted",
            FillWeight = 110
        });

        _gridHistory.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "TotalPaid",
            HeaderText = "Total Paid",
            DataPropertyName = "TotalPaidAmountFormatted",
            FillWeight = 110
        });

        _gridHistory.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "RemainingAmount",
            HeaderText = "Remaining Balance",
            DataPropertyName = "RemainingAmountFormatted",
            FillWeight = 115
        });

        _gridHistory.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "ReceivedBy",
            HeaderText = "Received By (Recipient)",
            DataPropertyName = "ReceivedByDisplay",
            FillWeight = 120
        });

        _gridHistory.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "ClearedAt",
            HeaderText = "Clearance Date & Time",
            DataPropertyName = "ClearedAtFormatted",
            FillWeight = 120
        });

        _gridHistory.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "Status",
            HeaderText = "Status",
            DataPropertyName = "StatusDisplay",
            FillWeight = 100
        });

        var btnDelete = new DataGridViewButtonColumn
        {
            Name = "DeleteAction",
            HeaderText = "Action",
            Text = "❌ Delete",
            UseColumnTextForButtonValue = true,
            AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
            Width = 90
        };
        _gridHistory.Columns.Add(btnDelete);
    }

    private void GridHistory_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex < 0 || e.RowIndex >= _gridHistory.Rows.Count) return;

        if (e.ColumnIndex == _gridHistory.Columns["ClearedAmount"].Index)
        {
            e.CellStyle!.Font = AppTheme.FontBodyBold;
            e.CellStyle.ForeColor = AppTheme.AccentSuccess;
        }
        else if (e.ColumnIndex == _gridHistory.Columns["RemainingAmount"].Index)
        {
            e.CellStyle!.Font = AppTheme.FontBodyBold;
            e.CellStyle.ForeColor = AppTheme.AccentWarning;
        }
        else if (e.ColumnIndex == _gridHistory.Columns["Status"].Index && e.Value != null)
        {
            string status = e.Value.ToString() ?? "";
            e.CellStyle!.Font = AppTheme.FontBodyBold;
            e.CellStyle.ForeColor = status.Contains("Fully", StringComparison.OrdinalIgnoreCase)
                ? AppTheme.AccentSuccess
                : AppTheme.AccentPrimary;
        }
    }

    public async Task LoadHistoryAsync()
    {
        if (_isLoading) return;
        _isLoading = true;

        try
        {
            using var scope = _serviceProvider.CreateScope();
            var supplierService = scope.ServiceProvider.GetRequiredService<ISupplierService>();
            _allHistories = (await supplierService.GetSupplierHistoryAsync()).ToList();

            if (IsHandleCreated && InvokeRequired)
            {
                Invoke(new Action(FilterHistory));
            }
            else
            {
                FilterHistory();
            }
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Error loading supplier history: {ex.Message}");
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void FilterHistory()
    {
        void Populate()
        {
            var searchText = _txtSearch?.Text?.Trim().ToLower() ?? "";

            var filtered = string.IsNullOrEmpty(searchText)
                ? _allHistories
                : _allHistories.Where(h =>
                    h.SupplierName.ToLower().Contains(searchText) ||
                    (h.SupplierOf?.ToLower().Contains(searchText) ?? false) ||
                    (h.Phone?.ToLower().Contains(searchText) ?? false) ||
                    (h.ReceivedBy?.ToLower().Contains(searchText) ?? false) ||
                    (h.Status?.ToLower().Contains(searchText) ?? false)
                ).ToList();

            var list = filtered.Select(h => new
            {
                h.Id,
                h.SupplierName,
                SupplierOfDisplay = string.IsNullOrWhiteSpace(h.SupplierOf) ? "—" : h.SupplierOf,
                PhoneDisplay = string.IsNullOrWhiteSpace(h.Phone) ? "—" : h.Phone,
                h.TotalAmountFormatted,
                h.ClearedAmountFormatted,
                h.RemainingAmountFormatted,
                h.TotalPaidAmountFormatted,
                h.ClearedAtFormatted,
                ReceivedByDisplay = string.IsNullOrWhiteSpace(h.ReceivedBy) ? "—" : h.ReceivedBy,
                StatusDisplay = string.IsNullOrWhiteSpace(h.Status) ? "Cleared" : h.Status,
                OriginalHistory = h
            }).ToList();

            _gridHistory.DataSource = list;

            decimal totalCleared = _allHistories.Sum(h => h.ClearedAmount);
            decimal totalRemaining = _allHistories.Sum(h => h.RemainingAmount);

            _lblTotalClearedCount.Text = _allHistories.Count.ToString("N0");
            _lblTotalClearedAmount.Text = UIHelper.FormatCurrency(totalCleared);
            _lblTotalRemainingAmount.Text = UIHelper.FormatCurrency(totalRemaining);
            _gridHistory.Refresh();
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

    private async void GridHistory_CellContentClick(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0 || e.ColumnIndex < 0) return;

        var row = _gridHistory.Rows[e.RowIndex];
        if (row?.DataBoundItem == null) return;

        string colName = _gridHistory.Columns[e.ColumnIndex].Name;
        dynamic item = row.DataBoundItem;
        SupplierHistoryDto? history = item?.OriginalHistory as SupplierHistoryDto;
        if (history == null) return;

        if (colName == "DeleteAction")
        {
            if (UIHelper.Confirm($"Are you sure you want to delete this clearance record for supplier '{history.SupplierName}'?"))
            {
                try
                {
                    using var scope = _serviceProvider.CreateScope();
                    var supplierService = scope.ServiceProvider.GetRequiredService<ISupplierService>();
                    await supplierService.DeleteSupplierHistoryAsync(history.Id);
                    UIHelper.ShowSuccess("History record deleted successfully.");
                    await LoadHistoryAsync();
                }
                catch (Exception ex)
                {
                    UIHelper.ShowError($"Delete failed: {ex.Message}");
                }
            }
        }
    }
}
