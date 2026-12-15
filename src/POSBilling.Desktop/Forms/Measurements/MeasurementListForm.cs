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

namespace POSBilling.Desktop.Forms.Measurements;

public sealed class MeasurementListForm : Form
{
    private readonly IServiceProvider _serviceProvider;
    private readonly IUnitOfMeasureService _unitService;

    private TextBox _txtSearch = null!;
    private DataGridView _grid = null!;
    private Label _lblTotalUnits = null!;
    private Label _lblTotalProducts = null!;
    private List<UnitOfMeasureDto> _allUnits = new();
    private bool _isLoading = false;

    public MeasurementListForm(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
        _unitService = serviceProvider.GetRequiredService<IUnitOfMeasureService>();

        InitializeComponent();
    }

    private void InitializeComponent()
    {
        Text = "Walk & Wear Mall — Measurement Categories & Units";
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
            Text = "📏 Units of Measurement & Categories",
            Font = AppTheme.FontTitle,
            ForeColor = AppTheme.TextPrimary,
            Location = new Point(0, 0),
            AutoSize = true
        };
        var lblSubtitle = new Label
        {
            Text = "Configure custom measurement categories and units (Kg, Ft, Pcs, Meter, Grams, Box) used in product creation & billing.",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            Location = new Point(0, 32),
            AutoSize = true
        };
        header.Controls.Add(lblTitle);
        header.Controls.Add(lblSubtitle);

        // ── 2. KPI Stats & Filter Toolbar ────────────────────────────
        var toolContainer = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 8) };

        _lblTotalUnits = new Label();
        var cardTotal = BuildStatCard("Registered Units", "📏", AppTheme.AccentPrimary, _lblTotalUnits);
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
        var pnlSearch = AppTheme.WrapInputPanel(_txtSearch, "🔍 Search measurement units...");
        pnlSearch.Width = 260;
        _txtSearch.TextChanged += (s, e) => FilterUnits();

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

        _grid.Columns.AddRange(new DataGridViewColumn[]
        {
            new DataGridViewTextBoxColumn { Name = "Id", HeaderText = "ID", FillWeight = 35, Visible = false },
            new DataGridViewTextBoxColumn { Name = "Name", HeaderText = "Measurement Name", FillWeight = 130 },
            new DataGridViewTextBoxColumn { Name = "Symbol", HeaderText = "Symbol / Code", FillWeight = 70 },
            new DataGridViewTextBoxColumn { Name = "Description", HeaderText = "Usage Description", FillWeight = 200 },
            new DataGridViewTextBoxColumn { Name = "Products", HeaderText = "Products Using Unit", FillWeight = 85 },
            new DataGridViewTextBoxColumn { Name = "Status", HeaderText = "Status", FillWeight = 55 }
        });

        _grid.CellDoubleClick += async (s, e) =>
        {
            if (e.RowIndex >= 0) await EditSelectedAsync();
        };

        // ── 4. Bottom Action Buttons ─────────────────────────────────
        var actionPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(0, 6, 0, 0)
        };

        var btnAdd = new Button { Text = "＋ Add Measurement Unit", Width = 200, Height = 40 };
        AppTheme.StylePrimaryButton(btnAdd);
        btnAdd.Click += async (s, e) => await AddNewAsync();

        var btnEdit = new Button { Text = "✏ Edit Unit", Width = 120, Height = 40 };
        AppTheme.StyleSecondaryButton(btnEdit);
        btnEdit.Click += async (s, e) => await EditSelectedAsync();

        var btnDelete = new Button { Text = "🗑 Delete Unit", Width = 130, Height = 40 };
        AppTheme.StyleDangerButton(btnDelete);
        btnDelete.Click += async (s, e) => await DeleteSelectedAsync();

        actionPanel.Controls.Add(btnAdd);
        actionPanel.Controls.Add(btnEdit);
        actionPanel.Controls.Add(btnDelete);

        rootTable.Controls.Add(header, 0, 0);
        rootTable.Controls.Add(toolContainer, 0, 1);
        rootTable.Controls.Add(_grid, 0, 2);
        rootTable.Controls.Add(actionPanel, 0, 3);

        Controls.Add(rootTable);

        Load += async (s, e) => await LoadAsync();
    }

    public async Task LoadAsync()
    {
        if (_isLoading) return;
        _isLoading = true;

        try
        {
            _allUnits = (await _unitService.GetAllAsync()).ToList();

            _lblTotalUnits.Text = _allUnits.Count.ToString("N0");
            _lblTotalProducts.Text = _allUnits.Sum(u => u.ProductCount).ToString("N0");

            FilterUnits();
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Failed to load measurement units: {ex.Message}");
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void FilterUnits()
    {
        var term = _txtSearch.Text.Trim().ToLower();
        var filtered = string.IsNullOrWhiteSpace(term)
            ? _allUnits
            : _allUnits.Where(u =>
                u.Name.ToLower().Contains(term) ||
                (u.Symbol?.ToLower().Contains(term) ?? false) ||
                (u.Description?.ToLower().Contains(term) ?? false)
            ).ToList();

        _grid.Rows.Clear();
        foreach (var u in filtered)
        {
            int rowIdx = _grid.Rows.Add(
                u.Id,
                u.Name,
                u.Symbol ?? "—",
                u.Description ?? "—",
                $"{u.ProductCount} product(s)",
                u.IsActive ? "Active" : "Inactive"
            );
            _grid.Rows[rowIdx].Tag = u;
        }
    }

    private async Task AddNewAsync()
    {
        using var editForm = new MeasurementEditForm(_serviceProvider);
        if (editForm.ShowDialog(this) == DialogResult.OK)
        {
            await LoadAsync();
        }
    }

    private async Task EditSelectedAsync()
    {
        if (_grid.SelectedRows.Count == 0)
        {
            UIHelper.ShowWarning("Please select a measurement unit to edit.");
            return;
        }

        if (_grid.SelectedRows[0].Tag is UnitOfMeasureDto unit)
        {
            using var editForm = new MeasurementEditForm(_serviceProvider, unit.Id);
            if (editForm.ShowDialog(this) == DialogResult.OK)
            {
                await LoadAsync();
            }
        }
    }

    private async Task DeleteSelectedAsync()
    {
        if (_grid.SelectedRows.Count == 0)
        {
            UIHelper.ShowWarning("Please select a measurement unit to delete.");
            return;
        }

        if (_grid.SelectedRows[0].Tag is UnitOfMeasureDto unit)
        {
            if (unit.ProductCount > 0)
            {
                var prompt = MessageBox.Show(
                    $"Measurement unit '{unit.Name}' ({unit.Symbol}) is currently linked to {unit.ProductCount} active product(s).\n\nAre you sure you want to deactivate/delete it?",
                    "Confirm Unit Deactivation",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning);

                if (prompt != DialogResult.Yes) return;
            }
            else
            {
                var prompt = MessageBox.Show(
                    $"Are you sure you want to delete measurement unit '{unit.Name}' ({unit.Symbol})?",
                    "Confirm Deletion",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);

                if (prompt != DialogResult.Yes) return;
            }

            try
            {
                await _unitService.DeleteAsync(unit.Id);
                UIHelper.ShowSuccess($"Measurement unit '{unit.Name}' removed successfully.");
                await LoadAsync();
            }
            catch (Exception ex)
            {
                UIHelper.ShowError($"Failed to delete unit: {ex.Message}");
            }
        }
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
}
