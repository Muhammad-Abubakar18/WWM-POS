using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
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

public sealed class SaleDetailsForm : Form
{
    private SaleDto _sale;
    private readonly IServiceProvider? _serviceProvider;

    // Header Controls
    private Label _lblInv = null!;
    private Button _btnCopyInv = null!;
    private FlowLayoutPanel _pnlBadges = null!;
    private FlowLayoutPanel _pnlMetaChips = null!;

    // Grid
    private DataGridView _grid = null!;

    // Summary - Left Side (Metadata & Notes)
    private Label _lblCustomerVal = null!;
    private Label _lblPhoneVal = null!;
    private Label _lblOrderVal = null!;
    private TextBox _txtNotes = null!;

    // Summary - Right Side (Financials)
    private TableLayoutPanel _summaryTable = null!;
    private Label _lblSubTotalVal = null!;
    private Label _lblDiscVal = null!;
    private Label _lblReturnVal = null!;
    private Label _lblTaxVal = null!;
    private Label _lblPrevPendingVal = null!;
    private Label _lblTotalVal = null!;
    private Label _lblPaidVal = null!;
    private Label _lblPendingVal = null!;

    // Action Buttons
    private Button? _btnSettle;
    private Button _btnEdit = null!;
    private Button _btnReprint = null!;
    private Button _btnClose = null!;

    private readonly ToolTip _toolTip = new ToolTip();

    public SaleDetailsForm(SaleDto sale, IServiceProvider? serviceProvider = null)
    {
        _sale = sale;
        _serviceProvider = serviceProvider;
        InitializeComponent();
        PopulateData();
    }

