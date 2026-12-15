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
using POSBilling.Desktop.Helpers;

namespace POSBilling.Desktop.Forms.Inventory;

public sealed class InventoryHistoryForm : Form
{
    private readonly IInventoryService _inventoryService;
    private readonly int _productId;
    private readonly string _productName;

    private DataGridView _grid = null!;
    private Label _lblRecordCount = null!;
    private Button _btnDeleteSelected = null!;
    private Button _btnClearAll = null!;
    private List<InventoryDto> _currentHistory = new();

    public InventoryHistoryForm(IServiceProvider serviceProvider, int productId, string? productName = null)
    {
        _inventoryService = serviceProvider.GetRequiredService<IInventoryService>();
        _productId = productId;
        _productName = productName ?? "Product";

        InitializeComponent();
        Load += async (s, e) => await LoadHistoryAsync();
    }

    private void InitializeComponent()
    {
        Text = string.IsNullOrWhiteSpace(_productName)
            ? "Walk & Wear Mall — Stock Movement History"
            : $"Walk & Wear Mall — Movement History: {_productName}";
        Size = new Size(920, 560);
        MinimumSize = new Size(800, 450);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = AppTheme.BackgroundDark;
        ForeColor = AppTheme.TextPrimary;
        Font = AppTheme.FontBody;

        var rootTable = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Padding = new Padding(16),
            Margin = new Padding(0),
            BackColor = AppTheme.BackgroundDark
        };
        rootTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 68F)); // Row 0: Header
        rootTable.RowStyles.Add(new RowStyle(SizeType.Percent, 100F)); // Row 1: Grid
        rootTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 52F)); // Row 2: Bottom Action Bar

        // ── 1. Header ──
        var headerPanel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.BackgroundPanel,
            Padding = new Padding(14, 10, 14, 10),
            Margin = new Padding(0, 0, 0, 10)
        };
        headerPanel.Paint += (s, e) =>
        {
            using var pen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, headerPanel.Width - 1, headerPanel.Height - 1);
        };

        var headerTable = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 2,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        headerTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 70F));
        headerTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30F));
        headerTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 26F));
        headerTable.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        var lblTitle = new Label
        {
            Text = $"📜 Movement History — {_productName}",
            UseMnemonic = false,
            Font = AppTheme.FontHeading,
            ForeColor = AppTheme.TextPrimary,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };

        var lblSubtitle = new Label
        {
            Text = "Review past inventory audits or delete logs to free up database storage.",
            UseMnemonic = false,
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };

        _lblRecordCount = new Label
        {
            Text = "Loading records...",
            UseMnemonic = false,
            Font = AppTheme.FontBodyBold,
            ForeColor = AppTheme.AccentPrimary,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleRight
        };

        headerTable.Controls.Add(lblTitle, 0, 0);
        headerTable.Controls.Add(_lblRecordCount, 1, 0);
        headerTable.Controls.Add(lblSubtitle, 0, 1);
        headerPanel.Controls.Add(headerTable);

        // ── 2. Grid ──
        _grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            BackgroundColor = AppTheme.BackgroundCard,
            BorderStyle = BorderStyle.None,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            ReadOnly = true,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
            RowHeadersVisible = false,
            EnableHeadersVisualStyles = false,
            GridColor = AppTheme.BorderDefault,
            RowTemplate = { Height = 36 },
            ColumnHeadersHeight = 36,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = AppTheme.NavyPrimary,
                ForeColor = AppTheme.SecondaryBackground,
                SelectionBackColor = AppTheme.NavyPrimary,
                SelectionForeColor = AppTheme.SecondaryBackground,
                Font = AppTheme.FontBodyBold,
                Alignment = DataGridViewContentAlignment.MiddleLeft,
                Padding = new Padding(6, 0, 6, 0)
            },
            DefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = AppTheme.BackgroundCard,
                ForeColor = AppTheme.TextPrimary,
                Font = AppTheme.FontBody,
                SelectionBackColor = AppTheme.AccentPrimary,
                SelectionForeColor = AppTheme.TextOnAccent,
                Padding = new Padding(6, 0, 6, 0)
            }
        };

        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Id", HeaderText = "Id", Visible = false });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Date", HeaderText = "Date & Time", FillWeight = 140, MinimumWidth = 120 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Type", HeaderText = "Movement Type", FillWeight = 110, MinimumWidth = 100 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Qty", HeaderText = "Qty Changed", FillWeight = 90, MinimumWidth = 75, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter } });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Before", HeaderText = "Stock Before", FillWeight = 90, MinimumWidth = 75, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter } });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "After", HeaderText = "Stock After", FillWeight = 90, MinimumWidth = 75, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter } });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Notes", HeaderText = "Reason / Notes", FillWeight = 200, MinimumWidth = 140 });

        _grid.CellFormatting += Grid_CellFormatting;

        // ── 3. Bottom Action Bar ──
        var actionPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            Padding = new Padding(0, 8, 0, 0),
            Margin = new Padding(0)
        };

        _btnDeleteSelected = new Button
        {
            Text = "🗑 Delete Selected Record",
            Width = 200,
            Height = 38,
            Margin = new Padding(0, 0, 10, 0),
            Cursor = Cursors.Hand,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
        };
        AppTheme.StyleDangerButton(_btnDeleteSelected);
        _btnDeleteSelected.Click += async (s, e) => await DeleteSelectedAsync();

        _btnClearAll = new Button
        {
            Text = "🧹 Clear All History",
            Width = 175,
            Height = 38,
            Margin = new Padding(0, 0, 10, 0),
            Cursor = Cursors.Hand,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
        };
        AppTheme.StyleDangerButton(_btnClearAll);
        _btnClearAll.Click += async (s, e) => await ClearAllHistoryAsync();

        var btnClose = new Button
        {
            Text = "Close",
            Width = 110,
            Height = 38,
            Margin = new Padding(0),
            Cursor = Cursors.Hand,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
        };
        AppTheme.StyleSecondaryButton(btnClose);
        btnClose.Click += (s, e) => Close();

        actionPanel.Controls.Add(_btnDeleteSelected);
        actionPanel.Controls.Add(_btnClearAll);
        actionPanel.Controls.Add(btnClose);

        rootTable.Controls.Add(headerPanel, 0, 0);
        rootTable.Controls.Add(_grid, 0, 1);
        rootTable.Controls.Add(actionPanel, 0, 2);

        Controls.Add(rootTable);
    }

    private void Grid_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex < 0 || e.RowIndex >= _grid.Rows.Count) return;

        if (e.ColumnIndex == _grid.Columns["Type"].Index && e.Value != null)
        {
            string type = e.Value.ToString() ?? "";
            e.CellStyle!.Font = AppTheme.FontBodyBold;

            if (type.Equals("StockIn", StringComparison.OrdinalIgnoreCase) || type.Contains("In"))
            {
                e.CellStyle.ForeColor = AppTheme.AccentSuccess;
            }
            else if (type.Equals("StockOut", StringComparison.OrdinalIgnoreCase) || type.Contains("Out"))
            {
                e.CellStyle.ForeColor = Color.FromArgb(239, 68, 68);
            }
            else if (type.Equals("Adjustment", StringComparison.OrdinalIgnoreCase))
            {
                e.CellStyle.ForeColor = AppTheme.AccentPrimary;
            }
        }
    }

    private async Task LoadHistoryAsync()
    {
        try
        {
            var history = await _inventoryService.GetHistoryAsync(_productId);
            _currentHistory = history.OrderByDescending(h => h.CreatedAt).ToList();

            _grid.Rows.Clear();
            foreach (var h in _currentHistory)
            {
                string typeFormatted = h.MovementType switch
                {
                    StockMovementType.StockIn => "Stock In (+)",
                    StockMovementType.StockOut => "Stock Out (-)",
                    StockMovementType.Adjustment => "Adjustment",
                    _ => h.MovementType.ToString()
                };

                _grid.Rows.Add(
                    h.Id,
                    h.CreatedAt.ToString("yyyy-MM-dd hh:mm tt"),
                    typeFormatted,
                    h.Quantity.ToString("N0"),
                    h.StockBefore.ToString("N0"),
                    h.StockAfter.ToString("N0"),
                    string.IsNullOrWhiteSpace(h.Notes) ? "—" : h.Notes
                );
            }

            _lblRecordCount.Text = $"{_currentHistory.Count} total movement record(s)";
            _btnDeleteSelected.Enabled = _currentHistory.Count > 0;
            _btnClearAll.Enabled = _currentHistory.Count > 0;
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Error loading movement history: {ex.Message}");
        }
    }

    private async Task DeleteSelectedAsync()
    {
        if (_grid.SelectedRows.Count == 0)
        {
            UIHelper.ShowWarning("Please select a movement record to delete.");
            return;
        }

        int inventoryId = (int)_grid.SelectedRows[0].Cells["Id"].Value;
        string dateStr = _grid.SelectedRows[0].Cells["Date"].Value?.ToString() ?? "";
        string typeStr = _grid.SelectedRows[0].Cells["Type"].Value?.ToString() ?? "";

        var confirm = MessageBox.Show(
            $"Are you sure you want to delete this movement record ({typeStr} on {dateStr})?\n\n" +
            "• This will free up database storage space.\n" +
            "• The product's current stock count will NOT be affected.\n\n" +
            "Do you wish to proceed?",
            "Confirm Delete Movement Record",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question
        );

        if (confirm != DialogResult.Yes) return;

        try
        {
            bool deleted = await _inventoryService.DeleteHistoryAsync(inventoryId);
            if (deleted)
            {
                UIHelper.ShowSuccess("Movement history record deleted successfully.");
                await LoadHistoryAsync();
            }
            else
            {
                UIHelper.ShowError("Could not delete movement record (it may have already been removed).");
            }
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Failed to delete movement record: {ex.Message}");
        }
    }

    private async Task ClearAllHistoryAsync()
    {
        if (_currentHistory.Count == 0)
        {
            UIHelper.ShowWarning("There are no movement history records to clear.");
            return;
        }

        var confirm = MessageBox.Show(
            $"Are you sure you want to DELETE ALL movement history for '{_productName}' ({_currentHistory.Count} records)?\n\n" +
            "• All past movement audit logs for this product will be permanently purged.\n" +
            "• This will optimize and clean up database space.\n" +
            "• The product's live stock level will remain unchanged.\n\n" +
            "This action cannot be undone. Do you want to proceed?",
            "Confirm Clear All Movement History",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning
        );

        if (confirm != DialogResult.Yes) return;

        try
        {
            int count = await _inventoryService.ClearHistoryAsync(_productId);
            UIHelper.ShowSuccess($"Successfully cleared {count} movement history record(s). Database space optimized.");
            await LoadHistoryAsync();
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Failed to clear movement history: {ex.Message}");
        }
    }
}
