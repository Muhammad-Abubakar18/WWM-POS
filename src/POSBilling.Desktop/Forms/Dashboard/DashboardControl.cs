using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using POSBilling.Business.DTOs;
using POSBilling.Business.Interfaces;
using POSBilling.Common.Helpers;
using POSBilling.Desktop.Helpers;
using LiveChartsCore;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.WinForms;
using LiveChartsCore.SkiaSharpView.Painting;
using SkiaSharp;

namespace POSBilling.Desktop.Forms.Dashboard;

public partial class DashboardControl : UserControl
{
    private readonly ISaleService _saleService;

    // Stat labels
    private Label _lblTodaySales = null!;
    private Label _lblTodayExpense = null!;
    private Label _lblTodayPendingReceived = null!;
    private Label _lblMonthlySales = null!;
    private Label _lblMonthlyNetSales = null!;
    private Label _lblLowStock = null!;
    private Label _lblLowVariants = null!;
    private Label _lblPendingBills = null!;

    // Grids
    private DataGridView _gridRecent = null!;
    private DataGridView _gridLowStockProducts = null!;
    private DataGridView _gridLowStockVariants = null!;
    private DataGridView _gridTopSelling = null!;
    private DataGridView _gridSupplierAlerts = null!;

    // Chart
    private CartesianChart _chartPanel = null!;

    public DashboardControl(ISaleService saleService)
    {
        _saleService = saleService;
        BuildUI();
        Dock = DockStyle.Fill;
    }

    private void BuildUI()
    {
        BackColor = AppTheme.BackgroundDark;
        Padding = new Padding(20, 20, 20, 20);
        AutoScroll = true;

        // Main Scrollable Container Panel
        var rootContainer = new Panel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = Color.Transparent
        };

        // 1. Dashboard Heading
        var lblDash = new Label
        {
            Text = "📊 Executive Dashboard",
            Font = AppTheme.FontTitle,
            ForeColor = AppTheme.TextPrimary,
            BackColor = Color.Transparent,
            AutoSize = true,
            Location = new Point(0, 0)
        };
        
        var lblDate = new Label
        {
            Text = DateTime.Now.ToString("dddd, MMMM dd, yyyy  •  Real-time POS Operations"),
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            BackColor = Color.Transparent,
            AutoSize = true,
            Location = new Point(0, 26)
        };

