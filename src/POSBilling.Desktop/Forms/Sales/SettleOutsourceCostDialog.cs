using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using POSBilling.Business.DTOs;
using POSBilling.Business.Interfaces;
using POSBilling.Desktop.Helpers;

namespace POSBilling.Desktop.Forms.Sales;

public sealed class SettleOutsourceCostDialog : Form
{
    private readonly ISaleService _saleService;
    private readonly OutsourceBillDto _bill;

    private readonly List<ItemCostRow> _rows = new();
    private Panel _pnlTotalSummary = null!;
    private Label _lblTotalSummary = null!;
    private Button _btnSave = null!;
    private Button _btnCancel = null!;
    private Panel _itemsScrollPanel = null!;

    public bool IsUpdated { get; private set; } = false;

    private class ItemCostRow
    {
        public int SaleItemId { get; set; }
        public string ItemName { get; set; } = "";
        public int Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal TotalPrice { get; set; }
        public TextBox TxtSupplier { get; set; } = null!;
        public TextBox TxtUnitCost { get; set; } = null!;
        public Label LblProfit { get; set; } = null!;
        public Label LblMargin { get; set; } = null!;
    }

    public SettleOutsourceCostDialog(ISaleService saleService, OutsourceBillDto bill)
    {
        _saleService = saleService;
        _bill = bill;
        InitializeComponent();
        PopulateItems();
        RecalculateTotals();
    }

