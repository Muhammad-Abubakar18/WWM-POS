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

namespace POSBilling.Desktop.Forms.Brands;

public sealed class BrandListForm : Form
{
    private readonly IServiceProvider _serviceProvider;
    private readonly IBrandService _brandService;

    private TextBox _txtSearch = null!;
    private DataGridView _grid = null!;
    private Label _lblTotalBrands = null!;
    private Label _lblTotalProducts = null!;
    private List<BrandDto> _allBrands = new();
    private bool _isLoading = false;

    public BrandListForm(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
        _brandService = serviceProvider.GetRequiredService<IBrandService>();

        InitializeComponent();
    }

    private void InitializeComponent()
    {
        Text = "Walk & Wear Mall — Brand Catalog Management";
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(1100, 720);
        MinimumSize = new Size(950, 600);
        BackColor = AppTheme.BackgroundDark;
        ForeColor = AppTheme.TextPrimary;
        Font = AppTheme.FontBody;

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
        var header = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 6) };
        var lblTitle = new Label
        {
            Text = "🏷️ Sports Brand Management",
            Font = AppTheme.FontTitle,
            ForeColor = AppTheme.TextPrimary,
            Location = new Point(0, 0),
            AutoSize = true
        };
        var lblSubtitle = new Label
        {
            Text = "Manage international and local sports equipment brands (Nike, Adidas, Puma, Wilson, Yonex, etc.).",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            Location = new Point(0, 32),
            AutoSize = true
        };
        header.Controls.Add(lblTitle);
        header.Controls.Add(lblSubtitle);

        // ── 2. KPI Stats & Filter Toolbar ────────────────────────────
        var toolContainer = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 8) };

        _lblTotalBrands = new Label();
        var cardTotal = BuildStatCard("Registered Brands", "🏷️", AppTheme.AccentPrimary, _lblTotalBrands);
        cardTotal.Location = new Point(0, 0);
        cardTotal.Size = new Size(180, 66);

        _lblTotalProducts = new Label();
        var cardProducts = BuildStatCard("Linked Products", "📦", AppTheme.AccentSuccess, _lblTotalProducts);
        cardProducts.Location = new Point(190, 0);
        cardProducts.Size = new Size(180, 66);

        // Search & Refresh (Right)
        var pnlRight = new FlowLayoutPanel
        {
            Location = new Point(400, 10),
            Height = 56,
            FlowDirection = FlowDirection.LeftToRight,
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            AutoSize = true
        };

        _txtSearch = new TextBox { Width = 260, Font = AppTheme.FontBody };
        var pnlSearch = AppTheme.WrapInputPanel(_txtSearch, "🔍 Search brands, country...");
        pnlSearch.Width = 260;
        _txtSearch.TextChanged += (s, e) => FilterBrands();

        var btnRefresh = new Button { Text = "🔄 Refresh", Width = 95, Height = 40 };
        AppTheme.StyleSecondaryButton(btnRefresh);
        btnRefresh.Click += async (s, e) => await LoadAsync();

        pnlRight.Controls.Add(pnlSearch);
        pnlRight.Controls.Add(btnRefresh);

        toolContainer.Controls.Add(cardTotal);
        toolContainer.Controls.Add(cardProducts);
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
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Name", HeaderText = "Brand Name", FillWeight = 160 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Country", HeaderText = "Country of Origin", FillWeight = 120 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Description", HeaderText = "Description / Category Focus", FillWeight = 220 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "ProductCount", HeaderText = "Products Linked", FillWeight = 100 });

        _grid.CellFormatting += Grid_CellFormatting;
        _grid.CellDoubleClick += (s, e) => BtnEdit_Click(s, e);

        // ── 4. Action Buttons Bar ────────────────────────────────────
        var actionPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            Padding = new Padding(0, 6, 0, 0)
        };

        var btnAdd = new Button { Text = "＋ Add Brand", Width = 135, Height = 38 };
        AppTheme.StylePrimaryButton(btnAdd);
        btnAdd.Click += BtnAdd_Click;

        var btnEdit = new Button { Text = "✏ Edit Brand", Width = 125, Height = 38 };
        AppTheme.StyleSecondaryButton(btnEdit);
        btnEdit.Click += BtnEdit_Click;

        var btnDelete = new Button { Text = "🗑 Delete Brand", Width = 135, Height = 38 };
        AppTheme.StyleDangerButton(btnDelete);
        btnDelete.Click += async (s, e) => await BtnDeleteAsync();

        actionPanel.Controls.Add(btnAdd);
        actionPanel.Controls.Add(btnEdit);
        actionPanel.Controls.Add(btnDelete);

        rootTable.Controls.Add(header, 0, 0);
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

        if (e.ColumnIndex == _grid.Columns["ProductCount"].Index && e.Value != null)
        {
            e.CellStyle!.Font = AppTheme.FontBodyBold;
            e.CellStyle.ForeColor = AppTheme.AccentPrimary;
        }
    }

    public async Task LoadAsync()
    {
        if (_isLoading) return;
        _isLoading = true;

        try
        {
            _allBrands = (await _brandService.GetAllAsync()).ToList();

            if (IsHandleCreated && InvokeRequired)
            {
                Invoke(new Action(FilterBrands));
            }
            else
            {
                FilterBrands();
            }
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Failed to load brands: {ex.Message}");
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void FilterBrands()
    {
        void Populate()
        {
            var search = _txtSearch?.Text?.Trim().ToLower() ?? "";

            var filtered = string.IsNullOrEmpty(search)
                ? _allBrands
                : _allBrands.Where(b =>
                    b.Name.ToLower().Contains(search) ||
                    (b.Country?.ToLower().Contains(search) ?? false) ||
                    (b.Description?.ToLower().Contains(search) ?? false)
                ).ToList();

            _grid.Rows.Clear();
            foreach (var b in filtered)
            {
                _grid.Rows.Add(
                    b.Id,
                    b.Name,
                    string.IsNullOrWhiteSpace(b.Country) ? "—" : b.Country,
                    string.IsNullOrWhiteSpace(b.Description) ? "—" : b.Description,
                    b.ProductCount.ToString("N0")
                );
            }

            int totalProducts = _allBrands.Sum(b => b.ProductCount);
            _lblTotalBrands.Text = _allBrands.Count.ToString("N0");
            _lblTotalProducts.Text = totalProducts.ToString("N0");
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
        using var dlg = new BrandEditForm(_serviceProvider);
        if (dlg.ShowDialog(this) == DialogResult.OK)
            _ = LoadAsync();
    }

    private void BtnEdit_Click(object? sender, EventArgs e)
    {
        if (_grid.CurrentRow is null)
        {
            UIHelper.ShowWarning("Please select a brand to edit.");
            return;
        }
        var id = (int)_grid.CurrentRow.Cells["Id"].Value;
        using var dlg = new BrandEditForm(_serviceProvider, id);
        if (dlg.ShowDialog(this) == DialogResult.OK)
            _ = LoadAsync();
    }

    private async Task BtnDeleteAsync()
    {
        if (_grid.CurrentRow is null)
        {
            UIHelper.ShowWarning("Please select a brand to delete.");
            return;
        }
        var id   = (int)_grid.CurrentRow.Cells["Id"].Value;
        var name = (string)_grid.CurrentRow.Cells["Name"].Value;
        if (!UIHelper.Confirm($"Delete brand '{name}'? Products linked to this brand will remain intact.", "Delete Brand")) return;
        try 
        { 
            await _brandService.DeleteAsync(id); 
            UIHelper.ShowSuccess($"Brand '{name}' deleted successfully.");
            await LoadAsync(); 
        }
        catch (Exception ex) 
        { 
            UIHelper.ShowError($"Delete failed: {ex.Message}"); 
        }
    }
}
