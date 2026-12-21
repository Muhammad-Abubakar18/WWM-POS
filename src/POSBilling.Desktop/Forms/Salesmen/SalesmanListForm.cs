using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using POSBilling.Business.DTOs;
using POSBilling.Business.Helpers;
using POSBilling.Business.Interfaces;
using POSBilling.Desktop.Helpers;
using Microsoft.Extensions.DependencyInjection;

namespace POSBilling.Desktop.Forms.Salesmen;

public sealed class SalesmanListForm : Form
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ISaleService _saleService;
    private readonly ISalesmanService _salesmanService;

    private TextBox _txtSearch = null!;
    private DataGridView _grid = null!;
    private Label _lblTotalCount = null!;
    private Label _lblActiveCount = null!;
    private Label _lblTotalSalesLogged = null!;
    private List<SalesmanDto> _allSalesmen = new();
    private bool _isLoading = false;

    public SalesmanListForm(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
        _salesmanService = serviceProvider.GetRequiredService<ISalesmanService>();
        _saleService = serviceProvider.GetRequiredService<ISaleService>();

        InitializeComponent();
    }

    private void InitializeComponent()
    {
        Text = "Walk & Wear Mall — Salesmen Management";
        BackColor = AppTheme.BackgroundDark;
        ForeColor = AppTheme.TextPrimary;
        Font = AppTheme.FontBody;
        Size = new Size(1100, 720);
        MinimumSize = new Size(950, 600);

        var rootTable = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            BackColor = AppTheme.BackgroundDark,
            Padding = new Padding(16),
            Margin = new Padding(0)
        };
        rootTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 55F)); // Row 0: Header
        rootTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 74F)); // Row 1: KPI Stats & Filters
        rootTable.RowStyles.Add(new RowStyle(SizeType.Percent, 100F)); // Row 2: DataGrid
        rootTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 52F)); // Row 3: Action Buttons

        // ── 1. Header Panel ──────────────────────────────────────────
        var headerPanel = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 6) };
        var lblTitle = new Label
        {
            Text = "🧑‍💼 Salesmen & Staff Management",
            Font = AppTheme.FontTitle,
            ForeColor = AppTheme.TextPrimary,
            Location = new Point(0, 0),
            AutoSize = true
        };
        var lblSubtitle = new Label
        {
            Text = "Manage sales floor staff details, contact information, and commission rates.",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            Location = new Point(0, 32),
            AutoSize = true
        };
        headerPanel.Controls.Add(lblTitle);
        headerPanel.Controls.Add(lblSubtitle);

        // ── 2. KPI Stats & Filter Toolbar ────────────────────────────
        var toolContainer = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 8) };

        _lblTotalCount = new Label();
        var cardTotal = BuildStatCard("Total Staff", "👥", AppTheme.AccentPrimary, _lblTotalCount);
        cardTotal.Location = new Point(0, 0);
        cardTotal.Size = new Size(170, 66);

        _lblActiveCount = new Label();
        var cardActive = BuildStatCard("Active Staff", "✓", AppTheme.AccentSuccess, _lblActiveCount);
        cardActive.Location = new Point(180, 0);
        cardActive.Size = new Size(170, 66);

        _lblTotalSalesLogged = new Label();
        var cardSales = BuildStatCard("Sales Logged", "🛒", Color.FromArgb(234, 88, 12), _lblTotalSalesLogged);
        cardSales.Location = new Point(360, 0);
        cardSales.Size = new Size(180, 66);

        // Search & Refresh (Right)
        var pnlRight = new FlowLayoutPanel
        {
            Location = new Point(550, 10),
            Height = 56,
            FlowDirection = FlowDirection.LeftToRight,
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            AutoSize = true
        };

        _txtSearch = new TextBox { Width = 260, Font = AppTheme.FontBody };
        var pnlSearch = AppTheme.WrapInputPanel(_txtSearch, "🔍 Search by name, phone...");
        pnlSearch.Width = 260;
        _txtSearch.TextChanged += (s, e) => FilterGrid();

        var btnRefresh = new Button { Text = "🔄 Refresh", Width = 100, Height = 40 };
        AppTheme.StyleSecondaryButton(btnRefresh);
        btnRefresh.Click += async (s, e) => await LoadAsync();

        pnlRight.Controls.Add(pnlSearch);
        pnlRight.Controls.Add(btnRefresh);

        toolContainer.Controls.Add(cardTotal);
        toolContainer.Controls.Add(cardActive);
        toolContainer.Controls.Add(cardSales);
        toolContainer.Controls.Add(pnlRight);

        // ── 3. DataGridView ──────────────────────────────────────────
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
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Name", HeaderText = "Salesman Name", FillWeight = 160 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Phone", HeaderText = "Phone / Contact", FillWeight = 120 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Email", HeaderText = "Email Address", FillWeight = 150 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "CommissionRate", HeaderText = "Commission Rate", FillWeight = 100 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "MonthlySalary", HeaderText = "Base Salary", FillWeight = 95 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "SalesCount", HeaderText = "Total Orders", FillWeight = 85 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Status", HeaderText = "Status", FillWeight = 90 });

        _grid.CellFormatting += Grid_CellFormatting;
        _grid.CellDoubleClick += (s, e) => BtnEdit_Click(s, e);

        // ── 4. Action Buttons Bar ────────────────────────────────────
        var actionPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            Padding = new Padding(0, 6, 0, 0)
        };

        var btnAdd = new Button { Text = "＋ Add Salesman", Width = 145, Height = 38 };
        AppTheme.StylePrimaryButton(btnAdd);
        btnAdd.Click += BtnAdd_Click;

        var btnEdit = new Button { Text = "✏ Edit Details", Width = 130, Height = 38 };
        AppTheme.StyleSecondaryButton(btnEdit);
        btnEdit.Click += BtnEdit_Click;

        var btnLedger = new Button { Text = "📒 Ledger / Payroll", Width = 160, Height = 38 };
        AppTheme.StyleSecondaryButton(btnLedger);
        btnLedger.ForeColor = AppTheme.NavyPrimary;
        btnLedger.Font = AppTheme.FontBodyBold;
        btnLedger.Click += async (_, __) => await OpenLedgerAsync();

        var btnDelete = new Button { Text = "🗑 Deactivate", Width = 130, Height = 38 };
        AppTheme.StyleDangerButton(btnDelete);
        btnDelete.Click += async (s, e) => await BtnDeleteAsync();

        actionPanel.Controls.Add(btnAdd);
        actionPanel.Controls.Add(btnEdit);
        actionPanel.Controls.Add(btnLedger);
        actionPanel.Controls.Add(btnDelete);

        rootTable.Controls.Add(headerPanel, 0, 0);
        rootTable.Controls.Add(toolContainer, 0, 1);
        rootTable.Controls.Add(_grid, 0, 2);
        rootTable.Controls.Add(actionPanel, 0, 3);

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

    private void Grid_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex < 0 || e.RowIndex >= _grid.Rows.Count) return;

        if (e.ColumnIndex == _grid.Columns["CommissionRate"].Index && e.Value != null)
        {
            e.CellStyle!.Font = AppTheme.FontBodyBold;
            e.CellStyle.ForeColor = AppTheme.AccentPrimary;
        }
        else if (e.ColumnIndex == _grid.Columns["Status"].Index && e.Value != null)
        {
            string status = e.Value.ToString() ?? "";
            e.CellStyle!.Font = AppTheme.FontBodyBold;
            e.CellStyle.ForeColor = status.Equals("Active", StringComparison.OrdinalIgnoreCase)
                ? AppTheme.AccentSuccess
                : AppTheme.AccentDanger;
        }
    }

    public async Task LoadAsync()
    {
        if (_isLoading) return;
        _isLoading = true;

        try
        {
            _allSalesmen = (await _salesmanService.GetAllAsync()).ToList();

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
            UIHelper.ShowError($"Failed to load salesmen: {ex.Message}");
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
            var term = _txtSearch?.Text?.Trim().ToLower() ?? "";
            var filtered = string.IsNullOrEmpty(term)
                ? _allSalesmen
                : _allSalesmen.Where(s =>
                    s.Name.ToLower().Contains(term) ||
                    (s.Phone?.ToLower().Contains(term) ?? false) ||
                    (s.Email?.ToLower().Contains(term) ?? false)
                ).ToList();

            _grid.Rows.Clear();
            foreach (var s in filtered)
            {
                _grid.Rows.Add(
                    s.Id,
                    s.Name,
                    string.IsNullOrWhiteSpace(s.Phone) ? "—" : s.Phone,
                    string.IsNullOrWhiteSpace(s.Email) ? "—" : s.Email,
                    POSBilling.Business.Helpers.CommissionCalculator.FormatRateDisplay(s.CommissionRate, s.CommissionBasis),
                    UIHelper.FormatCurrency(s.MonthlySalary),
                    s.SalesCount.ToString("N0"),
                    s.IsActive ? "Active" : "Inactive"
                );
            }

            _lblTotalCount.Text = _allSalesmen.Count.ToString("N0");
            _lblActiveCount.Text = _allSalesmen.Count(s => s.IsActive).ToString("N0");
            _lblTotalSalesLogged.Text = _allSalesmen.Sum(s => s.SalesCount).ToString("N0");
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
        using var dlg = new SalesmanEditForm(_serviceProvider);
        if (dlg.ShowDialog(this) == DialogResult.OK)
            _ = LoadAsync();
    }

    private async Task OpenLedgerAsync()
    {
        int? selectedId = null;
        if (_grid.CurrentRow != null && _grid.CurrentRow.Cells["Id"].Value is int id)
            selectedId = id;

        using var dlg = new SalesmanLedgerForm(_serviceProvider, selectedId);
        dlg.ShowDialog(this);
        await LoadAsync();
    }

    private void BtnEdit_Click(object? sender, EventArgs e)
    {
        if (_grid.CurrentRow is null)
        {
            UIHelper.ShowWarning("Please select a salesman to edit.");
            return;
        }
        var id = (int)_grid.CurrentRow.Cells["Id"].Value;
        using var dlg = new SalesmanEditForm(_serviceProvider, id);
        if (dlg.ShowDialog(this) == DialogResult.OK)
            _ = LoadAsync();
    }

    private async Task BtnDeleteAsync()
    {
        if (_grid.CurrentRow is null)
        {
            UIHelper.ShowWarning("Please select a salesman to deactivate.");
            return;
        }
        var id   = (int)_grid.CurrentRow.Cells["Id"].Value;
        var name = (string)_grid.CurrentRow.Cells["Name"].Value;
        if (!UIHelper.Confirm($"Are you sure you want to deactivate salesman '{name}'?", "Deactivate Salesman")) return;
        try 
        { 
            await _salesmanService.DeleteAsync(id); 
            UIHelper.ShowSuccess($"Salesman '{name}' deactivated successfully.");
            await LoadAsync(); 
        }
        catch (Exception ex) 
        { 
            UIHelper.ShowError($"Action failed: {ex.Message}"); 
        }
    }
}