    private void InitializeComponent()
    {
        Text = $"Settle Outsource Base Cost — Invoice #{_bill.InvoiceNumber}";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        Size = new Size(950, 680);
        BackColor = AppTheme.BackgroundDark;
        ForeColor = AppTheme.TextPrimary;
        Font = AppTheme.FontBody;

        var mainLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 5,
            Padding = new Padding(24, 18, 24, 18),
            BackColor = AppTheme.BackgroundPanel
        };
        mainLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 68F)); // Row 0: Header
        mainLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 46F)); // Row 1: Banner
        mainLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F)); // Row 2: Items Table Container
        mainLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 52F)); // Row 3: Summary Bar
        mainLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 54F)); // Row 4: Action Buttons

        // Row 0: Header Panel
        var pnlHeader = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0) };

        var lblIcon = new Label
        {
            Text = "🤝",
            Font = new Font("Segoe UI Emoji", 20f),
            Location = new Point(0, 0),
            Size = new Size(38, 38),
            TextAlign = ContentAlignment.MiddleCenter
        };

        var lblHeader = new Label
        {
            Text = $"Settle Base Cost — Inv #{_bill.InvoiceNumber}",
            Font = AppTheme.FontTitle,
            ForeColor = AppTheme.AccentPrimary,
            AutoSize = true,
            Location = new Point(40, 2)
        };

        var lblSubheader = new Label
        {
            Text = $"📅 Date: {_bill.FormattedSaleDate}   |   👤 Customer: {_bill.CustomerName ?? "Walk-in"} ({_bill.CustomerPhone ?? "N/A"})   |   👔 Salesman: {_bill.SalesmanName ?? "Store"}",
            Font = new Font("Segoe UI", 9.5f),
            ForeColor = AppTheme.TextSecondary,
            AutoSize = true,
            Location = new Point(40, 28)
        };

        pnlHeader.Controls.Add(lblIcon);
        pnlHeader.Controls.Add(lblHeader);
        pnlHeader.Controls.Add(lblSubheader);

        // Row 1: Info Banner
        var banner = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(241, 245, 249),
            Padding = new Padding(12, 8, 12, 8),
            Margin = new Padding(0, 0, 0, 6)
        };
        banner.Paint += (s, e) =>
        {
            using var pen = new Pen(Color.FromArgb(226, 232, 240), 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, banner.Width - 1, banner.Height - 1);
        };

        var lblBanner = new Label
        {
            Text = "ℹ️ Enter the actual purchase amount paid to the neighbor shopkeeper for each arranged product to calculate accurate profit margins.",
            Font = new Font("Segoe UI", 9f),
            ForeColor = Color.FromArgb(51, 65, 85),
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };
        banner.Controls.Add(lblBanner);

        // Row 2: Center Items Container (with fixed column header + scrollable item list)
        var itemsTable = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Margin = new Padding(0, 4, 0, 6),
            BackColor = Color.FromArgb(248, 250, 252)
        };
        itemsTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 34F)); // Header Row
        itemsTable.RowStyles.Add(new RowStyle(SizeType.Percent, 100F)); // Scrollable Rows

        // Table Header
        var pnlTableHeader = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(226, 232, 240),
            Margin = new Padding(0)
        };
        var headerFont = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        var headerColor = Color.FromArgb(51, 65, 85);
        var h1 = new Label { Text = "Item Name", Location = new Point(14, 7), Size = new Size(240, 20), Font = headerFont, ForeColor = headerColor };
        var h2 = new Label { Text = "Qty x Sell Price", Location = new Point(260, 7), Size = new Size(130, 20), Font = headerFont, ForeColor = headerColor, TextAlign = ContentAlignment.MiddleRight };
        var h3 = new Label { Text = "Neighbor / Source", Location = new Point(410, 7), Size = new Size(150, 20), Font = headerFont, ForeColor = headerColor };
        var h4 = new Label { Text = "Base Cost (PKR)", Location = new Point(575, 7), Size = new Size(120, 20), Font = headerFont, ForeColor = headerColor, TextAlign = ContentAlignment.MiddleRight };
        var h5 = new Label { Text = "Net Profit", Location = new Point(710, 7), Size = new Size(95, 20), Font = headerFont, ForeColor = headerColor, TextAlign = ContentAlignment.MiddleRight };
        var h6 = new Label { Text = "Margin", Location = new Point(815, 7), Size = new Size(60, 20), Font = headerFont, ForeColor = headerColor, TextAlign = ContentAlignment.MiddleRight };

        pnlTableHeader.Controls.AddRange(new Control[] { h1, h2, h3, h4, h5, h6 });

        _itemsScrollPanel = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            BackColor = Color.FromArgb(248, 250, 252),
            Margin = new Padding(0),
            Padding = new Padding(4)
        };

        itemsTable.Controls.Add(pnlTableHeader, 0, 0);
        itemsTable.Controls.Add(_itemsScrollPanel, 0, 1);

        // Row 3: Summary Bar
        _pnlTotalSummary = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(254, 249, 195),
            Padding = new Padding(14, 10, 14, 10),
            Margin = new Padding(0, 0, 0, 4)
        };
        _pnlTotalSummary.Paint += (s, e) =>
        {
            using var pen = new Pen(Color.FromArgb(226, 232, 240), 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, _pnlTotalSummary.Width - 1, _pnlTotalSummary.Height - 1);
        };

        _lblTotalSummary = new Label
        {
            Text = "Calculating...",
            Font = new Font("Segoe UI", 10f, FontStyle.Bold),
            ForeColor = Color.FromArgb(161, 98, 7),
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };
        _pnlTotalSummary.Controls.Add(_lblTotalSummary);

        // Row 4: Buttons (Right Aligned)
        var btnPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Margin = new Padding(0, 4, 0, 0)
        };

        _btnSave = new Button
        {
            Text = "💾 Save & Settle Profit",
            Size = new Size(230, 42),
            Cursor = Cursors.Hand,
            Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
            Margin = new Padding(0, 4, 0, 0)
        };
        AppTheme.StylePrimaryButton(_btnSave);
        _btnSave.Click += async (s, e) => await SaveCostsAsync();

        _btnCancel = new Button
        {
            Text = "Close",
            Size = new Size(110, 42),
            Cursor = Cursors.Hand,
            Font = new Font("Segoe UI", 10f),
            Margin = new Padding(0, 4, 12, 0)
        };
        AppTheme.StyleSecondaryButton(_btnCancel);
        _btnCancel.Click += (s, e) => { DialogResult = IsUpdated ? DialogResult.OK : DialogResult.Cancel; Close(); };

        btnPanel.Controls.Add(_btnSave);
        btnPanel.Controls.Add(_btnCancel);

        mainLayout.Controls.Add(pnlHeader, 0, 0);
        mainLayout.Controls.Add(banner, 0, 1);
        mainLayout.Controls.Add(itemsTable, 0, 2);
        mainLayout.Controls.Add(_pnlTotalSummary, 0, 3);
        mainLayout.Controls.Add(btnPanel, 0, 4);

        Controls.Add(mainLayout);
    }

    private void PopulateItems()
    {
        if (_itemsScrollPanel == null) return;

        _itemsScrollPanel.Controls.Clear();
        _rows.Clear();

        int rowY = 4;
        foreach (var item in _bill.OutsourceItems)
        {
            var pnlRow = new Panel
            {
                Location = new Point(4, rowY),
                Size = new Size(875, 54),
                BackColor = Color.White,
                Padding = new Padding(6)
            };
            pnlRow.Paint += (s, e) =>
            {
                using var pen = new Pen(Color.FromArgb(226, 232, 240), 1f);
                e.Graphics.DrawRectangle(pen, 0, 0, pnlRow.Width - 1, pnlRow.Height - 1);
            };

            var lblName = new Label
            {
                Text = item.ItemName,
                Location = new Point(10, 14),
                Size = new Size(240, 24),
                Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42),
                AutoEllipsis = true
            };

            var lblPrice = new Label
            {
                Text = $"{item.Quantity}x @ PKR {item.UnitPrice:N0}\n(Total: PKR {item.TotalPrice:N0})",
                Location = new Point(255, 8),
                Size = new Size(135, 38),
                Font = new Font("Segoe UI", 9f),
                ForeColor = Color.FromArgb(71, 85, 105),
                TextAlign = ContentAlignment.TopRight
            };

            var txtSupplier = new TextBox
            {
                Text = item.SupplierName ?? "",
                Location = new Point(405, 12),
                Size = new Size(150, 28),
                Font = new Font("Segoe UI", 10f),
                BackColor = AppTheme.BackgroundInput,
                ForeColor = AppTheme.TextPrimary,
                BorderStyle = BorderStyle.FixedSingle
            };

            var txtUnitCost = new TextBox
            {
                Text = item.UnitCost > 0 ? item.UnitCost.ToString("N0") : "",
                Location = new Point(570, 12),
                Size = new Size(120, 28),
                Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
                BackColor = Color.FromArgb(248, 250, 252),
                ForeColor = Color.FromArgb(15, 23, 42),
                BorderStyle = BorderStyle.FixedSingle,
                TextAlign = HorizontalAlignment.Right
            };

            var lblProfit = new Label
            {
                Text = "PKR 0",
                Location = new Point(705, 14),
                Size = new Size(95, 24),
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                ForeColor = Color.FromArgb(22, 163, 74),
                TextAlign = ContentAlignment.MiddleRight
            };

            var lblMargin = new Label
            {
                Text = "0%",
                Location = new Point(810, 14),
                Size = new Size(60, 24),
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                ForeColor = Color.FromArgb(71, 85, 105),
                TextAlign = ContentAlignment.MiddleRight
            };

            var rowObj = new ItemCostRow
            {
                SaleItemId = item.SaleItemId,
                ItemName = item.ItemName,
                Quantity = item.Quantity,
                UnitPrice = item.UnitPrice,
                TotalPrice = item.TotalPrice,
                TxtSupplier = txtSupplier,
                TxtUnitCost = txtUnitCost,
                LblProfit = lblProfit,
                LblMargin = lblMargin
            };

            txtUnitCost.TextChanged += (s, e) => RecalculateTotals();

            pnlRow.Controls.AddRange(new Control[] { lblName, lblPrice, txtSupplier, txtUnitCost, lblProfit, lblMargin });
            _itemsScrollPanel.Controls.Add(pnlRow);
            _rows.Add(rowObj);

            rowY += 60;
        }
    }

    private void RecalculateTotals()
    {
        decimal totalRevenue = 0m;
        decimal totalCost = 0m;

        foreach (var r in _rows)
        {
            totalRevenue += r.TotalPrice;
            decimal.TryParse(r.TxtUnitCost.Text.Trim(), out var unitCost);
            decimal itemCost = unitCost * r.Quantity;
            totalCost += itemCost;

            decimal profit = r.TotalPrice - itemCost;
            decimal margin = r.TotalPrice > 0 ? (profit / r.TotalPrice) * 100m : 0m;

            if (unitCost > 0)
            {
                r.LblProfit.Text = profit >= 0 ? $"PKR {profit:N0}" : $"-PKR {Math.Abs(profit):N0}";
                r.LblProfit.ForeColor = profit >= 0 ? Color.FromArgb(22, 163, 74) : Color.FromArgb(220, 38, 38);
                r.LblMargin.Text = $"{margin:F1}%";
                r.LblMargin.ForeColor = profit >= 0 ? Color.FromArgb(15, 23, 42) : Color.FromArgb(220, 38, 38);
            }
            else
            {
                r.LblProfit.Text = "⏳ Pending";
                r.LblProfit.ForeColor = Color.FromArgb(217, 119, 6);
                r.LblMargin.Text = "—";
                r.LblMargin.ForeColor = Color.FromArgb(148, 163, 184);
            }
        }

        decimal netProfit = totalRevenue - totalCost;
        decimal netMargin = totalRevenue > 0 ? (netProfit / totalRevenue) * 100m : 0m;

        bool hasPending = _rows.Any(r => !decimal.TryParse(r.TxtUnitCost.Text.Trim(), out var c) || c <= 0);

        if (!hasPending)
        {
            _pnlTotalSummary.BackColor = Color.FromArgb(240, 253, 244); // Soft Green
            _lblTotalSummary.Text = $"✓ ALL COSTS SETTLED  |  Total Revenue: PKR {totalRevenue:N0}   •   Total Cost: PKR {totalCost:N0}   •   💎 Net Profit: PKR {netProfit:N0} ({netMargin:F1}% Margin)";
            _lblTotalSummary.ForeColor = Color.FromArgb(21, 128, 61);
        }
        else
        {
            _pnlTotalSummary.BackColor = Color.FromArgb(254, 249, 195); // Soft Amber
            _lblTotalSummary.Text = $"⏳ AWAITING BASE COST  |  Total Revenue: PKR {totalRevenue:N0}   •   Total Cost Entered: PKR {totalCost:N0}   •   Estimated Profit: PKR {netProfit:N0}";
            _lblTotalSummary.ForeColor = Color.FromArgb(161, 98, 7);
        }
        _pnlTotalSummary.Invalidate();
    }

    private async Task SaveCostsAsync()
    {
        var settleItems = new List<SettleOutsourceItemDto>();

        foreach (var r in _rows)
        {
            if (!decimal.TryParse(r.TxtUnitCost.Text.Trim(), out var unitCost) || unitCost <= 0)
            {
                UIHelper.ShowWarning($"Please enter a valid base cost greater than 0 for '{r.ItemName}'.");
                r.TxtUnitCost.Focus();
                return;
            }

            settleItems.Add(new SettleOutsourceItemDto(
                SaleItemId: r.SaleItemId,
                UnitCost: unitCost,
                SupplierName: string.IsNullOrWhiteSpace(r.TxtSupplier.Text) ? null : r.TxtSupplier.Text.Trim()
            ));
        }

        try
        {
            _btnSave.Enabled = false;
            var success = await _saleService.SettleAllOutsourceCostsForSaleAsync(_bill.SaleId, settleItems);
            if (success)
            {
                IsUpdated = true;
                UIHelper.ShowSuccess($"Outsource costs for Invoice #{_bill.InvoiceNumber} settled successfully!\nThis bill is now fully finalized and updated across Sales History and Profit reports.");
                DialogResult = DialogResult.OK;
                Close();
            }
            else
            {
                UIHelper.ShowError("Failed to update outsource costs. The record may not exist.");
            }
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Error saving outsource costs: {ex.Message}");
        }
        finally
        {
            _btnSave.Enabled = true;
        }
    }
}