    private void InitializeComponent()
    {
        Text = $"Invoice Details — {_sale.InvoiceNumber}";
        Size = new Size(980, 720);
        MinimumSize = new Size(840, 580);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.Sizable;
        MaximizeBox = true;
        MinimizeBox = false;
        BackColor = AppTheme.BackgroundDark;
        ForeColor = AppTheme.TextPrimary;
        Font = AppTheme.FontBody;
        DoubleBuffered = true;

        if (UIHelper.AppIcon != null)
        {
            Icon = UIHelper.AppIcon;
        }

        var rootTable = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            BackColor = AppTheme.BackgroundDark,
            Padding = new Padding(16, 14, 16, 14),
            Margin = new Padding(0)
        };
        rootTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 92F));  // Row 0: Top Header & Metadata Card
        rootTable.RowStyles.Add(new RowStyle(SizeType.Percent, 100F)); // Row 1: Products DataGridView
        rootTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 225F)); // Row 2: Two-column Summary Card
        rootTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 48F));  // Row 3: Action Buttons Footer

        // ══════════════════════════════════════════════════════════════════════
        // 1. TOP HEADER & METADATA HERO CARD
        // ══════════════════════════════════════════════════════════════════════
        var headerCard = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.BackgroundPanel,
            Padding = new Padding(14, 10, 14, 8),
            Margin = new Padding(0, 0, 0, 8)
        };
        headerCard.Paint += (s, e) =>
        {
            using var pen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, headerCard.Width - 1, headerCard.Height - 1);
        };

        var headerTopTable = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 36,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Color.Transparent,
            Margin = new Padding(0)
        };
        headerTopTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60F));
        headerTopTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40F));

        var pnlTitleFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = Color.Transparent,
            Margin = new Padding(0)
        };

        _lblInv = new Label
        {
            Font = new Font("Segoe UI", 13f, FontStyle.Bold),
            ForeColor = AppTheme.TextPrimary,
            AutoSize = true,
            TextAlign = ContentAlignment.MiddleLeft,
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 4, 8, 0)
        };
        _toolTip.SetToolTip(_lblInv, "Click or double-click to copy Invoice Number");
        _lblInv.Click += (s, e) => CopyInvoiceToClipboard();

        _btnCopyInv = new Button
        {
            Text = "📋 Copy",
            Width = 72,
            Height = 28,
            Cursor = Cursors.Hand,
            Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
            Margin = new Padding(0, 4, 0, 0)
        };
        AppTheme.StyleSecondaryButton(_btnCopyInv);
        _toolTip.SetToolTip(_btnCopyInv, "Copy full Invoice Number to clipboard");
        _btnCopyInv.Click += (s, e) => CopyInvoiceToClipboard();

        pnlTitleFlow.Controls.Add(_lblInv);
        pnlTitleFlow.Controls.Add(_btnCopyInv);

        _pnlBadges = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            BackColor = Color.Transparent,
            Margin = new Padding(0)
        };

        headerTopTable.Controls.Add(pnlTitleFlow, 0, 0);
        headerTopTable.Controls.Add(_pnlBadges, 1, 0);

        _pnlMetaChips = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 28,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = Color.Transparent,
            Margin = new Padding(0)
        };

        headerCard.Controls.Add(headerTopTable);
        headerCard.Controls.Add(_pnlMetaChips);

        // ══════════════════════════════════════════════════════════════════════
        // 2. ITEMS DATAGRIDVIEW (WITH FULL COPY SUPPORT)
        // ══════════════════════════════════════════════════════════════════════
        var gridContainer = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.BackgroundPanel,
            Padding = new Padding(1),
            Margin = new Padding(0, 0, 0, 8)
        };
        gridContainer.Paint += (s, e) =>
        {
            using var pen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, gridContainer.Width - 1, gridContainer.Height - 1);
        };

        _grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            ReadOnly = true,
            ClipboardCopyMode = DataGridViewClipboardCopyMode.EnableWithoutHeaderText,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            BackgroundColor = AppTheme.BackgroundPanel,
            BorderStyle = BorderStyle.None,
            RowHeadersVisible = false,
            AllowUserToResizeRows = false,
            RowTemplate = { Height = 34 },
            ColumnHeadersHeight = 36,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            EnableHeadersVisualStyles = false,
            GridColor = AppTheme.BorderDefault,
            DefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = AppTheme.BackgroundPanel,
                ForeColor = AppTheme.TextPrimary,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Regular),
                SelectionBackColor = Color.FromArgb(232, 244, 248),
                SelectionForeColor = Color.FromArgb(10, 130, 140),
                Padding = new Padding(6, 0, 6, 0)
            },
            AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = Color.FromArgb(249, 250, 252),
                ForeColor = AppTheme.TextPrimary,
                SelectionBackColor = Color.FromArgb(232, 244, 248),
                SelectionForeColor = Color.FromArgb(10, 130, 140)
            },
            ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = AppTheme.NavyPrimary,
                ForeColor = AppTheme.SecondaryBackground,
                SelectionBackColor = AppTheme.NavyPrimary,
                SelectionForeColor = AppTheme.SecondaryBackground,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Alignment = DataGridViewContentAlignment.MiddleLeft,
                Padding = new Padding(6, 0, 6, 0)
            }
        };

        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "LineNo",
            HeaderText = "#",
            Width = 40,
            AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
            DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter }
        });

        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "ProductName",
            HeaderText = "Product Description & Variant",
            FillWeight = 260
        });

        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "Quantity",
            HeaderText = "Qty",
            FillWeight = 50,
            MinimumWidth = 45,
            DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold) }
        });

        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "UnitPrice",
            HeaderText = "Unit Price",
            FillWeight = 95,
            MinimumWidth = 85,
            DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight }
        });

        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "Discount",
            HeaderText = "Discount",
            FillWeight = 80,
            MinimumWidth = 75,
            DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight }
        });

        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "Total",
            HeaderText = "Total Amount",
            FillWeight = 110,
            MinimumWidth = 95,
            DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold) }
        });

        // Context Menu for Grid Copy
        var gridContext = new ContextMenuStrip();
        var menuCopyCell = gridContext.Items.Add("📋 Copy Selected Cell");
        menuCopyCell.Click += (s, e) => CopyGridSelectedCell();
        var menuCopyProduct = gridContext.Items.Add("📋 Copy Product Name");
        menuCopyProduct.Click += (s, e) => CopyGridProduct();
        var menuCopyRow = gridContext.Items.Add("📋 Copy Full Row");
        menuCopyRow.Click += (s, e) => CopyGridRow();

        _grid.ContextMenuStrip = gridContext;
        _grid.CellMouseDown += (s, e) =>
        {
            if (e.Button == MouseButtons.Right && e.RowIndex >= 0)
            {
                _grid.ClearSelection();
                _grid.Rows[e.RowIndex].Selected = true;
                if (e.ColumnIndex >= 0) _grid.CurrentCell = _grid.Rows[e.RowIndex].Cells[e.ColumnIndex];
            }
        };
        _grid.KeyDown += (s, e) =>
        {
            if (e.Control && e.KeyCode == Keys.C)
            {
                CopyGridSelectedCell();
                e.Handled = true;
            }
        };

        gridContainer.Controls.Add(_grid);

        // ══════════════════════════════════════════════════════════════════════
        // 3. TWO-COLUMN SPLIT SUMMARY & FINANCIALS CARD
        // ══════════════════════════════════════════════════════════════════════
        var summaryContainer = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Color.Transparent,
            Margin = new Padding(0, 0, 0, 8)
        };
        summaryContainer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52F)); // Left info card
        summaryContainer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48F)); // Right totals card

        // ── Left Card: Customer, Order Info & Notes in TableLayoutPanel ───────
        var leftInfoCard = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.BackgroundPanel,
            Padding = new Padding(12, 10, 12, 10),
            Margin = new Padding(0, 0, 4, 0)
        };
        leftInfoCard.Paint += (s, e) =>
        {
            using var pen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, leftInfoCard.Width - 1, leftInfoCard.Height - 1);
        };

        var leftGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 5,
            BackColor = Color.Transparent,
            Margin = new Padding(0)
        };
        leftGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 24F)); // Row 0: Section Title
        leftGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 20F)); // Row 1: Customer Name
        leftGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 20F)); // Row 2: Phone Number
        leftGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 22F)); // Row 3: Order Type & Payment
        leftGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100F)); // Row 4: Audit Notes Box

        var lblLeftTitle = new Label
        {
            Text = "Order & Customer Info",
            Font = new Font("Segoe UI", 10f, FontStyle.Bold),
            ForeColor = AppTheme.TextPrimary,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };

        _lblCustomerVal = new Label
        {
            Font = new Font("Segoe UI", 9f, FontStyle.Regular),
            ForeColor = AppTheme.TextPrimary,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Cursor = Cursors.Hand
        };
        _toolTip.SetToolTip(_lblCustomerVal, "Click to copy Customer Name");
        _lblCustomerVal.Click += (s, e) => CopyTextToClipboard(_sale.CustomerName ?? "Walk-in Customer", "Customer Name");

        _lblPhoneVal = new Label
        {
            Font = new Font("Segoe UI", 9f, FontStyle.Regular),
            ForeColor = AppTheme.TextPrimary,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Cursor = Cursors.Hand
        };
        _toolTip.SetToolTip(_lblPhoneVal, "Click to copy Phone Number");
        _lblPhoneVal.Click += (s, e) => CopyTextToClipboard(_sale.CustomerPhone ?? "", "Customer Phone");

        _lblOrderVal = new Label
        {
            Font = new Font("Segoe UI", 8.5f, FontStyle.Regular),
            ForeColor = AppTheme.TextSecondary,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };

        _txtNotes = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            BackColor = Color.FromArgb(248, 249, 251),
            ForeColor = AppTheme.TextPrimary,
            BorderStyle = BorderStyle.FixedSingle,
            Font = new Font("Segoe UI", 8.5f, FontStyle.Regular),
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 4, 0, 0)
        };
        _toolTip.SetToolTip(_txtNotes, "Select text and press Ctrl+C to copy");

        leftGrid.Controls.Add(lblLeftTitle, 0, 0);
        leftGrid.Controls.Add(_lblCustomerVal, 0, 1);
        leftGrid.Controls.Add(_lblPhoneVal, 0, 2);
        leftGrid.Controls.Add(_lblOrderVal, 0, 3);
        leftGrid.Controls.Add(_txtNotes, 0, 4);

        leftInfoCard.Controls.Add(leftGrid);

        // ── Right Card: Detailed Financial Breakdown Table ───────────────────
        var rightTotalsCard = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.BackgroundPanel,
            Padding = new Padding(14, 8, 14, 8),
            Margin = new Padding(4, 0, 0, 0)
        };
        rightTotalsCard.Paint += (s, e) =>
        {
            using var pen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, rightTotalsCard.Width - 1, rightTotalsCard.Height - 1);
        };

        _summaryTable = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 8,
            Margin = new Padding(0)
        };
        _summaryTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 46F));
        _summaryTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 54F));

        _summaryTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 22F)); // Subtotal
        _summaryTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 20F)); // Discount
        _summaryTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 20F)); // Return Credit
        _summaryTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 20F)); // Tax
        _summaryTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 20F)); // Prev. Pending
        _summaryTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 32F)); // Grand Total (Large Highlight)
        _summaryTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 24F)); // Paid Amount
        _summaryTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 26F)); // Pending Balance

        _lblSubTotalVal = new Label { Font = new Font("Segoe UI", 9.5f, FontStyle.Bold), ForeColor = AppTheme.TextPrimary, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleRight, Cursor = Cursors.Hand };
        _lblDiscVal = new Label { Font = new Font("Segoe UI", 9f, FontStyle.Regular), ForeColor = Color.FromArgb(217, 119, 6), Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleRight };
        _lblReturnVal = new Label { Font = new Font("Segoe UI", 9f, FontStyle.Regular), ForeColor = Color.FromArgb(220, 38, 38), Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleRight };
        _lblTaxVal = new Label { Font = new Font("Segoe UI", 9f, FontStyle.Regular), ForeColor = AppTheme.TextSecondary, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleRight };
        _lblPrevPendingVal = new Label { Font = new Font("Segoe UI", 9f, FontStyle.Regular), ForeColor = Color.FromArgb(234, 88, 12), Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleRight };
        _lblTotalVal = new Label { Font = new Font("Segoe UI", 13f, FontStyle.Bold), ForeColor = Color.FromArgb(15, 123, 63), Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleRight, Cursor = Cursors.Hand };
        _lblPaidVal = new Label { Font = new Font("Segoe UI", 10f, FontStyle.Bold), ForeColor = Color.FromArgb(16, 185, 129), Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleRight, Cursor = Cursors.Hand };
        _lblPendingVal = new Label { Font = new Font("Segoe UI", 10.5f, FontStyle.Bold), ForeColor = Color.FromArgb(239, 68, 68), Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleRight, Cursor = Cursors.Hand };

        _toolTip.SetToolTip(_lblTotalVal, "Click to copy Grand Total");
        _lblTotalVal.Click += (s, e) => CopyTextToClipboard(_lblTotalVal.Text, "Grand Total");
        _toolTip.SetToolTip(_lblPaidVal, "Click to copy Paid Amount");
        _lblPaidVal.Click += (s, e) => CopyTextToClipboard(_lblPaidVal.Text, "Paid Amount");
        _toolTip.SetToolTip(_lblPendingVal, "Click to copy Pending Balance");
        _lblPendingVal.Click += (s, e) => CopyTextToClipboard(_lblPendingVal.Text, "Pending Balance");

        void AddSummaryRow(int row, string title, Label valLbl, bool isGrandTotal = false)
        {
            var lblT = new Label
            {
                Text = title,
                Font = isGrandTotal ? new Font("Segoe UI", 11.5f, FontStyle.Bold) : new Font("Segoe UI", 9.5f, isGrandTotal ? FontStyle.Bold : FontStyle.Regular),
                ForeColor = isGrandTotal ? AppTheme.TextPrimary : AppTheme.TextSecondary,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleRight
            };
            _summaryTable.Controls.Add(lblT, 0, row);
            _summaryTable.Controls.Add(valLbl, 1, row);
        }

        AddSummaryRow(0, "SubTotal:", _lblSubTotalVal);
        AddSummaryRow(1, "Discount:", _lblDiscVal);
        AddSummaryRow(2, "Return Credit:", _lblReturnVal);
        AddSummaryRow(3, "Tax:", _lblTaxVal);
        AddSummaryRow(4, "Prev. Pending:", _lblPrevPendingVal);
        AddSummaryRow(5, "Grand Total:", _lblTotalVal, isGrandTotal: true);
        AddSummaryRow(6, "Paid Amount:", _lblPaidVal);
        AddSummaryRow(7, "Pending Balance:", _lblPendingVal);

        rightTotalsCard.Controls.Add(_summaryTable);

        summaryContainer.Controls.Add(leftInfoCard, 0, 0);
        summaryContainer.Controls.Add(rightTotalsCard, 1, 0);

        // ══════════════════════════════════════════════════════════════════════
        // 4. ACTION BUTTONS FOOTER
        // ══════════════════════════════════════════════════════════════════════
        var bottomBar = new Panel
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(0)
        };

        var pnlButtons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Height = 42,
            BackColor = Color.Transparent,
            Margin = new Padding(0)
        };

        _btnClose = new Button
        {
            Text = "Close",
            Width = 90,
            Height = 38,
            Margin = new Padding(6, 2, 0, 0),
            Cursor = Cursors.Hand,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Regular)
        };
        AppTheme.StyleSecondaryButton(_btnClose);
        _btnClose.Click += (s, e) => Close();

        _btnReprint = new Button
        {
            Text = "🖨 Reprint Receipt",
            Width = 145,
            Height = 38,
            Margin = new Padding(6, 2, 0, 0),
            Cursor = Cursors.Hand,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Regular)
        };
        AppTheme.StyleSecondaryButton(_btnReprint);
        _btnReprint.Click += async (s, e) => await ReprintReceiptAsync();

        _btnEdit = new Button
        {
            Text = "✏️ Edit Invoice",
            Width = 130,
            Height = 38,
            Margin = new Padding(6, 2, 0, 0),
            Cursor = Cursors.Hand,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
        };
        AppTheme.StylePrimaryButton(_btnEdit);
        _btnEdit.Click += (s, e) => EditReceipt();

        _btnSettle = new Button
        {
            Text = "💳 Settle Payment",
            Width = 145,
            Height = 38,
            Margin = new Padding(6, 2, 0, 0),
            Cursor = Cursors.Hand,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
        };
        AppTheme.StyleCustomColorButton(_btnSettle, Color.FromArgb(16, 185, 129));
        _btnSettle.Click += async (s, e) => await SettlePaymentAsync();

        // RightToLeft order: Close -> Reprint -> Edit -> Settle
        pnlButtons.Controls.Add(_btnClose);
        pnlButtons.Controls.Add(_btnReprint);
        pnlButtons.Controls.Add(_btnEdit);
        pnlButtons.Controls.Add(_btnSettle);

        bottomBar.Controls.Add(pnlButtons);

        // Assemble all rows into rootTable
        rootTable.Controls.Add(headerCard, 0, 0);
        rootTable.Controls.Add(gridContainer, 0, 1);
        rootTable.Controls.Add(summaryContainer, 0, 2);
        rootTable.Controls.Add(bottomBar, 0, 3);

        Controls.Add(rootTable);
    }

    private void PopulateData()
    {
        // ── 1. Header Invoice Title & Badges ──────────────────────────
        _lblInv.Text = $"Invoice #{_sale.InvoiceNumber}";

        _pnlBadges.Controls.Clear();

        // Status Badge Pill
        var (statusBg, statusFg, statusLabel) = _sale.Status switch
        {
            SaleStatus.Completed => (Color.FromArgb(230, 244, 234), Color.FromArgb(15, 123, 63), "✓ COMPLETED"),
            SaleStatus.Pending => (Color.FromArgb(254, 243, 199), Color.FromArgb(217, 119, 6), "⏳ PENDING BALANCE"),
            SaleStatus.Returned => (Color.FromArgb(254, 226, 226), Color.FromArgb(220, 38, 38), "🔄 RETURNED"),
            SaleStatus.Cancelled => (Color.FromArgb(243, 244, 246), Color.FromArgb(75, 85, 99), "✕ CANCELLED"),
            _ => (Color.FromArgb(243, 244, 246), AppTheme.TextSecondary, _sale.Status.ToString().ToUpper())
        };

        var statusBadge = CreatePillBadge(statusLabel, statusBg, statusFg);
        _pnlBadges.Controls.Add(statusBadge);

        if (_sale.IsEdited)
        {
            var editedBadge = CreatePillBadge("EDITED", Color.FromArgb(255, 247, 237), Color.FromArgb(234, 88, 12));
            _pnlBadges.Controls.Add(editedBadge);
        }

        if (_sale.IsOutsourced)
        {
            var outsourceBadge = CreatePillBadge("OUTSOURCED", Color.FromArgb(204, 251, 241), Color.FromArgb(15, 118, 110));
            _pnlBadges.Controls.Add(outsourceBadge);
        }

        // ── 2. Meta Chips Subtitle ───────────────────────────────────
        _pnlMetaChips.Controls.Clear();
        var custName = string.IsNullOrWhiteSpace(_sale.CustomerName) ? "Walk-in Customer" : _sale.CustomerName;
        var salesman = string.IsNullOrWhiteSpace(_sale.SalesmanName) ? "—" : _sale.SalesmanName;

        AddMetaChip($"Date: {_sale.SaleDate:yyyy-MM-dd HH:mm}");
        AddMetaChip($"Customer: {custName}");
        if (!string.IsNullOrWhiteSpace(_sale.CustomerPhone))
        {
            AddMetaChip($"Phone: {_sale.CustomerPhone}");
        }
        AddMetaChip($"Salesman: {salesman}");
        AddMetaChip($"Payment: {_sale.PaymentMethod}");
        AddMetaChip($"Order: {_sale.OrderType}");

        // ── 3. Populate Items Grid ───────────────────────────────────
        _grid.Rows.Clear();
        int lineIdx = 1;
        foreach (var item in _sale.Items)
        {
            var pName = item.ProductName;
            if (!string.IsNullOrWhiteSpace(item.SelectedColor) || !string.IsNullOrWhiteSpace(item.SelectedSize))
            {
                string? colorInfo = item.SelectedColor;
                if (!string.IsNullOrEmpty(colorInfo) && colorInfo.StartsWith("PRICES:"))
                    colorInfo = null;

                var vDetails = string.Join(", ", new[] { colorInfo, item.SelectedSize }.Where(s => !string.IsNullOrEmpty(s)));
                if (!string.IsNullOrEmpty(vDetails) && !pName.Contains(vDetails, StringComparison.OrdinalIgnoreCase))
                {
                    pName = $"{pName} ({vDetails})";
                }
            }

            if (item.IsOutsourced)
            {
                pName = $"{pName} [Outsourced]";
            }

            string priceDisplay = !string.IsNullOrWhiteSpace(item.CustomPrices)
                ? item.CustomPrices
                : UIHelper.FormatCurrency(item.UnitPrice);

            string discountDisplay = item.DiscountPercent > 0
                ? $"{item.DiscountPercent:N0}%"
                : "—";

            _grid.Rows.Add(
                lineIdx++,
                pName,
                item.Quantity.ToString("N0"),
                priceDisplay,
                discountDisplay,
                UIHelper.FormatCurrency(item.TotalPrice)
            );
        }

        // ── 4. Customer & Order Info Card (Left) ─────────────────────
        var phoneStr = string.IsNullOrWhiteSpace(_sale.CustomerPhone) ? "—" : _sale.CustomerPhone;
        _lblCustomerVal.Text = $"Customer: {custName}";
        _lblPhoneVal.Text = $"Phone: {phoneStr}";
        string paymentLabel = _sale.PaymentMethod.ToString();
        if (_sale.PaymentMethod == POSBilling.Common.Enums.PaymentMethod.Split && _sale.Payments != null && _sale.Payments.Any())
        {
            var parts = _sale.Payments.Select(p =>
                p.Method == POSBilling.Common.Enums.PaymentMethod.Cash
                    ? $"Cash {UIHelper.FormatCurrency(p.Amount)}"
                    : $"Online {UIHelper.FormatCurrency(p.Amount)}");
            paymentLabel = $"Split ({string.Join(" + ", parts)})";
        }
        _lblOrderVal.Text = $"Order Type: {_sale.OrderType}   •   Payment Mode: {paymentLabel}";

        var notesContent = string.IsNullOrWhiteSpace(_sale.Notes) ? "No additional transaction notes." : _sale.Notes;
        _txtNotes.Text = notesContent;

        // ── 5. Financial Summary Card (Right) ────────────────────────
        _lblSubTotalVal.Text = UIHelper.FormatCurrency(_sale.SubTotal);
        _lblDiscVal.Text = _sale.DiscountAmount > 0 ? $"-{UIHelper.FormatCurrency(_sale.DiscountAmount)}" : "—";
        _lblReturnVal.Text = _sale.ReturnAmount > 0 ? $"-{UIHelper.FormatCurrency(_sale.ReturnAmount)}" : "—";
        _lblTaxVal.Text = _sale.TaxAmount > 0 ? $"+{UIHelper.FormatCurrency(_sale.TaxAmount)} ({_sale.TaxPercent:N0}%)" : "—";
        _lblPrevPendingVal.Text = _sale.PreviousPendingAmount > 0 ? $"+{UIHelper.FormatCurrency(_sale.PreviousPendingAmount)}" : "—";
        _lblTotalVal.Text = UIHelper.FormatCurrency(_sale.TotalAmount);
        _lblPaidVal.Text = UIHelper.FormatCurrency(_sale.PaidAmount);

        if (_sale.PendingAmount > 0)
        {
            _lblPendingVal.Text = UIHelper.FormatCurrency(_sale.PendingAmount);
            _lblPendingVal.ForeColor = Color.FromArgb(220, 38, 38);
        }
        else
        {
            _lblPendingVal.Text = "PKR 0 (Settled)";
            _lblPendingVal.ForeColor = Color.FromArgb(15, 123, 63);
        }

        // ── 6. Bottom Action Visibility ──────────────────────────────
        if (_btnEdit != null)
        {
            _btnEdit.Visible = _sale.Status != SaleStatus.Cancelled && _sale.Status != SaleStatus.Returned;
        }
        if (_btnSettle != null)
        {
            _btnSettle.Visible = _sale.PendingAmount > 0 && _sale.Status != SaleStatus.Cancelled && _sale.Status != SaleStatus.Returned;
        }
    }

    private void CopyInvoiceToClipboard()
    {
        try
        {
            Clipboard.SetText(_sale.InvoiceNumber);
            _btnCopyInv.Text = "✓ Copied!";
            _btnCopyInv.ForeColor = Color.FromArgb(15, 123, 63);
            _ = Task.Run(async () =>
            {
                await Task.Delay(1500);
                if (!IsDisposed && _btnCopyInv.IsHandleCreated)
                {
                    Invoke(new Action(() =>
                    {
                        _btnCopyInv.Text = "📋 Copy";
                        _btnCopyInv.ForeColor = AppTheme.TextPrimary;
                    }));
                }
            });
        }
        catch (Exception ex)
        {
            UIHelper.ShowWarning($"Could not copy to clipboard: {ex.Message}");
        }
    }

    private void CopyTextToClipboard(string text, string label)
    {
        if (string.IsNullOrWhiteSpace(text) || text == "—") return;
        try
        {
            Clipboard.SetText(text);
            UIHelper.ShowInfo($"Copied {label}: {text}");
        }
        catch (Exception ex)
        {
            UIHelper.ShowWarning($"Could not copy: {ex.Message}");
        }
    }

    private void CopyGridSelectedCell()
    {
        if (_grid.CurrentCell != null && _grid.CurrentCell.Value != null)
        {
            string val = _grid.CurrentCell.Value.ToString() ?? "";
            if (!string.IsNullOrEmpty(val))
            {
                try
                {
                    Clipboard.SetText(val);
                }
                catch { }
            }
        }
    }

    private void CopyGridProduct()
    {
        if (_grid.SelectedRows.Count > 0)
        {
            var pVal = _grid.SelectedRows[0].Cells["ProductName"].Value?.ToString();
            if (!string.IsNullOrEmpty(pVal))
            {
                try
                {
                    Clipboard.SetText(pVal);
                }
                catch { }
            }
        }
    }

    private void CopyGridRow()
    {
        if (_grid.SelectedRows.Count > 0)
        {
            var row = _grid.SelectedRows[0];
            var cells = row.Cells.Cast<DataGridViewCell>().Select(c => c.Value?.ToString() ?? "").ToArray();
            var text = string.Join("\t", cells);
            try
            {
                Clipboard.SetText(text);
            }
            catch { }
        }
    }

    private void AddMetaChip(string text)
    {
        var chip = new Label
        {
            Text = text,
            Font = new Font("Segoe UI", 8.5f, FontStyle.Regular),
            ForeColor = AppTheme.TextSecondary,
            BackColor = Color.FromArgb(243, 244, 246),
            Padding = new Padding(6, 2, 6, 2),
            Margin = new Padding(0, 0, 6, 0),
            AutoSize = true,
            Cursor = Cursors.Hand
        };
        _toolTip.SetToolTip(chip, "Click to copy");
        chip.Click += (s, e) =>
        {
            var cleanText = text;
            int colonIdx = cleanText.IndexOf(':');
            if (colonIdx >= 0 && colonIdx < cleanText.Length - 1)
            {
                cleanText = cleanText.Substring(colonIdx + 1).Trim();
            }
            CopyTextToClipboard(cleanText, "Info");
        };
        _pnlMetaChips.Controls.Add(chip);
    }

    private Control CreatePillBadge(string text, Color bg, Color fg)
    {
        var badge = new Label
        {
            Text = text,
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            ForeColor = fg,
            BackColor = bg,
            Padding = new Padding(8, 3, 8, 3),
            Margin = new Padding(4, 0, 0, 0),
            AutoSize = true,
            TextAlign = ContentAlignment.MiddleCenter
        };

        badge.Paint += (s, e) =>
        {
            using var pen = new Pen(Color.FromArgb(40, fg), 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, badge.Width - 1, badge.Height - 1);
        };

        return badge;
    }

    private async Task SettlePaymentAsync()
    {
        if (_serviceProvider == null) return;

        using var settleDlg = new SettlePaymentDialog(
            _sale.InvoiceNumber,
            _sale.CustomerName ?? "Walk-in Customer",
            _sale.TotalAmount,
            _sale.PaidAmount
        );

        if (settleDlg.ShowDialog(this) == DialogResult.OK)
        {
            try
            {
                var saleService = _serviceProvider.GetRequiredService<ISaleService>();
                var success = await saleService.SettlePendingSaleAsync(_sale.Id, settleDlg.SelectedPaymentMethod, settleDlg.SettleAmount);
                if (success)
                {
                    UIHelper.ShowSuccess($"Payment of PKR {settleDlg.SettleAmount:N0} recorded successfully!");
                    var updated = await saleService.GetByIdAsync(_sale.Id);
                    if (updated != null)
                    {
                        _sale = updated;
                        PopulateData();
                        DialogResult = DialogResult.OK;
                    }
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

    private void EditReceipt()
    {
        using var editDlg = new EditSaleReceiptDialog(_sale, _serviceProvider);
        if (editDlg.ShowDialog(this) == DialogResult.OK && editDlg.UpdatedSale != null)
        {
            _sale = editDlg.UpdatedSale;
            PopulateData();
            DialogResult = DialogResult.OK; // Signal to SalesHistoryForm to refresh
        }
    }

    private async Task ReprintReceiptAsync()
    {
        if (_serviceProvider == null)
        {
            UIHelper.ShowError("Service provider not available.");
            return;
        }

        try
        {
            var settingService = _serviceProvider.GetRequiredService<ISettingService>();
            var settingsList = await settingService.GetAllAsync();
            var settings = settingsList.ToDictionary(s => s.Key, s => s.Value);

            var receiptConfig = ReceiptCustomizationDto.FromDictionary(settings);

            using var actionForm = new ReceiptActionForm(_sale.InvoiceNumber, _sale.TotalAmount, receiptConfig.PrintCopies, isReprint: true);
            actionForm.ShowDialog(this);
            var choice = actionForm.SelectedAction;

            if (choice != ReceiptAction.Skip)
            {
                var printer = new Helpers.ReceiptPrinter(
                    _sale,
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
            UIHelper.ShowError($"Failed to reprint receipt: {ex.Message}");
        }
    }
}
