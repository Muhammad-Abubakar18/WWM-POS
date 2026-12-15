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

namespace POSBilling.Desktop.Forms.Categories;

public sealed class CategoryListForm : Form
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ICategoryService _categoryService;

    private TextBox _txtSearch = null!;
    private DataGridView _grid = null!;
    private Label _lblTotalCount = null!;
    private Label _lblActiveCount = null!;
    private Label _lblTotalProductsCount = null!;
    private List<CategoryDto> _allCategories = new();
    private bool _isLoading = false;

    public CategoryListForm(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
        _categoryService = serviceProvider.GetRequiredService<ICategoryService>();

        InitializeComponent();
    }

    private void InitializeComponent()
    {
        Text = "Walk & Wear Mall — Category Management";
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
            Text = "🏷️ Category Management",
            Font = AppTheme.FontTitle,
            ForeColor = AppTheme.TextPrimary,
            Location = new Point(0, 0),
            AutoSize = true
        };
        var lblSubtitle = new Label
        {
            Text = "Organize sports equipment, apparel, and footwear categories for fast POS billing lookup.",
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
        var cardTotal = BuildStatCard("Categories", "🏷️", AppTheme.AccentPrimary, _lblTotalCount);
        cardTotal.Location = new Point(0, 0);
        cardTotal.Size = new Size(170, 66);

        _lblActiveCount = new Label();
        var cardActive = BuildStatCard("Active", "✓", AppTheme.AccentSuccess, _lblActiveCount);
        cardActive.Location = new Point(180, 0);
        cardActive.Size = new Size(170, 66);

        _lblTotalProductsCount = new Label();
        var cardProducts = BuildStatCard("Assigned Products", "📦", Color.FromArgb(234, 88, 12), _lblTotalProductsCount);
        cardProducts.Location = new Point(360, 0);
        cardProducts.Size = new Size(190, 66);

        // Search & Refresh (Right)
        var pnlRight = new FlowLayoutPanel
        {
            Location = new Point(560, 10),
            Height = 56,
            FlowDirection = FlowDirection.LeftToRight,
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            AutoSize = true
        };

        _txtSearch = new TextBox { Width = 260, Font = AppTheme.FontBody };
        var pnlSearch = AppTheme.WrapInputPanel(_txtSearch, "🔍 Search categories...");
        pnlSearch.Width = 260;
        _txtSearch.TextChanged += (s, e) => FilterGrid();

        var btnRefresh = new Button { Text = "🔄 Refresh", Width = 100, Height = 40 };
        AppTheme.StyleSecondaryButton(btnRefresh);
        btnRefresh.Click += async (s, e) => await LoadCategoriesAsync();

        pnlRight.Controls.Add(pnlSearch);
        pnlRight.Controls.Add(btnRefresh);

        toolContainer.Controls.Add(cardTotal);
        toolContainer.Controls.Add(cardActive);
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
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Name", HeaderText = "Category Name", FillWeight = 180 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Description", HeaderText = "Description", FillWeight = 250 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "ProductCount", HeaderText = "Product Count", FillWeight = 100 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Status", HeaderText = "Status", FillWeight = 90 });

        _grid.CellFormatting += Grid_CellFormatting;
        _grid.CellDoubleClick += (s, e) => EditSelectedAsync();

        // ── 4. Action Buttons Bar ────────────────────────────────────
        var actionPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            Padding = new Padding(0, 6, 0, 0)
        };

        var btnAdd = new Button { Text = "＋ Add Category", Width = 145, Height = 38 };
        AppTheme.StylePrimaryButton(btnAdd);
        btnAdd.Click += (s, e) => OpenEditorAsync();

        var btnEdit = new Button { Text = "✏ Edit Category", Width = 135, Height = 38 };
        AppTheme.StyleSecondaryButton(btnEdit);
        btnEdit.Click += (s, e) => EditSelectedAsync();

        var btnDelete = new Button { Text = "🗑 Delete", Width = 110, Height = 38 };
        AppTheme.StyleDangerButton(btnDelete);
        btnDelete.Click += async (s, e) => await DeleteSelectedAsync();

        actionPanel.Controls.Add(btnAdd);
        actionPanel.Controls.Add(btnEdit);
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

        if (e.ColumnIndex == _grid.Columns["ProductCount"].Index && e.Value != null)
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

    public async Task LoadCategoriesAsync()
    {
        if (_isLoading) return;
        _isLoading = true;

        try
        {
            _allCategories = (await _categoryService.GetAllAsync()).ToList();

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
            UIHelper.ShowError($"Failed to load categories: {ex.Message}");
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
                ? _allCategories
                : _allCategories.Where(c =>
                    c.Name.ToLower().Contains(term) ||
                    (c.Description?.ToLower().Contains(term) ?? false)
                ).ToList();

            _grid.Rows.Clear();
            foreach (var c in filtered)
            {
                _grid.Rows.Add(
                    c.Id,
                    c.Name,
                    string.IsNullOrWhiteSpace(c.Description) ? "—" : c.Description,
                    c.ProductCount.ToString("N0"),
                    c.IsActive ? "Active" : "Inactive"
                );
            }

            _lblTotalCount.Text = _allCategories.Count.ToString("N0");
            _lblActiveCount.Text = _allCategories.Count(c => c.IsActive).ToString("N0");
            _lblTotalProductsCount.Text = _allCategories.Sum(c => c.ProductCount).ToString("N0");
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

    private void OpenEditorAsync(int? categoryId = null)
    {
        using var editor = new CategoryEditForm(_serviceProvider, categoryId);
        if (editor.ShowDialog(this) == DialogResult.OK)
        {
            _ = LoadCategoriesAsync();
        }
    }

    private void EditSelectedAsync()
    {
        if (_grid.CurrentRow is null)
        {
            UIHelper.ShowWarning("Please select a category to edit.");
            return;
        }
        var id = (int)_grid.CurrentRow.Cells["Id"].Value;
        OpenEditorAsync(id);
    }

    private async Task DeleteSelectedAsync()
    {
        if (_grid.CurrentRow is null)
        {
            UIHelper.ShowWarning("Please select a category to delete.");
            return;
        }
        var id = (int)_grid.CurrentRow.Cells["Id"].Value;
        var name = (string)_grid.CurrentRow.Cells["Name"].Value;

        if (!UIHelper.Confirm($"Are you sure you want to delete category '{name}'? Products in this category will remain intact.", "Delete Category"))
            return;

        try
        {
            await _categoryService.DeleteAsync(id);
            UIHelper.ShowSuccess($"Category '{name}' deleted successfully.");
            await LoadCategoriesAsync();
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Delete failed: {ex.Message}");
        }
    }
}
