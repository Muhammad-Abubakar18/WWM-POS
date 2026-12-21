using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Extensions.DependencyInjection;
using POSBilling.Business.DTOs;
using POSBilling.Business.Interfaces;
using POSBilling.Common.Enums;
using POSBilling.Desktop.Forms.Billing;
using POSBilling.Desktop.Helpers;

namespace POSBilling.Desktop.Forms.Sales;

public sealed class SalesHistoryForm : Form
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ISaleService _saleService;

    // Controls
    private DataGridView _grid = null!;
    private DateTimePicker _dtFrom = null!;
    private DateTimePicker _dtTo = null!;
    private ComboBox _cmbPeriod = null!;
    private ComboBox _cmbStatus = null!;
    private ComboBox _cmbPayment = null!;
    private TextBox _txtSearch = null!;
    private Label _lblTotalCount = null!;
    private Label _lblCountTitle = null!;
    private Label _lblTotalRevenue = null!;
    private Label _lblRevenueTitle = null!;
    private Label _lblTodayPendingReceived = null!;
    private Label _lblPendingCardTitle = null!;

    // State
    private List<SaleDto> _allSales = new();
    private bool _isLoading = false;
    private bool _isUpdatingDates = false;

    public SalesHistoryForm(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
        _saleService = serviceProvider.GetRequiredService<ISaleService>();

        InitializeComponent();
    }

    private void InitializeComponent()
    {
        _isUpdatingDates = true;

        Text = "Walk & Wear Mall — Sales History";
        Dock = DockStyle.Fill;
        BackColor = AppTheme.BackgroundDark;
        ForeColor = AppTheme.TextPrimary;
        Font = AppTheme.FontBody;

        var rootTable = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 5,
            BackColor = AppTheme.BackgroundDark,
            Padding = new Padding(16),
            Margin = new Padding(0)
        };
        rootTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 50F)); // Row 0: Header
        rootTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 72F)); // Row 1: Stats Cards (3 cards, full width)
        rootTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 46F)); // Row 2: Filter Toolbar (full width)
        rootTable.RowStyles.Add(new RowStyle(SizeType.Percent, 100F)); // Row 3: Grid Table
        rootTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 54F)); // Row 4: Action Buttons

        // 1. Header Panel
        var headerPanel = new Panel
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 0, 4)
        };

        var lblTitle = new Label
        {
            Text = "🧾 Sales History & Invoicing",
            Font = AppTheme.FontTitle,
            ForeColor = AppTheme.TextPrimary,
            Location = new Point(0, 0),
            AutoSize = true
        };

        var lblSubtitle = new Label
        {
            Text = "Review, search, reprint receipts, or process returns for all sales transactions.",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            Location = new Point(0, 26),
            AutoSize = true
        };

        headerPanel.Controls.Add(lblTitle);
        headerPanel.Controls.Add(lblSubtitle);

        // 2. Stats Cards Panel (3 equal columns across full width)
        var kpiPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            Margin = new Padding(0, 0, 0, 6),
            BackColor = Color.Transparent
        };
        kpiPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33F)); // Card 1: Total Orders
        kpiPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33F)); // Card 2: Total Revenue
        kpiPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.34F)); // Card 3: Recovered Credit Payments

        _lblTotalCount = new Label();
        var cardCount = BuildStatCard("Total Invoices", "🧾", AppTheme.AccentPrimary, _lblTotalCount, out _lblCountTitle);

        _lblTotalRevenue = new Label();
        var cardRevenue = BuildStatCard("Total Sales Revenue", "₨", AppTheme.AccentSuccess, _lblTotalRevenue, out _lblRevenueTitle);

        _lblTodayPendingReceived = new Label();
        var cardPendingReceived = BuildStatCard("Recovered Credit Payments", "💰", Color.FromArgb(20, 184, 166), _lblTodayPendingReceived, out _lblPendingCardTitle);

        kpiPanel.Controls.Add(cardCount, 0, 0);
        kpiPanel.Controls.Add(cardRevenue, 1, 0);
        kpiPanel.Controls.Add(cardPendingReceived, 2, 0);

        // 3. Filter Toolbar Panel (Dedicated full width row)
        var filterPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.BackgroundCard,
            Padding = new Padding(8, 6, 8, 6),
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            AutoScroll = true,
            Margin = new Padding(0, 0, 0, 6)
        };

        filterPanel.Paint += (s, e) =>
        {
            using var pen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, filterPanel.Width - 1, filterPanel.Height - 1);
        };

        _cmbPeriod = new ComboBox
        {
            Width = 130,
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = AppTheme.FontInput,
            Margin = new Padding(0, 2, 8, 0)
        };
        _cmbPeriod.Items.AddRange(new string[] { "Today", "Yesterday", "Last 30 Days", "This Month", "Last Month", "This Year", "All Time" });

        var lblFrom = new Label { Text = "From:", AutoSize = true, Margin = new Padding(0, 8, 2, 0), ForeColor = AppTheme.TextSecondary, Font = AppTheme.FontSmall };
        _dtFrom = new DateTimePicker { Width = 95, Format = DateTimePickerFormat.Short, Value = DateTime.Today, Font = AppTheme.FontBody, Margin = new Padding(0, 4, 8, 0) };

        var lblTo = new Label { Text = "To:", AutoSize = true, Margin = new Padding(0, 8, 2, 0), ForeColor = AppTheme.TextSecondary, Font = AppTheme.FontSmall };
        _dtTo = new DateTimePicker { Width = 95, Format = DateTimePickerFormat.Short, Value = DateTime.Today, Font = AppTheme.FontBody, Margin = new Padding(0, 4, 8, 0) };

        _cmbPeriod.SelectedIndexChanged += async (s, e) =>
        {
            if (_isUpdatingDates) return;
            _isUpdatingDates = true;
            var now = DateTime.Today;
            switch (_cmbPeriod.SelectedItem?.ToString())
            {
                case "Today":
                    _dtFrom.Value = now;
                    _dtTo.Value = now;
                    break;
                case "Yesterday":
                    _dtFrom.Value = now.AddDays(-1);
                    _dtTo.Value = now.AddDays(-1);
                    break;
                case "Last 30 Days":
                    _dtFrom.Value = now.AddDays(-30);
                    _dtTo.Value = now;
                    break;
                case "This Month":
                    _dtFrom.Value = new DateTime(now.Year, now.Month, 1);
                    _dtTo.Value = now;
                    break;
                case "Last Month":
                    var prevMonth = now.AddMonths(-1);
                    _dtFrom.Value = new DateTime(prevMonth.Year, prevMonth.Month, 1);
                    _dtTo.Value = new DateTime(prevMonth.Year, prevMonth.Month, DateTime.DaysInMonth(prevMonth.Year, prevMonth.Month));
                    break;
                case "This Year":
                    _dtFrom.Value = new DateTime(now.Year, 1, 1);
                    _dtTo.Value = now;
                    break;
                case "All Time":
                    _dtFrom.Value = new DateTime(2020, 1, 1);
                    _dtTo.Value = now;
                    break;
            }
            _isUpdatingDates = false;
            await LoadDataAsync();
        };
        _cmbPeriod.SelectedIndex = 0;

        _dtFrom.ValueChanged += async (s, e) =>
        {
            if (!_isUpdatingDates) await LoadDataAsync();
        };
        _dtTo.ValueChanged += async (s, e) =>
        {
            if (!_isUpdatingDates) await LoadDataAsync();
        };

        _cmbStatus = new ComboBox
        {
            Width = 115,
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = AppTheme.FontInput,
            Margin = new Padding(0, 2, 8, 0)
        };
        _cmbStatus.Items.AddRange(new string[] { "All Statuses", "Completed", "Returned", "Cancelled", "Pending" });
        _cmbStatus.SelectedIndex = 0;
        _cmbStatus.SelectedIndexChanged += (s, e) => FilterGrid();

        _cmbPayment = new ComboBox
        {
            Width = 125,
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = AppTheme.FontInput,
            Margin = new Padding(0, 2, 8, 0)
        };
        _cmbPayment.Items.AddRange(new string[] { "All Payments", "Cash", "Online / Card", "Pay Later", "Split" });
        _cmbPayment.SelectedIndex = 0;
        _cmbPayment.SelectedIndexChanged += (s, e) => FilterGrid();

        var btnFilter = new Button { Text = "🔄 Filter", Width = 75, Height = 30, Margin = new Padding(0, 2, 8, 0), Cursor = Cursors.Hand };
        AppTheme.StyleSecondaryButton(btnFilter);
        btnFilter.Click += async (s, e) => await LoadDataAsync();

        _txtSearch = new TextBox { Width = 150, Font = AppTheme.FontBody };
        var pnlSearch = AppTheme.WrapInputPanel(_txtSearch, "Search...");
        pnlSearch.Width = 150;
        pnlSearch.Margin = new Padding(0, 0, 0, 0);
        _txtSearch.TextChanged += (s, e) => FilterGrid();

        filterPanel.Controls.AddRange(new Control[] { _cmbPeriod, lblFrom, _dtFrom, lblTo, _dtTo, _cmbStatus, _cmbPayment, btnFilter, pnlSearch });

        // 3. DataGrid
        _grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            ReadOnly = true,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            BackgroundColor = AppTheme.BackgroundCard,
            RowHeadersVisible = false,
            AllowUserToResizeRows = false,
            RowTemplate = { Height = 38 },
            ColumnHeadersHeight = 38,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            EnableHeadersVisualStyles = false,
            GridColor = AppTheme.BorderDefault,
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

        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Id", HeaderText = "Id", Visible = false });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Invoice", HeaderText = "Invoice Number", FillWeight = 140 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Customer", HeaderText = "Customer", FillWeight = 125 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Salesman", HeaderText = "Salesman", FillWeight = 105 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Date", HeaderText = "Sale Date & Time", FillWeight = 125 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Items", HeaderText = "Items", FillWeight = 70 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Total", HeaderText = "Total Amount", FillWeight = 110 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Paid", HeaderText = "Paid Amount", FillWeight = 100 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Pending", HeaderText = "Pending", FillWeight = 100 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Payment", HeaderText = "Payment Method", FillWeight = 110 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Status", HeaderText = "Status", FillWeight = 100 });
        _grid.CellFormatting += Grid_CellFormatting;
        _grid.ClipboardCopyMode = DataGridViewClipboardCopyMode.EnableWithoutHeaderText;

        // Context Menu for Rich Right-Click & Copy Actions
        var gridContextMenu = new ContextMenuStrip();
        var menuCopyInv = gridContextMenu.Items.Add("📋 Copy Invoice Number");
        menuCopyInv.Click += (s, e) => CopySelectedInvoiceNumber();
        var menuCopyCust = gridContextMenu.Items.Add("📋 Copy Customer Info");
        menuCopyCust.Click += (s, e) => CopySelectedCustomerInfo();
        var menuCopyCell = gridContextMenu.Items.Add("📋 Copy Cell Value (Ctrl+C)");
        menuCopyCell.Click += (s, e) => CopyGridSelectedData();
        var menuCopyRow = gridContextMenu.Items.Add("📋 Copy Full Row");
        menuCopyRow.Click += (s, e) => CopyGridSelectedRow();

        gridContextMenu.Items.Add(new ToolStripSeparator());
        var menuView = gridContextMenu.Items.Add("👁 View Details (Double-Click)");
        menuView.Click += BtnView_Click;
        var menuSettle = gridContextMenu.Items.Add("💳 Settle / Pay");
        menuSettle.Click += async (s, e) => await BtnSettle_Click();
        var menuReprint = gridContextMenu.Items.Add("🖨 Reprint Receipt");
        menuReprint.Click += async (s, e) => await BtnReprint_Click();

        _grid.ContextMenuStrip = gridContextMenu;

        _grid.CellDoubleClick += (s, e) =>
        {
            if (e.RowIndex >= 0) BtnView_Click(s, e);
        };

        _grid.CellMouseDown += (s, e) =>
        {
            if (e.Button == MouseButtons.Right && e.RowIndex >= 0)
            {
                _grid.ClearSelection();
                _grid.Rows[e.RowIndex].Selected = true;
                if (e.ColumnIndex >= 0)
                {
                    _grid.CurrentCell = _grid.Rows[e.RowIndex].Cells[e.ColumnIndex];
                }
            }
        };

        _grid.KeyDown += (s, e) =>
        {
            if (e.Control && e.KeyCode == Keys.C)
            {
                CopyGridSelectedData();
                e.Handled = true;
            }
        };
        var actionPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            Padding = new Padding(0, 6, 0, 0)
        };

        var btnView = new Button
        {
            Text = "👁 View Details",
            Width = 140,
            Height = 40,
            Margin = new Padding(0, 0, 10, 0),
            Cursor = Cursors.Hand,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
        };
        AppTheme.StylePrimaryButton(btnView);
        btnView.Click += BtnView_Click;

        var btnSettle = new Button
        {
            Text = "💳 Settle / Pay",
            Width = 140,
            Height = 40,
            Margin = new Padding(0, 0, 10, 0),
            Cursor = Cursors.Hand,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
        };
        AppTheme.StyleCustomColorButton(btnSettle, Color.FromArgb(16, 185, 129));
        btnSettle.Click += async (s, e) => await BtnSettle_Click();

        var btnReprint = new Button
        {
            Text = "🖨 Reprint Receipt",
            Width = 155,
            Height = 40,
            Margin = new Padding(0, 0, 10, 0),
            Cursor = Cursors.Hand,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
        };
        AppTheme.StyleSecondaryButton(btnReprint);
        btnReprint.Click += async (s, e) => await BtnReprint_Click();

        var btnReturn = new Button
        {
            Text = "🔄 Return / Exchange",
            Width = 175,
            Height = 40,
            Margin = new Padding(0, 0, 10, 0),
            Cursor = Cursors.Hand,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
        };
        AppTheme.StyleCustomColorButton(btnReturn, Color.FromArgb(234, 88, 12));
        btnReturn.Click += async (s, e) => await BtnReturn_Click();

        var btnCancel = new Button
        {
            Text = "❌ Cancel Invoice",
            Width = 150,
            Height = 40,
            Margin = new Padding(0, 0, 10, 0),
            Cursor = Cursors.Hand,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
        };
        AppTheme.StyleDangerButton(btnCancel);
        btnCancel.Click += async (s, e) => await BtnCancel_Click();

        var btnDelete = new Button
        {
            Text = "🗑 Delete Record",
            Width = 150,
            Height = 40,
            Margin = new Padding(0, 0, 10, 0),
            Cursor = Cursors.Hand,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
        };
        AppTheme.StyleDangerButton(btnDelete);
        btnDelete.Click += async (s, e) => await BtnDelete_Click();

        var btnCleanupOld = new Button
        {
            Text = "🧹 Delete History (> 3 Months)",
            Width = 235,
            Height = 40,
            Margin = new Padding(0, 0, 10, 0),
            Cursor = Cursors.Hand,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
        };
        AppTheme.StyleCustomColorButton(btnCleanupOld, Color.FromArgb(147, 51, 234));
        btnCleanupOld.Click += async (s, e) => await BtnCleanupOld_Click();

        actionPanel.Controls.Add(btnView);
        actionPanel.Controls.Add(btnSettle);
        actionPanel.Controls.Add(btnReprint);

        if (SessionManager.HasRole(UserRole.Owner, UserRole.SubAdmin))
        {
            actionPanel.Controls.Add(btnReturn);
            actionPanel.Controls.Add(btnCancel);
            actionPanel.Controls.Add(btnDelete);
            actionPanel.Controls.Add(btnCleanupOld);
        }

        rootTable.Controls.Add(headerPanel, 0, 0);
        rootTable.Controls.Add(kpiPanel, 0, 1);
        rootTable.Controls.Add(filterPanel, 0, 2);
        rootTable.Controls.Add(_grid, 0, 3);
        rootTable.Controls.Add(actionPanel, 0, 4);

        Controls.Add(rootTable);
        _isUpdatingDates = false;
    }

    private static Panel BuildStatCard(string title, string icon, Color accent, Label valLabel, out Label titleLabel)
    {
        var card = new Panel
        {
            BackColor = AppTheme.BackgroundCard,
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 8, 0)
        };

        card.Paint += (s, e) =>
        {
            using var accentBrush = new SolidBrush(accent);
            e.Graphics.FillRectangle(accentBrush, 0, 0, 4, card.Height);

            using var borderPen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(borderPen, 0, 0, card.Width - 1, card.Height - 1);
        };

        valLabel.Text = "0";
        valLabel.Font = new Font("Segoe UI", 13.5f, FontStyle.Bold);
        valLabel.ForeColor = accent;
        valLabel.Location = new Point(14, 8);
        valLabel.AutoSize = true;

        titleLabel = new Label
        {
            Text = $"{icon}  {title}",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            Location = new Point(14, 38),
            AutoSize = true
        };

        card.Controls.Add(valLabel);
        card.Controls.Add(titleLabel);
        return card;
    }

    private void Grid_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex < 0 || e.RowIndex >= _grid.Rows.Count) return;

        if (_grid.Columns.Contains("Status") && e.ColumnIndex == _grid.Columns["Status"].Index && e.Value != null)
        {
            string status = e.Value.ToString() ?? "";
            e.CellStyle!.Font = AppTheme.FontBodyBold;

            if (status.StartsWith("Completed", StringComparison.OrdinalIgnoreCase))
            {
                e.CellStyle.ForeColor = AppTheme.AccentSuccess;
            }
            else if (status.StartsWith("Pending", StringComparison.OrdinalIgnoreCase))
            {
                e.CellStyle.ForeColor = AppTheme.AccentWarning;
            }
            else if (status.StartsWith("Returned", StringComparison.OrdinalIgnoreCase))
            {
                e.CellStyle.ForeColor = Color.FromArgb(239, 68, 68);
            }
            else if (status.StartsWith("Cancelled", StringComparison.OrdinalIgnoreCase))
            {
                e.CellStyle.ForeColor = AppTheme.AccentDanger;
            }
        }
        else if (_grid.Columns.Contains("Pending") && e.ColumnIndex == _grid.Columns["Pending"].Index && e.Value != null)
        {
            string pendingStr = e.Value.ToString() ?? "";
            if (!pendingStr.Equals("PKR 0", StringComparison.OrdinalIgnoreCase) && !pendingStr.Equals("0", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(pendingStr))
            {
                e.CellStyle!.ForeColor = Color.FromArgb(239, 68, 68);
                e.CellStyle!.Font = AppTheme.FontBodyBold;
            }
        }
        else if (_grid.Columns.Contains("Paid") && e.ColumnIndex == _grid.Columns["Paid"].Index && e.Value != null)
        {
            e.CellStyle!.ForeColor = Color.FromArgb(16, 185, 129);
        }
    }

    public async Task LoadDataAsync()
    {
        if (_isLoading || _dtFrom == null || _dtTo == null || _grid == null) return;
        _isLoading = true;
        try
        {
            var toDate = _dtTo.Value.Date.AddDays(1).AddTicks(-1);
            var fromDate = _dtFrom.Value.Date;
            var sales = await _saleService.GetByDateRangeAsync(fromDate, toDate);
            var pendingReceived = await _saleService.GetPendingAmountReceivedByDateRangeAsync(fromDate, toDate);
            _allSales = sales.OrderByDescending(s => s.SaleDate).ToList();

            if (_lblTodayPendingReceived != null)
            {
                _lblTodayPendingReceived.Text = UIHelper.FormatCurrency(pendingReceived);
                _lblTodayPendingReceived.ForeColor = pendingReceived > 0 ? Color.FromArgb(20, 184, 166) : AppTheme.TextPrimary;
            }

            if (IsHandleCreated && InvokeRequired)
            {
                Invoke(new Action(FilterGrid));
            }
            else
            {
                FilterGrid();
            }
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Failed to load sales: {ex.Message}");
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void FilterGrid()
    {
        if (_grid == null || _txtSearch == null || _cmbStatus == null || _cmbPayment == null || _allSales == null) return;

        void Populate()
        {
            var term = _txtSearch.Text.Trim().ToLower();
            var filtered = _allSales.AsEnumerable();

            if (!string.IsNullOrEmpty(term))
            {
                filtered = filtered.Where(s =>
                    s.InvoiceNumber.ToLower().Contains(term) ||
                    (s.CustomerName?.ToLower().Contains(term) ?? false) ||
                    (s.CustomerPhone?.ToLower().Contains(term) ?? false) ||
                    (s.SalesmanName?.ToLower().Contains(term) ?? false)
                );
            }

            int statusIdx = _cmbStatus.SelectedIndex;
            if (statusIdx > 0)
            {
                switch (statusIdx)
                {
                    case 1: // Completed
                        filtered = filtered.Where(s => s.Status == SaleStatus.Completed);
                        break;
                    case 2: // Returned
                        filtered = filtered.Where(s => s.Status == SaleStatus.Returned);
                        break;
                    case 3: // Cancelled
                        filtered = filtered.Where(s => s.Status == SaleStatus.Cancelled);
                        break;
                    case 4: // Pending
                        filtered = filtered.Where(s => s.Status == SaleStatus.Pending);
                        break;
                }
            }

            string? selectedPayment = _cmbPayment?.SelectedItem?.ToString();
            if (!string.IsNullOrEmpty(selectedPayment) && selectedPayment != "All Payments")
            {
                switch (selectedPayment)
                {
                    case "Cash":
                        filtered = filtered.Where(s => s.PaymentMethod == PaymentMethod.Cash);
                        break;
                    case "Online / Card":
                        filtered = filtered.Where(s => s.PaymentMethod == PaymentMethod.Card);
                        break;
                    case "Pay Later":
                        filtered = filtered.Where(s => s.PaymentMethod == PaymentMethod.PayLater);
                        break;
                    case "Split":
                        filtered = filtered.Where(s => s.PaymentMethod == PaymentMethod.Split);
                        break;
                }
            }

            var list = filtered.ToList();

            _grid.Rows.Clear();
            foreach (var s in list)
            {
                string invText = s.IsEdited ? $"{s.InvoiceNumber} [Edited]" : s.InvoiceNumber;
                string custText = string.IsNullOrWhiteSpace(s.CustomerName) ? "Walk-in" : s.CustomerName;
                if (!string.IsNullOrWhiteSpace(s.CustomerPhone) && custText != "Walk-in")
                {
                    custText = $"{custText} ({s.CustomerPhone})";
                }
                string statusText = s.IsEdited ? $"{s.Status} [Edited]" : s.Status.ToString();
                string paymentText = s.PaymentMethod switch
                {
                    PaymentMethod.Card => "Online / Card",
                    PaymentMethod.PayLater => "Pay Later",
                    _ => s.PaymentMethod.ToString()
                };

                string salesmanText = string.IsNullOrWhiteSpace(s.SalesmanName) ? "—" : s.SalesmanName;

                _grid.Rows.Add(
                    s.Id,
                    invText,
                    custText,
                    salesmanText,
                    s.SaleDate.ToString("yyyy-MM-dd HH:mm"),
                    s.Items.Sum(i => i.Quantity),
                    UIHelper.FormatCurrency(s.TotalAmount),
                    UIHelper.FormatCurrency(s.PaidAmount),
                    UIHelper.FormatCurrency(s.PendingAmount),
                    paymentText,
                    statusText
                );
            }

            _lblTotalCount.Text = list.Count.ToString("N0");
            decimal revenueSum = statusIdx switch
            {
                1 => list.Where(s => s.Status == SaleStatus.Completed).Sum(s => s.TotalAmount),
                2 => list.Where(s => s.Status == SaleStatus.Returned).Sum(s => s.TotalAmount),
                3 => list.Where(s => s.Status == SaleStatus.Cancelled).Sum(s => s.TotalAmount),
                4 => list.Where(s => s.Status == SaleStatus.Pending).Sum(s => s.TotalAmount),
                _ => list.Where(s => s.Status != SaleStatus.Cancelled && s.Status != SaleStatus.Returned).Sum(s => s.TotalAmount)
            };
            _lblTotalRevenue.Text = UIHelper.FormatCurrency(revenueSum);
            _grid.Refresh();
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

    private async Task BtnSettle_Click()
    {
        if (_grid.SelectedRows.Count == 0)
        {
            UIHelper.ShowWarning("Please select an invoice with a pending balance to settle.");
            return;
        }

        int saleId = (int)_grid.SelectedRows[0].Cells["Id"].Value;
        var sale = _allSales.FirstOrDefault(s => s.Id == saleId);
        if (sale == null) return;

        if (sale.PendingAmount <= 0)
        {
            UIHelper.ShowInfo($"Invoice '{sale.InvoiceNumber}' has no pending balance. It is already fully paid!");
            return;
        }

        if (sale.Status == SaleStatus.Cancelled || sale.Status == SaleStatus.Returned)
        {
            UIHelper.ShowWarning($"Cannot settle an invoice with status '{sale.Status}'.");
            return;
        }

        using var settleDlg = new POSBilling.Desktop.Forms.Billing.SettlePaymentDialog(
            sale.InvoiceNumber,
            sale.CustomerName ?? "Walk-in Customer",
            sale.TotalAmount,
            sale.PaidAmount
        );

        if (settleDlg.ShowDialog(this) == DialogResult.OK)
        {
            try
            {
                var success = await _saleService.SettlePendingSaleAsync(sale.Id, settleDlg.SelectedPaymentMethod, settleDlg.SettleAmount);
                if (success)
                {
                    UIHelper.ShowSuccess($"Payment of PKR {settleDlg.SettleAmount:N0} recorded for Invoice '{sale.InvoiceNumber}'!");
                    await LoadDataAsync();
                }
                else
                {
                    UIHelper.ShowError("Could not settle invoice.");
                }
            }
            catch (Exception ex)
            {
                UIHelper.ShowError($"Settlement failed: {ex.Message}");
            }
        }
    }

    private async void BtnView_Click(object? sender, EventArgs e)
    {
        if (_grid.SelectedRows.Count == 0)
        {
            UIHelper.ShowWarning("Please select a sale to view details.");
            return;
        }

        int saleId = (int)_grid.SelectedRows[0].Cells["Id"].Value;
        var sale = _allSales.FirstOrDefault(s => s.Id == saleId);
        if (sale == null) return;

        using var detailsForm = new SaleDetailsForm(sale, _serviceProvider);
        if (detailsForm.ShowDialog(this) == DialogResult.OK)
        {
            await LoadDataAsync();
        }
    }

    private async Task BtnReprint_Click()
    {
        if (_grid.SelectedRows.Count == 0)
        {
            UIHelper.ShowWarning("Please select a sale to reprint receipt.");
            return;
        }

        int saleId = (int)_grid.SelectedRows[0].Cells["Id"].Value;
        var sale = _allSales.FirstOrDefault(s => s.Id == saleId);
        if (sale == null) return;

        try
        {
            var settingService = _serviceProvider.GetRequiredService<ISettingService>();
            var settingsList = await settingService.GetAllAsync();
            var settings = settingsList.ToDictionary(s => s.Key, s => s.Value);

            var receiptConfig = POSBilling.Business.DTOs.ReceiptCustomizationDto.FromDictionary(settings);

            using var actionForm = new ReceiptActionForm(sale.InvoiceNumber, sale.TotalAmount, receiptConfig.PrintCopies, isReprint: true);
            actionForm.ShowDialog(this);
            var choice = actionForm.SelectedAction;

            if (choice != ReceiptAction.Skip)
            {
                var printer = new Helpers.ReceiptPrinter(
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

                if (choice == ReceiptAction.Print)
                {
                    int copies = actionForm.SelectedCopies;

                    int printMode = 3;
                    if (int.TryParse(settings.GetValueOrDefault("PrintMode", "3"), out int m) && m >= 1 && m <= 3)
                        printMode = m;

                    string? cashierPrinter = settings.GetValueOrDefault("CashierPrinter", null);
                    string? kitchenPrinter = settings.GetValueOrDefault("KitchenPrinter", null);

                    if (printMode == 1) // Two Printers
                    {
                        printer.IsKitchenReceipt = false;
                        printer.Print(preview: false, printerName: cashierPrinter);

                        if (copies >= 2)
                        {
                            printer.IsKitchenReceipt = true;
                            printer.Print(preview: false, printerName: kitchenPrinter);
                        }
                    }
                    else if (printMode == 2) // Single Printer Direct
                    {
                        printer.IsKitchenReceipt = false;
                        printer.Print(preview: false, printerName: cashierPrinter);

                        if (copies >= 2)
                        {
                            printer.IsKitchenReceipt = true;
                            printer.Print(preview: false, printerName: cashierPrinter);
                        }
                        if (copies >= 3)
                        {
                            printer.IsKitchenReceipt = false;
                            printer.Print(preview: false, printerName: cashierPrinter);
                        }
                    }
                    else // Single Printer (Show Preview)
                    {
                        printer.IsKitchenReceipt = false;
                        printer.Print(preview: true, printerName: cashierPrinter);

                        if (copies >= 2)
                        {
                            printer.IsKitchenReceipt = true;
                            printer.Print(preview: true, printerName: cashierPrinter);
                        }
                        if (copies >= 3)
                        {
                            printer.IsKitchenReceipt = false;
                            printer.Print(preview: true, printerName: cashierPrinter);
                        }
                    }
                }
                else if (choice == ReceiptAction.Download)
                {
                    printer.SaveWithDialog();
                }
            }
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Failed to generate receipt: {ex.Message}");
        }
    }

    private async Task BtnCancel_Click()
    {
        if (_grid.SelectedRows.Count == 0)
        {
            UIHelper.ShowWarning("Please select a sale to cancel.");
            return;
        }

        int saleId = (int)_grid.SelectedRows[0].Cells["Id"].Value;
        var sale = _allSales.FirstOrDefault(s => s.Id == saleId);
        if (sale == null) return;

        if (sale.Status == SaleStatus.Pending)
        {
            UIHelper.ShowWarning($"Pending bills cannot be cancelled from Sales History.\n\nPlease manage or settle pending bill '{sale.InvoiceNumber}' from the 'Pending Bills' section.");
            return;
        }

        if (sale.Status == SaleStatus.Cancelled)
        {
            UIHelper.ShowWarning("This sale is already cancelled.");
            return;
        }

        if (sale.Status == SaleStatus.Returned)
        {
            UIHelper.ShowWarning("This sale is already returned.");
            return;
        }

        if (UIHelper.Confirm($"Are you sure you want to CANCEL Invoice '{sale.InvoiceNumber}'?\nStock will be automatically returned to inventory."))
        {
            try
            {
                var success = await _saleService.CancelSaleAsync(saleId);
                if (success)
                {
                    UIHelper.ShowSuccess($"Invoice '{sale.InvoiceNumber}' has been cancelled and stock restored.");
                    await LoadDataAsync();
                }
                else
                {
                    UIHelper.ShowError("Could not cancel this sale.");
                }
            }
            catch (Exception ex)
            {
                UIHelper.ShowError($"Failed to cancel sale: {ex.Message}");
            }
        }
    }

    private async Task BtnReturn_Click()
    {
        if (_grid.SelectedRows.Count == 0)
        {
            UIHelper.ShowWarning("Please select a sale to process returns.");
            return;
        }

        int saleId = (int)_grid.SelectedRows[0].Cells["Id"].Value;
        var sale = _allSales.FirstOrDefault(s => s.Id == saleId);
        if (sale == null) return;

        using var returnForm = new Exchange.ExchangeForm(_serviceProvider, sale.InvoiceNumber, defaultToReturn: true);
        if (returnForm.ShowDialog(this) == DialogResult.OK)
        {
            await LoadDataAsync();
        }
    }

    private async Task BtnDelete_Click()
    {
        if (_grid.SelectedRows.Count == 0)
        {
            UIHelper.ShowWarning("Please select a sale to delete.");
            return;
        }

        int saleId = (int)_grid.SelectedRows[0].Cells["Id"].Value;
        var sale = _allSales.FirstOrDefault(s => s.Id == saleId);
        if (sale == null) return;

        if (sale.Status == SaleStatus.Pending)
        {
            UIHelper.ShowWarning($"Pending bills cannot be deleted from Sales History.\n\nPlease manage pending bill '{sale.InvoiceNumber}' from the 'Pending Bills' section.");
            return;
        }

        if (sale.Status != SaleStatus.Cancelled)
        {
            UIHelper.ShowWarning($"Only 'Cancelled' sales can be directly deleted from history.\n\nCurrent status of Invoice '{sale.InvoiceNumber}' is '{sale.Status}'.\nIf you want to delete this sale record, please Cancel the invoice first.");
            return;
        }

        if (UIHelper.Confirm($"Are you sure you want to permanently DELETE the record for Invoice '{sale.InvoiceNumber}' ({sale.Status})?\n\nThis will remove the transaction record from history. This action cannot be undone."))
        {
            try
            {
                var success = await _saleService.DeleteSaleRecordAsync(saleId);
                if (success)
                {
                    UIHelper.ShowSuccess($"Invoice record '{sale.InvoiceNumber}' has been permanently deleted.");
                    await LoadDataAsync();
                }
                else
                {
                    UIHelper.ShowError("Could not delete this sale record.");
                }
            }
            catch (Exception ex)
            {
                UIHelper.ShowError($"Failed to delete sale record: {ex.Message}");
            }
        }
    }

    private async Task BtnCleanupOld_Click()
    {
        using var dlg = new CleanupHistoryDialog(_saleService);
        if (dlg.ShowDialog(this) == DialogResult.OK && dlg.HasDeleted)
        {
            await LoadDataAsync();
        }
    }

    private void CopySelectedInvoiceNumber()
    {
        if (_grid.SelectedRows.Count == 0) return;
        var rawInv = _grid.SelectedRows[0].Cells["Invoice"].Value?.ToString() ?? "";
        if (string.IsNullOrWhiteSpace(rawInv)) return;

        // Clean out any trailing [Edited] badge tag to provide clean invoice number
        string cleanInv = rawInv.Replace("[Edited]", "").Trim();
        try
        {
            Clipboard.SetText(cleanInv);
            UIHelper.ShowInfo($"Copied Invoice Number: {cleanInv}", "Copied");
        }
        catch (Exception ex)
        {
            UIHelper.ShowWarning($"Could not copy to clipboard: {ex.Message}");
        }
    }

    private void CopySelectedCustomerInfo()
    {
        if (_grid.SelectedRows.Count == 0) return;
        var cust = _grid.SelectedRows[0].Cells["Customer"].Value?.ToString() ?? "";
        if (string.IsNullOrWhiteSpace(cust) || cust == "Walk-in") return;

        try
        {
            Clipboard.SetText(cust);
            UIHelper.ShowInfo($"Copied Customer Info: {cust}", "Copied");
        }
        catch (Exception ex)
        {
            UIHelper.ShowWarning($"Could not copy: {ex.Message}");
        }
    }

    private void CopyGridSelectedData()
    {
        if (_grid.CurrentCell != null && _grid.CurrentCell.Value != null)
        {
            string val = _grid.CurrentCell.Value.ToString() ?? "";
            if (!string.IsNullOrEmpty(val))
            {
                // If invoice cell, clean it up
                if (_grid.CurrentCell.OwningColumn.Name == "Invoice")
                {
                    val = val.Replace("[Edited]", "").Trim();
                }

                try
                {
                    Clipboard.SetText(val);
                }
                catch { }
            }
        }
        else if (_grid.SelectedRows.Count > 0)
        {
            CopySelectedInvoiceNumber();
        }
    }

    private void CopyGridSelectedRow()
    {
        if (_grid.SelectedRows.Count == 0) return;
        var row = _grid.SelectedRows[0];
        var values = row.Cells.Cast<DataGridViewCell>()
            .Where(c => c.Visible)
            .Select(c => c.Value?.ToString() ?? "")
            .ToArray();
        var fullRowText = string.Join("\t", values);
        try
        {
            Clipboard.SetText(fullRowText);
            UIHelper.ShowInfo("Copied full row to clipboard!", "Copied");
        }
        catch { }
    }
}
