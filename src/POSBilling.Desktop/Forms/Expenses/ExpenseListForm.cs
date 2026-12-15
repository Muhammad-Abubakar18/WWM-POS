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

namespace POSBilling.Desktop.Forms.Expenses;

public sealed class ExpenseListForm : Form
{
    private readonly IServiceProvider _serviceProvider;
    private readonly IExpenseService _expenseService;

    private DateTimePicker _dtpStart = null!;
    private DateTimePicker _dtpEnd = null!;
    private TextBox _txtSearch = null!;
    private DataGridView _grid = null!;
    private Label _lblTodayExpense = null!;
    private Label _lblMonthExpense = null!;
    private Label _lblAdjustableExpense = null!;
    private Label _lblTotalExpense = null!;
    private List<ExpenseDto> _allExpenses = new();
    private bool _isLoading = false;

    public ExpenseListForm(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
        _expenseService = serviceProvider.GetRequiredService<IExpenseService>();

        InitializeComponent();
    }

    private void InitializeComponent()
    {
        Text = "Walk & Wear Mall — Total Operational Expenses";
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(1180, 740);
        MinimumSize = new Size(1024, 640);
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
        rootTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 52F)); // Row 0: Header
        rootTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 76F)); // Row 1: 4-Column Responsive KPI Cards
        rootTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 50F)); // Row 2: Dedicated Filter Toolbar
        rootTable.RowStyles.Add(new RowStyle(SizeType.Percent, 100F)); // Row 3: DataGrid
        rootTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 52F)); // Row 4: Action Buttons

        // ── 1. Header Panel ──────────────────────────────────────────
        var header = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 4) };
        var lblTitle = new Label
        {
            Text = "💸 Shop Expenses & Operational Cost Management",
            Font = AppTheme.FontTitle,
            ForeColor = AppTheme.TextPrimary,
            Location = new Point(0, 0),
            AutoSize = true
        };
        var lblSubtitle = new Label
        {
            Text = "Track store operational expenses, view today's/month's costs, and adjust expenses directly from sales revenue.",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            Location = new Point(0, 28),
            AutoSize = true
        };
        header.Controls.Add(lblTitle);
        header.Controls.Add(lblSubtitle);

        // ── 2. 4-Column Responsive KPI Cards Table ───────────────────
        var statsGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 1,
            BackColor = Color.Transparent,
            Margin = new Padding(0, 0, 0, 6)
        };
        for (int i = 0; i < 4; i++)
        {
            statsGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
        }
        statsGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        _lblTodayExpense = new Label();
        var cardToday = BuildStatCard("Today's Expense", "💸", AppTheme.AccentPrimary, _lblTodayExpense);

        _lblMonthExpense = new Label();
        var cardMonth = BuildStatCard("Month's Total", "📊", AppTheme.AccentWarning, _lblMonthExpense);

        _lblAdjustableExpense = new Label();
        var cardAdjustable = BuildStatCard("Pending Adjustment", "⚖️", Color.FromArgb(168, 85, 247), _lblAdjustableExpense);

        _lblTotalExpense = new Label();
        var cardTotal = BuildStatCard("Filtered Period Total", "₨", AppTheme.AccentDanger, _lblTotalExpense);

        statsGrid.Controls.Add(cardToday, 0, 0);
        statsGrid.Controls.Add(cardMonth, 1, 0);
        statsGrid.Controls.Add(cardAdjustable, 2, 0);
        statsGrid.Controls.Add(cardTotal, 3, 0);

        // ── 3. Dedicated Filter Toolbar ──────────────────────────────
        var filterToolbar = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.BackgroundCard,
            Padding = new Padding(10, 4, 10, 4),
            Margin = new Padding(0, 0, 0, 6)
        };
        filterToolbar.Paint += (s, e) =>
        {
            using var borderPen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(borderPen, 0, 0, filterToolbar.Width - 1, filterToolbar.Height - 1);
        };

        var flowFilters = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            BackColor = Color.Transparent
        };

        var lblFrom = new Label { Text = "From Date:", Font = AppTheme.FontBodyBold, ForeColor = AppTheme.TextSecondary, Margin = new Padding(0, 10, 6, 0), AutoSize = true };
        _dtpStart = new DateTimePicker
        {
            Format = DateTimePickerFormat.Short,
            Width = 125,
            Font = AppTheme.FontBody,
            Margin = new Padding(0, 6, 12, 0),
            Value = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1)
        };

        var lblTo = new Label { Text = "To Date:", Font = AppTheme.FontBodyBold, ForeColor = AppTheme.TextSecondary, Margin = new Padding(0, 10, 6, 0), AutoSize = true };
        _dtpEnd = new DateTimePicker
        {
            Format = DateTimePickerFormat.Short,
            Width = 125,
            Font = AppTheme.FontBody,
            Margin = new Padding(0, 6, 12, 0),
            Value = DateTime.Today
        };

        _txtSearch = new TextBox { Width = 220, Font = AppTheme.FontBody };
        var pnlSearch = AppTheme.WrapInputPanel(_txtSearch, "🔍 Search description / category...");
        pnlSearch.Width = 220;
        pnlSearch.Height = 36;
        pnlSearch.Margin = new Padding(0, 4, 12, 0);
        _txtSearch.TextChanged += (s, e) => FilterGrid();

        var btnFilter = new Button { Text = "🔄 Filter", Width = 95, Height = 36, Margin = new Padding(0, 4, 12, 0) };
        AppTheme.StylePrimaryButton(btnFilter);
        btnFilter.Click += async (s, e) => await LoadAsync();

        flowFilters.Controls.AddRange(new Control[] { lblFrom, _dtpStart, lblTo, _dtpEnd, pnlSearch, btnFilter });
        filterToolbar.Controls.Add(flowFilters);

        // ── 4. DataGridView ──────────────────────────────────────────
        _grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            BackgroundColor = AppTheme.BackgroundCard,
            BorderStyle = BorderStyle.None,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            ReadOnly = true,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
            RowHeadersVisible = false,
            EnableHeadersVisualStyles = false,
            GridColor = AppTheme.BorderDefault,
            RowTemplate = { Height = 40 },
            ColumnHeadersHeight = 40,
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

        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Id", HeaderText = "ID", FillWeight = 40, Visible = false });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "ExpenseDate", HeaderText = "Date Logged", FillWeight = 100 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Category", HeaderText = "Expense Category", FillWeight = 120 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Description", HeaderText = "Description / Item", FillWeight = 180 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Amount", HeaderText = "Amount (PKR)", FillWeight = 110 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Status", HeaderText = "Settlement Status", FillWeight = 140 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Notes", HeaderText = "Notes / Reference", FillWeight = 150 });

        _grid.CellFormatting += Grid_CellFormatting;
        _grid.CellDoubleClick += (s, e) => BtnEdit_Click(s, e);

        // ── 5. Action Buttons Bar ────────────────────────────────────
        var actionPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            Padding = new Padding(0, 6, 0, 0)
        };

        var btnAdd = new Button { Text = "＋ Add Expense", Width = 145, Height = 38 };
        AppTheme.StylePrimaryButton(btnAdd);
        btnAdd.Click += BtnAdd_Click;

        var btnEdit = new Button { Text = "✏ Edit Expense", Width = 135, Height = 38 };
        AppTheme.StyleSecondaryButton(btnEdit);
        btnEdit.Click += BtnEdit_Click;

        var btnDelete = new Button { Text = "🗑 Delete Expense", Width = 145, Height = 38 };
        AppTheme.StyleDangerButton(btnDelete);
        btnDelete.Click += async (s, e) => await BtnDeleteAsync();

        var btnAdjust = new Button { Text = "⚖️ Adjust from Sales Revenue", Width = 230, Height = 38, Margin = new Padding(16, 0, 0, 0) };
        btnAdjust.FlatStyle = FlatStyle.Flat;
        btnAdjust.BackColor = Color.FromArgb(124, 58, 237);
        btnAdjust.ForeColor = Color.White;
        btnAdjust.Font = AppTheme.FontBodyBold;
        btnAdjust.Cursor = Cursors.Hand;
        btnAdjust.FlatAppearance.BorderSize = 0;
        btnAdjust.Click += BtnAdjust_Click;

        actionPanel.Controls.Add(btnAdd);
        actionPanel.Controls.Add(btnEdit);
        actionPanel.Controls.Add(btnDelete);
        actionPanel.Controls.Add(btnAdjust);

        rootTable.Controls.Add(header, 0, 0);
        rootTable.Controls.Add(statsGrid, 0, 1);
        rootTable.Controls.Add(filterToolbar, 0, 2);
        rootTable.Controls.Add(_grid, 0, 3);
        rootTable.Controls.Add(actionPanel, 0, 4);

        Controls.Add(rootTable);
    }

    private static Panel BuildStatCard(string title, string icon, Color accent, Label valLabel)
    {
        var card = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.BackgroundCard,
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
        valLabel.Font = new Font("Segoe UI", 13f, FontStyle.Bold);
        valLabel.ForeColor = accent;
        valLabel.Location = new Point(12, 10);
        valLabel.AutoSize = true;

        var lblTitle = new Label
        {
            Text = $"{icon}  {title}",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            Location = new Point(12, 40),
            AutoSize = true
        };

        card.Controls.Add(valLabel);
        card.Controls.Add(lblTitle);
        return card;
    }

    private void Grid_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex < 0 || e.RowIndex >= _grid.Rows.Count) return;

        if (e.ColumnIndex == _grid.Columns["Amount"].Index && e.Value != null)
        {
            e.CellStyle!.Font = AppTheme.FontBodyBold;
            e.CellStyle.ForeColor = AppTheme.AccentDanger;
        }
        else if (e.ColumnIndex == _grid.Columns["Status"].Index && e.Value != null)
        {
            string status = e.Value.ToString() ?? "";
            e.CellStyle!.Font = AppTheme.FontBodyBold;
            if (status.StartsWith("✅"))
            {
                e.CellStyle.ForeColor = AppTheme.AccentSuccess;
            }
            else
            {
                e.CellStyle.ForeColor = Color.FromArgb(245, 158, 11); // Amber
            }
        }
    }

    public async Task LoadAsync()
    {
        if (_isLoading) return;
        _isLoading = true;

        try
        {
            var start = _dtpStart.Value.Date;
            var end   = _dtpEnd.Value.Date.AddDays(1).AddSeconds(-1);

            _allExpenses = (await _expenseService.GetByDateRangeAsync(start, end)).ToList();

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
            UIHelper.ShowError($"Failed to load expenses: {ex.Message}");
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void FilterGrid()
    {
        void Populate()
        {
            var search = _txtSearch?.Text?.Trim().ToLower() ?? "";

            var filtered = string.IsNullOrEmpty(search)
                ? _allExpenses
                : _allExpenses.Where(e =>
                    e.Description.ToLower().Contains(search) ||
                    e.Category.ToLower().Contains(search) ||
                    (e.Notes?.ToLower().Contains(search) ?? false)
                ).ToList();

            _grid.Rows.Clear();
            foreach (var e in filtered)
            {
                string statusText = e.IsAdjusted
                    ? $"✅ Adjusted ({e.AdjustedFrom ?? "Sales"})"
                    : "⏳ Pending Adjustment";

                _grid.Rows.Add(
                    e.Id,
                    e.ExpenseDate.ToString("dd MMM yyyy"),
                    e.Category,
                    e.Description,
                    UIHelper.FormatCurrency(e.Amount),
                    statusText,
                    string.IsNullOrWhiteSpace(e.Notes) ? "—" : e.Notes
                );
            }

            decimal periodTotal = filtered.Sum(e => e.Amount);
            decimal todayTotal = _allExpenses
                .Where(e => e.ExpenseDate.Date == DateTime.Today)
                .Sum(e => e.Amount);
            decimal monthTotal = _allExpenses
                .Where(e => e.ExpenseDate.Month == DateTime.Today.Month && e.ExpenseDate.Year == DateTime.Today.Year)
                .Sum(e => e.Amount);

            decimal unadjustedMonth = _allExpenses
                .Where(e => e.ExpenseDate.Month == DateTime.Today.Month && e.ExpenseDate.Year == DateTime.Today.Year && !e.IsAdjusted)
                .Sum(e => e.Amount);

            _lblTodayExpense.Text = UIHelper.FormatCurrency(todayTotal);
            _lblMonthExpense.Text = UIHelper.FormatCurrency(monthTotal);
            _lblAdjustableExpense.Text = UIHelper.FormatCurrency(unadjustedMonth);
            _lblAdjustableExpense.ForeColor = unadjustedMonth > 0 ? Color.FromArgb(168, 85, 247) : AppTheme.AccentSuccess;
            _lblTotalExpense.Text = UIHelper.FormatCurrency(periodTotal);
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

    private void BtnAdd_Click(object? sender, EventArgs e)
    {
        using var dlg = new ExpenseEditForm(_serviceProvider);
        if (dlg.ShowDialog(this) == DialogResult.OK)
            _ = LoadAsync();
    }

    private void BtnEdit_Click(object? sender, EventArgs e)
    {
        if (_grid.CurrentRow is null)
        {
            UIHelper.ShowWarning("Please select an expense record to edit.");
            return;
        }
        var id = (int)_grid.CurrentRow.Cells["Id"].Value;
        using var dlg = new ExpenseEditForm(_serviceProvider, id);
        if (dlg.ShowDialog(this) == DialogResult.OK)
            _ = LoadAsync();
    }

    private async Task BtnDeleteAsync()
    {
        if (_grid.CurrentRow is null)
        {
            UIHelper.ShowWarning("Please select an expense to delete.");
            return;
        }
        var id   = (int)_grid.CurrentRow.Cells["Id"].Value;
        var desc = (string)_grid.CurrentRow.Cells["Description"].Value;
        if (!UIHelper.Confirm($"Delete expense record '{desc}'?", "Delete Expense")) return;
        try
        {
            await _expenseService.DeleteAsync(id);
            UIHelper.ShowSuccess("Expense record deleted successfully.");
            await LoadAsync();
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Delete failed: {ex.Message}");
        }
    }

    private void BtnAdjust_Click(object? sender, EventArgs e)
    {
        using var dlg = new ExpenseAdjustmentDialog(_serviceProvider);
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            _ = LoadAsync();
        }
    }
}