        var headerPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 55,
            BackColor = Color.Transparent,
            Margin = new Padding(0, 0, 0, 8)
        };
        headerPanel.Controls.AddRange(new Control[] { lblDash, lblDate });

        var storageReport = StorageHealthHelper.GetStorageReport();
        var btnStorageBadge = new Button
        {
            Text = $"💾  Storage: {storageReport.FormattedFree} ({storageReport.StatusBadge})",
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            ForeColor = storageReport.Status == StorageHealthStatus.Critical ? Color.FromArgb(248, 113, 113) :
                        storageReport.Status == StorageHealthStatus.Warning ? AppTheme.AccentWarning : AppTheme.TextPrimary,
            BackColor = AppTheme.BackgroundCard,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
            Height = 36,
            AutoSize = true,
            Padding = new Padding(12, 0, 12, 0),
            Anchor = AnchorStyles.Top | AnchorStyles.Right
        };
        btnStorageBadge.FlatAppearance.BorderColor = storageReport.Status == StorageHealthStatus.Critical ? Color.FromArgb(239, 68, 68) :
                                                    storageReport.Status == StorageHealthStatus.Warning ? AppTheme.AccentWarning : AppTheme.BorderDefault;
        btnStorageBadge.Location = new Point(headerPanel.Width - btnStorageBadge.PreferredSize.Width - 10, 8);
        headerPanel.SizeChanged += (s, e) =>
        {
            btnStorageBadge.Left = headerPanel.Width - btnStorageBadge.Width - 10;
        };
        btnStorageBadge.Click += (s, e) =>
        {
            using var dlg = new StorageHealthDialog(_saleService);
            dlg.ShowDialog(this);
            var updated = StorageHealthHelper.GetStorageReport();
            btnStorageBadge.Text = $"💾  Storage: {updated.FormattedFree} ({updated.StatusBadge})";
            btnStorageBadge.Left = headerPanel.Width - btnStorageBadge.Width - 10;
        };
        headerPanel.Controls.Add(btnStorageBadge);

        // 2. 8-Column Responsive Stat Cards Table
        var statsGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 110,
            ColumnCount = 8,
            RowCount = 1,
            BackColor = Color.Transparent,
            Margin = new Padding(0, 0, 0, 16)
        };

        for (int c = 0; c < 8; c++)
        {
            statsGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 12.5F));
        }
        statsGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        _lblTodaySales = new Label();
        _lblTodayExpense = new Label();
        _lblTodayPendingReceived = new Label();
        _lblMonthlySales = new Label();
        _lblMonthlyNetSales = new Label();
        _lblLowStock = new Label();
        _lblLowVariants = new Label();
        _lblPendingBills = new Label();

        var card1 = BuildStatCard("Today's Sales", "₨", AppTheme.AccentPrimary, _lblTodaySales);
        var card2 = BuildStatCard("Today's Expense", "💸", Color.FromArgb(168, 85, 247), _lblTodayExpense);
        var card3 = BuildStatCard("Today Pending Rec.", "💰", Color.FromArgb(20, 184, 166), _lblTodayPendingReceived);
        var card4 = BuildStatCard("Gross Month", "📈", AppTheme.AccentWarning, _lblMonthlySales);
        var card5 = BuildStatCard("Net Month", "💎", AppTheme.AccentSuccess, _lblMonthlyNetSales);
        var card6 = BuildStatCard("Low Stock Products", "📦", Color.FromArgb(239, 68, 68), _lblLowStock);
        var card7 = BuildStatCard("Low Variants", "🎨", Color.FromArgb(249, 115, 22), _lblLowVariants);
        var card8 = BuildStatCard("Pending Bills", "📋", Color.FromArgb(234, 88, 12), _lblPendingBills);

        statsGrid.Controls.Add(card1, 0, 0);
        statsGrid.Controls.Add(card2, 1, 0);
        statsGrid.Controls.Add(card3, 2, 0);
        statsGrid.Controls.Add(card4, 3, 0);
        statsGrid.Controls.Add(card5, 4, 0);
        statsGrid.Controls.Add(card6, 5, 0);
        statsGrid.Controls.Add(card7, 6, 0);
        statsGrid.Controls.Add(card8, 7, 0);

        // 3. 6-Panel Content Grid (3 Rows x 2 Columns, Total Height = 900px)
        var layoutPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 900,
            ColumnCount = 2,
            RowCount = 3,
            BackColor = Color.Transparent,
            Margin = new Padding(0)
        };
        layoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        layoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        layoutPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 300F)); // Row 0: Sales Chart & Recent Transactions
        layoutPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 300F)); // Row 1: Top Selling & Supplier Due Alerts
        layoutPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 300F)); // Row 2: Low Stock Products & Low/Out Variants

        _chartPanel = new CartesianChart
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(0),
            BackColor = AppTheme.BackgroundCard
        };

        _gridRecent = CreateDataGrid();
        _gridTopSelling = CreateDataGrid();
        _gridSupplierAlerts = CreateDataGrid();
        _gridLowStockProducts = CreateDataGrid();
        _gridLowStockVariants = CreateDataGrid();

        // Row 0
        layoutPanel.Controls.Add(CreateSectionPanel("📈  Sales Last 7 Days", _chartPanel), 0, 0);
        layoutPanel.Controls.Add(CreateSectionPanel("🧾  Recent Transactions", _gridRecent), 1, 0);

        // Row 1
        layoutPanel.Controls.Add(CreateSectionPanel("🔥  Top Selling Products", _gridTopSelling), 0, 1);
        layoutPanel.Controls.Add(CreateSectionPanel("📢  Supplier Payment Due Alerts", _gridSupplierAlerts), 1, 1);

        // Row 2: Separated Low Stock Tables
        layoutPanel.Controls.Add(CreateSectionPanel("📦  Low Stock Products (Main Catalog)", _gridLowStockProducts), 0, 2);
        layoutPanel.Controls.Add(CreateSectionPanel("🎨  Low & Out-of-Stock Variants (Colors & Sizes)", _gridLowStockVariants), 1, 2);

        var bottomSpacer = new Panel
        {
            Dock = DockStyle.Top,
            Height = 30,
            BackColor = Color.Transparent
        };

        // Add controls in top-to-bottom docking order
        rootContainer.Controls.Add(bottomSpacer);
        rootContainer.Controls.Add(layoutPanel);
        rootContainer.Controls.Add(statsGrid);
        rootContainer.Controls.Add(headerPanel);

        Controls.Add(rootContainer);
    }

    private Panel CreateSectionPanel(string title, Control content)
    {
        var panel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.BackgroundCard,
            Margin = new Padding(6)
        };
        
        var headerBar = new Panel
        {
            Dock = DockStyle.Top,
            Height = 36,
            BackColor = AppTheme.BackgroundPanel,
            Padding = new Padding(12, 6, 12, 6)
        };

        var lblTitle = new Label
        {
            Text = title,
            Font = AppTheme.FontBodyBold,
            ForeColor = AppTheme.TextPrimary,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };
        headerBar.Controls.Add(lblTitle);

        var contentHolder = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(10),
            BackColor = AppTheme.BackgroundCard
        };
        content.Dock = DockStyle.Fill;
        contentHolder.Controls.Add(content);

        panel.Controls.Add(contentHolder);
        panel.Controls.Add(headerBar);

        // Border painting
        panel.Paint += (s, e) =>
        {
            using var pen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, panel.Width - 1, panel.Height - 1);
        };

        return panel;
    }

    private DataGridView CreateDataGrid()
    {
        return new DataGridView
        {
            Dock = DockStyle.Fill,
            BackgroundColor = AppTheme.BackgroundCard,
            BorderStyle = BorderStyle.None,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            ReadOnly = true,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            EnableHeadersVisualStyles = false,
            ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single,
            GridColor = AppTheme.BorderDefault,
            RowTemplate = { Height = 34 },
            ColumnHeadersHeight = 34,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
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
    }

    private Panel BuildStatCard(string title, string icon, Color accent, Label valueLabel)
    {
        var card = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.BackgroundCard,
            Margin = new Padding(4, 0, 4, 0)
        };

        card.Paint += (s, e) =>
        {
            // Left accent bar
            using var accentBrush = new SolidBrush(accent);
            e.Graphics.FillRectangle(accentBrush, 0, 0, 4, card.Height);

            // Border
            using var borderPen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(borderPen, 0, 0, card.Width - 1, card.Height - 1);
        };

        var lblIcon = new Label
        {
            Text = icon,
            Font = new Font("Segoe UI Emoji", 12f),
            ForeColor = accent,
            BackColor = Color.Transparent,
            AutoSize = true,
            Location = new Point(10, 10)
        };

        valueLabel.Text = "—";
        valueLabel.Font = new Font("Segoe UI", 12.5f, FontStyle.Bold);
        valueLabel.ForeColor = AppTheme.TextPrimary;
        valueLabel.BackColor = Color.Transparent;
        valueLabel.AutoSize = true;
        valueLabel.Location = new Point(10, 38);

        var lblTitle = new Label
        {
            Text = title,
            Font = new Font("Segoe UI", 8.5f),
            ForeColor = AppTheme.TextSecondary,
            BackColor = Color.Transparent,
            AutoSize = true,
            Location = new Point(10, 74)
        };

        card.Controls.AddRange(new Control[] { lblIcon, valueLabel, lblTitle });
        return card;
    }

    public async Task LoadDataAsync()
    {
        try
        {
            var data = await _saleService.GetDashboardDataAsync();

            if (InvokeRequired)
            {
                Invoke(() => UpdateUI(data));
            }
            else
            {
                UpdateUI(data);
            }
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Dashboard load error: {ex.Message}");
        }
    }

    private void UpdateUI(DashboardDto data)
    {
        _lblTodaySales.Text = UIHelper.FormatCurrency(data.TodaySales);
        _lblTodayExpense.Text = UIHelper.FormatCurrency(data.TodayExpense);
        _lblTodayExpense.ForeColor = data.TodayExpense > 0 ? Color.FromArgb(168, 85, 247) : AppTheme.TextPrimary;
        _lblTodayPendingReceived.Text = UIHelper.FormatCurrency(data.TodayPendingReceived);
        _lblTodayPendingReceived.ForeColor = data.TodayPendingReceived > 0 ? Color.FromArgb(20, 184, 166) : AppTheme.TextPrimary;
        _lblMonthlySales.Text = UIHelper.FormatCurrency(data.MonthlySales);
        _lblMonthlyNetSales.Text = UIHelper.FormatCurrency(data.MonthlyNetSales);
        
        _lblLowStock.Text = data.LowStockCount.ToString("N0");
        _lblLowStock.ForeColor = data.LowStockCount > 0 ? Color.FromArgb(239, 68, 68) : AppTheme.AccentSuccess;

        _lblLowVariants.Text = data.LowVariantCount.ToString("N0");
        _lblLowVariants.ForeColor = data.LowVariantCount > 0 ? Color.FromArgb(249, 115, 22) : AppTheme.AccentSuccess;

        _lblPendingBills.Text = data.PendingBillsCount.ToString("N0");
        _lblPendingBills.ForeColor = data.PendingBillsCount > 0 ? Color.FromArgb(234, 88, 12) : AppTheme.TextPrimary;

        // 1. Bind Recent Transactions
        _gridRecent.DataSource = data.RecentTransactions.Select(t => new
        {
            InvoiceNumber = t.InvoiceNumber,
            Date = t.SaleDate.ToString("MMM dd HH:mm"),
            Total = UIHelper.FormatCurrency(t.TotalAmount)
        }).ToList();

        // 2. Bind Top Selling Products
        _gridTopSelling.DataSource = data.TopSellingProducts.Select(p => new
        {
            ProductName = p.ProductName,
            Sold = p.TotalQuantitySold,
            Revenue = UIHelper.FormatCurrency(p.TotalRevenue)
        }).ToList();

        // 3. Bind Supplier Alerts
        _gridSupplierAlerts.DataSource = data.SupplierDueAlerts.Select(s => new
        {
            SupplierName = s.Name,
            SupplierOf = string.IsNullOrWhiteSpace(s.SupplierOf) ? "—" : s.SupplierOf,
            PendingAmount = s.TotalPendingAmountFormatted,
            DueDate = s.DueDateFormatted,
            RemainingDays = s.RemainingDaysText
        }).ToList();

        // 4. Bind Table 1: Low Stock Products (Main Catalog)
        if (data.LowStockProducts != null && data.LowStockProducts.Count > 0)
        {
            _gridLowStockProducts.DataSource = data.LowStockProducts.Select(p => new
            {
                Product = p.Name,
                Stock = p.CurrentStock,
                MinStock = p.MinimumStock,
                Status = p.CurrentStock <= 0 ? "✖ OUT OF STOCK" : $"⚠️ Low Stock ({p.CurrentStock} left)",
                Category = p.CategoryName ?? "—"
            }).ToList();
        }
        else
        {
            _gridLowStockProducts.DataSource = new List<object>
            {
                new { Product = "All Products In Stock", Stock = 0, MinStock = 0, Status = "✓ Optimal", Category = "—" }
            };
        }

        foreach (DataGridViewRow row in _gridLowStockProducts.Rows)
        {
            var st = row.Cells["Status"]?.Value?.ToString() ?? "";
            if (st.Contains("OUT OF STOCK", StringComparison.OrdinalIgnoreCase))
            {
                row.DefaultCellStyle.ForeColor = Color.FromArgb(248, 113, 113); // Red
            }
            else if (st.Contains("Low Stock", StringComparison.OrdinalIgnoreCase))
            {
                row.DefaultCellStyle.ForeColor = Color.FromArgb(251, 191, 36); // Amber
            }
            else if (st.Contains("Optimal", StringComparison.OrdinalIgnoreCase))
            {
                row.DefaultCellStyle.ForeColor = AppTheme.AccentSuccess;
            }
        }

        // 5. Bind Table 2: Low & Out-of-Stock Variants (Colors & Sizes)
        if (data.StockAlerts != null && data.StockAlerts.Count > 0)
        {
            _gridLowStockVariants.DataSource = data.StockAlerts.Select(a => new
            {
                Product = a.ProductName,
                Variant = a.VariantInfo,
                Stock = a.CurrentStock,
                MinThreshold = a.MinimumStock > 0 ? a.MinimumStock.ToString() : "—",
                Status = a.AlertStatus,
                Category = a.CategoryName ?? "—"
            }).ToList();
        }
        else
        {
            _gridLowStockVariants.DataSource = new List<object>
            {
                new { Product = "All Variants In Stock", Variant = "—", Stock = 0, MinThreshold = "—", Status = "✓ Optimal", Category = "—" }
            };
        }

        foreach (DataGridViewRow row in _gridLowStockVariants.Rows)
        {
            var st = row.Cells["Status"]?.Value?.ToString() ?? "";
            if (st.Contains("OUT OF STOCK", StringComparison.OrdinalIgnoreCase))
            {
                row.DefaultCellStyle.ForeColor = Color.FromArgb(248, 113, 113); // Red
            }
            else if (st.Contains("Low Stock", StringComparison.OrdinalIgnoreCase))
            {
                row.DefaultCellStyle.ForeColor = Color.FromArgb(251, 191, 36); // Amber
            }
            else if (st.Contains("Optimal", StringComparison.OrdinalIgnoreCase))
            {
                row.DefaultCellStyle.ForeColor = AppTheme.AccentSuccess;
            }
        }

        // 6. Bind Sales Chart
        var labelPaintColor = AppTheme.IsDarkMode ? new SKColor(232, 220, 200) : new SKColor(31, 42, 68);
        var axisLabelColor = AppTheme.IsDarkMode ? new SKColor(184, 180, 172) : new SKColor(82, 96, 117);
        var gridSepColor = AppTheme.IsDarkMode ? new SKColor(53, 69, 107, 140) : new SKColor(226, 232, 240, 140);
        var barStrokeColor = AppTheme.IsDarkMode ? new SKColor(196, 174, 140) : new SKColor(31, 42, 68);

        _chartPanel.Series = new ISeries[]
        {
            new ColumnSeries<decimal>
            {
                Values = data.SalesGraphData.Select(d => d.Amount).ToArray(),
                Name = "Sales",
                Fill = new SolidColorPaint(new SKColor(232, 220, 200)), // Warm Beige (#E8DCC8)
                Stroke = new SolidColorPaint(barStrokeColor) { StrokeThickness = 1.5f },
                DataLabelsPaint = new SolidColorPaint(labelPaintColor),
                DataLabelsPosition = LiveChartsCore.Measure.DataLabelsPosition.Top
            }
        };

        _chartPanel.XAxes = new[]
        {
            new Axis
            {
                Labels = data.SalesGraphData.Select(d => d.Date.ToString("dd MMM")).ToArray(),
                LabelsPaint = new SolidColorPaint(axisLabelColor),
                SeparatorsPaint = new SolidColorPaint(gridSepColor)
            }
        };

        _chartPanel.YAxes = new[]
        {
            new Axis
            {
                LabelsPaint = new SolidColorPaint(axisLabelColor),
                SeparatorsPaint = new SolidColorPaint(gridSepColor)
            }
        };
    }
}
