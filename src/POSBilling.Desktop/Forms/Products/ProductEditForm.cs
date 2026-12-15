using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using POSBilling.Business.DTOs;
using POSBilling.Business.Interfaces;
using POSBilling.Desktop.Helpers;
using POSBilling.Data.Context;
using POSBilling.Data.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace POSBilling.Desktop.Forms.Products;

public sealed class ProductEditForm : Form
{
    private readonly IServiceProvider _serviceProvider;
    private readonly IProductService _productService;
    private readonly POSBillingDbContext _dbContext;
    private readonly int? _productId;

    // Basic fields
    private TextBox _txtName = null!;
    private TextBox _txtBarcode = null!;
    private TextBox _txtDescription = null!;
    private ComboBox _cmbCategory = null!;
    private ComboBox _cmbBrand = null!;

    // Sport / Classification fields
    private TextBox _txtSport = null!;
    private TextBox _txtMaterial = null!;
    private ComboBox _cmbGender = null!;
    private TextBox _txtWarrantyDays = null!;

    // Unit & Pricing fields
    private ComboBox _cmbUnit = null!;
    private Label _lblPurchasePrice = null!;
    private TextBox _txtPurchasePrice = null!;
    private Label _lblSellingPrice = null!;
    private TextBox _txtSellingPrice = null!;
    private Label _lblCurrentStock = null!;
    private TextBox _txtCurrentStock = null!;
    private TextBox _txtMinimumStock = null!;

    // Variant Controls
    private Label _lblColSizeTitle = null!;
    private TextBox _txtVariantColor = null!;
    private TextBox _txtVariantSize = null!;
    private TextBox _txtVariantCostPrice = null!;
    private TextBox _txtVariantPrice = null!;
    private NumericUpDown _numVariantStock = null!;
    private NumericUpDown _numVariantMinStock = null!;
    private TextBox _txtVariantSku = null!;
    private Button _btnAddVariant = null!;
    private Button _btnQuickSizes = null!;
    private Button _btnMatrixGenerator = null!;
    private DataGridView _gridVariants = null!;
    private Label _lblVariantCountSummary = null!;

    // Image fields
    private TextBox _txtImagePath = null!;
    private Button _btnBrowseImage = null!;

    // Action buttons
    private Button _btnSave = null!;
    private Button _btnPrintLabels = null!;
    private Button _btnCancel = null!;

    public ProductEditForm(IServiceProvider serviceProvider, int? productId = null)
    {
        _serviceProvider = serviceProvider;
        _productService = serviceProvider.GetRequiredService<IProductService>();
        _dbContext = serviceProvider.GetRequiredService<POSBillingDbContext>();
        _productId = productId;

        InitializeComponent();
        Load += async (_, __) => await LoadLookupDataAsync();
    }

    private void InitializeComponent()
    {
        Text = _productId.HasValue ? "Walk & Wear Mall — Edit Product & Variants" : "Walk & Wear Mall — Add Product & Variants";
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(1000, 920);
        MinimumSize = new Size(920, 750);
        BackColor = AppTheme.BackgroundDark;
        ForeColor = AppTheme.TextPrimary;
        Font = AppTheme.FontBody;

        // ═════════════════════════════════════════════════════════════════════
        // 1. PINNED HEADER BAR (Dock = Top)
        // ═════════════════════════════════════════════════════════════════════
        var pnlHeader = new Panel
        {
            Dock = DockStyle.Top,
            Height = 72,
            BackColor = AppTheme.BackgroundPanel,
            Padding = new Padding(24, 12, 24, 12)
        };
        pnlHeader.Paint += (s, e) =>
        {
            using var pen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawLine(pen, 0, pnlHeader.Height - 1, pnlHeader.Width, pnlHeader.Height - 1);
        };

        var lblTitle = new Label
        {
            Text = _productId.HasValue ? "✏ Edit Product & Variants" : "📦 Add New Product & Variants",
            Font = new Font("Segoe UI", 13.5f, FontStyle.Bold),
            ForeColor = AppTheme.AccentPrimary,
            Location = new Point(20, 10),
            AutoSize = true
        };
        var lblSubtitle = new Label
        {
            Text = "Configure product classification, measurement unit, retail pricing, and variant inventory stock.",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            Location = new Point(22, 40),
            AutoSize = true
        };
        pnlHeader.Controls.Add(lblTitle);
        pnlHeader.Controls.Add(lblSubtitle);

        // ═════════════════════════════════════════════════════════════════════
        // 2. PINNED FOOTER BAR (Dock = Bottom)
        // ═════════════════════════════════════════════════════════════════════
        var pnlFooter = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 64,
            BackColor = AppTheme.BackgroundPanel,
            Padding = new Padding(24, 12, 24, 12)
        };
        pnlFooter.Paint += (s, e) =>
        {
            using var pen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawLine(pen, 0, 0, pnlFooter.Width, 0);
        };

        var footerButtons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            AutoSize = false,
            Padding = new Padding(0)
        };

        _btnSave = new Button
        {
            Text = "💾 Save Product",
            AutoSize = true,
            MinimumSize = new Size(165, 40),
            Height = 40,
            Padding = new Padding(14, 0, 14, 0),
            Font = new Font("Segoe UI", 10f, FontStyle.Bold),
            Cursor = Cursors.Hand,
            UseMnemonic = false
        };
        AppTheme.StylePrimaryButton(_btnSave);
        _btnSave.Click += async (_, __) => await SaveAsync();

        _btnCancel = new Button
        {
            Text = "Cancel",
            AutoSize = true,
            MinimumSize = new Size(100, 40),
            Height = 40,
            Padding = new Padding(12, 0, 12, 0),
            Font = new Font("Segoe UI", 10f, FontStyle.Bold),
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 0, 10, 0)
        };
        AppTheme.StyleSecondaryButton(_btnCancel);
        _btnCancel.Click += (_, __) => DialogResult = DialogResult.Cancel;

        _btnPrintLabels = new Button
        {
            Text = "🏷 Print QR / Barcode",
            AutoSize = true,
            MinimumSize = new Size(185, 40),
            Height = 40,
            Padding = new Padding(14, 0, 14, 0),
            Font = new Font("Segoe UI", 10f, FontStyle.Bold),
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 0, 10, 0),
            UseMnemonic = false
        };
        AppTheme.StyleSecondaryButton(_btnPrintLabels);
        _btnPrintLabels.Click += (_, __) => OpenBarcodePrintDialog();

        footerButtons.Controls.Add(_btnSave);
        footerButtons.Controls.Add(_btnPrintLabels);
        footerButtons.Controls.Add(_btnCancel);
        pnlFooter.Controls.Add(footerButtons);

        // ═════════════════════════════════════════════════════════════════════
        // 3. SCROLLABLE MAIN CONTENT (Dock = Fill)
        // ═════════════════════════════════════════════════════════════════════
        var scrollContainer = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            BackColor = AppTheme.BackgroundDark,
            Padding = new Padding(20, 16, 20, 24)
        };

        var mainTable = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            ColumnCount = 1,
            RowCount = 4,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Margin = new Padding(0),
            Padding = new Padding(0),
            BackColor = Color.Transparent
        };
        mainTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

        // ── Controls Setup ───────────────────────────────────────────────────
        _txtName = MakeTextBox("e.g. Rubber Hex Dumbbell, Olympic Rod, Cricket Bat");
        _txtBarcode = MakeTextBox("Scan or type barcode (optional)");
        _txtDescription = new TextBox
        {
            Multiline = true,
            Height = 54,
            ScrollBars = ScrollBars.Vertical,
            BackColor = AppTheme.BackgroundInput,
            ForeColor = AppTheme.TextPrimary,
            BorderStyle = BorderStyle.FixedSingle,
            Font = AppTheme.FontBody
        };

        _cmbCategory = MakeComboBox();
        _cmbBrand = MakeComboBox();

        _txtSport = MakeTextBox("e.g. Gym / Fitness, Cricket, Football");
        _txtMaterial = MakeTextBox("e.g. Cast Iron, Rubber Coated, Steel");
        _cmbGender = MakeComboBox();
        _cmbGender.Items.AddRange(new object[] { "", "Men", "Women", "Kids", "Unisex" });
        _cmbGender.SelectedIndex = 0;
        _txtWarrantyDays = MakeTextBox("0");

        _cmbUnit = MakeComboBox();
        _cmbUnit.SelectedIndexChanged += (_, __) => OnUnitChanged();

        _txtSellingPrice = MakeTextBox("0.00");
        _txtPurchasePrice = MakeTextBox("0.00");
        _txtCurrentStock = MakeTextBox("0");
        _txtMinimumStock = MakeTextBox("5");

        _txtImagePath = MakeTextBox("Product image file path (optional)");
        _btnBrowseImage = new Button { Text = "📁 Browse...", Width = 110, Height = 34, Font = AppTheme.FontBodyBold, Cursor = Cursors.Hand };
        AppTheme.StyleSecondaryButton(_btnBrowseImage);
        _btnBrowseImage.Click += (_, __) => BrowseImage();

        // ── Card 1: Basic Information ─────────────────────────────────────────
        var cardBasic = CreateCardTable(2);
        var lblBasicTitle = CreateCardHeader("📋  Product Information & Classification");
        cardBasic.Controls.Add(lblBasicTitle, 0, 0);

        var tblBasic = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 5,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Margin = new Padding(0, 8, 0, 0)
        };
        tblBasic.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        tblBasic.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));

        tblBasic.RowStyles.Add(new RowStyle(SizeType.Absolute, 68F)); // Name + Barcode
        tblBasic.RowStyles.Add(new RowStyle(SizeType.Absolute, 68F)); // Category + Brand
        tblBasic.RowStyles.Add(new RowStyle(SizeType.Absolute, 86F)); // Description
        tblBasic.RowStyles.Add(new RowStyle(SizeType.Absolute, 68F)); // Sport + Material
        tblBasic.RowStyles.Add(new RowStyle(SizeType.Absolute, 68F)); // Gender + Warranty

        tblBasic.Controls.Add(CreateField("Product Name *", _txtName), 0, 0);

        var barcodeField = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Margin = new Padding(0)
        };
        barcodeField.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        barcodeField.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        barcodeField.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        _txtBarcode.Margin = new Padding(0, 0, 8, 0);
        var btnInlineBarcode = new Button
        {
            Text = "🏷 QR / Barcode",
            AutoSize = true,
            MinimumSize = new Size(135, 32),
            Height = 32,
            Padding = new Padding(10, 0, 10, 0),
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            Cursor = Cursors.Hand,
            Margin = new Padding(0),
            UseMnemonic = false
        };
        AppTheme.StyleSecondaryButton(btnInlineBarcode);
        btnInlineBarcode.Click += (_, __) => OpenBarcodePrintDialog();
        barcodeField.Controls.Add(_txtBarcode, 0, 0);
        barcodeField.Controls.Add(btnInlineBarcode, 1, 0);
        tblBasic.Controls.Add(CreateField("Main Barcode / SKU", barcodeField), 1, 0);

        tblBasic.Controls.Add(CreateField("Category *", _cmbCategory), 0, 1);
        tblBasic.Controls.Add(CreateField("Brand", _cmbBrand), 1, 1);

        var descPnl = CreateField("Description (Optional)", _txtDescription, height: 80);
        tblBasic.Controls.Add(descPnl, 0, 2);
        tblBasic.SetColumnSpan(descPnl, 2);

        tblBasic.Controls.Add(CreateField("Sport / Activity", _txtSport), 0, 3);
        tblBasic.Controls.Add(CreateField("Material", _txtMaterial), 1, 3);

        tblBasic.Controls.Add(CreateField("Gender", _cmbGender), 0, 4);
        tblBasic.Controls.Add(CreateField("Warranty Period (Days)", _txtWarrantyDays), 1, 4);

        cardBasic.Controls.Add(tblBasic, 0, 1);

        // ── Card 2: Measurement & Pricing ────────────────────────────────────
        var cardPricing = CreateCardTable(2);
        var lblPricingTitle = CreateCardHeader("💰  Unit of Measurement & Base Pricing");
        cardPricing.Controls.Add(lblPricingTitle, 0, 0);

        var tblPricing = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 2,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Margin = new Padding(0, 8, 0, 0)
        };
        tblPricing.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34F));
        tblPricing.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33F));
        tblPricing.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33F));
        tblPricing.RowStyles.Add(new RowStyle(SizeType.Absolute, 68F));
        tblPricing.RowStyles.Add(new RowStyle(SizeType.Absolute, 68F));

        tblPricing.Controls.Add(CreateField("Unit of Measurement (Pcs / Pair) *", _cmbUnit), 0, 0);
        tblPricing.Controls.Add(CreateFieldWithLabel("Selling Price (Retail / Base Unit) *", _txtSellingPrice, out _lblSellingPrice), 1, 0);
        tblPricing.Controls.Add(CreateFieldWithLabel("Purchase Cost (Cost per Unit)", _txtPurchasePrice, out _lblPurchasePrice), 2, 0);

        tblPricing.Controls.Add(CreateFieldWithLabel("Current Stock (Initial / On-Hand) *", _txtCurrentStock, out _lblCurrentStock), 0, 1);
        tblPricing.Controls.Add(CreateField("Minimum Stock Alert", _txtMinimumStock), 1, 1);

        cardPricing.Controls.Add(tblPricing, 0, 1);

        // ── Card 3: Variants Section ──────────────────────────────────────────
        var cardVariants = BuildVariantsCard();

        // ── Card 4: Product Image ─────────────────────────────────────────────
        var cardImage = CreateCardTable(2);
        var lblImageTitle = CreateCardHeader("🖼️  Product Image (Optional)");
        cardImage.Controls.Add(lblImageTitle, 0, 0);

        var pnlImgContent = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Height = 44,
            Margin = new Padding(0, 8, 0, 0)
        };
        pnlImgContent.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        pnlImgContent.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130F));
        pnlImgContent.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));

        _txtImagePath.Dock = DockStyle.Fill;
        _txtImagePath.Height = 34;
        _btnBrowseImage.Dock = DockStyle.Fill;
        _btnBrowseImage.Margin = new Padding(8, 0, 0, 0);

        pnlImgContent.Controls.Add(_txtImagePath, 0, 0);
        pnlImgContent.Controls.Add(_btnBrowseImage, 1, 0);
        cardImage.Controls.Add(pnlImgContent, 0, 1);

        // Add cards to main layout table
        mainTable.Controls.Add(cardBasic, 0, 0);
        mainTable.Controls.Add(cardPricing, 0, 1);
        mainTable.Controls.Add(cardVariants, 0, 2);
        mainTable.Controls.Add(cardImage, 0, 3);

        scrollContainer.Controls.Add(mainTable);

        // Add main sections to Form
        Controls.Add(scrollContainer);
        Controls.Add(pnlFooter);
        Controls.Add(pnlHeader);
    }

    private TableLayoutPanel BuildVariantsCard()
    {
        var card = CreateCardTable(4);

        // 1. Header with title on left and Preset/Matrix buttons on right
        var pnlVarHeader = new Panel
        {
            Dock = DockStyle.Fill,
            Height = 36,
            Margin = new Padding(0, 0, 0, 6)
        };

        var lblVarTitle = new Label
        {
            Text = "🎨  Color, Size/Weight & Quantity Inventory Variants",
            Font = new Font("Segoe UI", 11f, FontStyle.Bold),
            ForeColor = AppTheme.AccentPrimary,
            Location = new Point(0, 6),
            AutoSize = true
        };

        var pnlHeaderBtns = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            FlowDirection = FlowDirection.RightToLeft,
            AutoSize = true,
            Height = 36,
            Margin = new Padding(0)
        };

        _btnMatrixGenerator = new Button
        {
            Text = "⚡ Bulk Matrix (Colors × Sizes)",
            Width = 230,
            Height = 32,
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            Cursor = Cursors.Hand,
            Margin = new Padding(6, 0, 0, 0)
        };
        AppTheme.StylePrimaryButton(_btnMatrixGenerator);
        _btnMatrixGenerator.Click += (_, __) => OpenBulkMatrixGenerator();

        _btnQuickSizes = new Button
        {
            Text = "⚡ Preset Sizes (S-XXL)",
            Width = 175,
            Height = 32,
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            Cursor = Cursors.Hand,
            Margin = new Padding(0)
        };
        AppTheme.StyleSecondaryButton(_btnQuickSizes);
        _btnQuickSizes.Click += (_, __) => QuickAddSizes();

        pnlHeaderBtns.Controls.Add(_btnMatrixGenerator);
        pnlHeaderBtns.Controls.Add(_btnQuickSizes);

        pnlVarHeader.Controls.Add(lblVarTitle);
        pnlVarHeader.Controls.Add(pnlHeaderBtns);

        // 2. Structured Variant Entry Box (No overlapping possible!)
        var pnlEntryBox = new Panel
        {
            Dock = DockStyle.Fill,
            Height = 72,
            BackColor = AppTheme.BackgroundCard,
            Padding = new Padding(10, 6, 10, 6),
            Margin = new Padding(0, 4, 0, 8)
        };
        pnlEntryBox.Paint += (s, e) =>
        {
            using var pen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, pnlEntryBox.Width - 1, pnlEntryBox.Height - 1);
        };

        var tblEntry = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 8,
            RowCount = 2
        };
        tblEntry.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 13F)); // Color
        tblEntry.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 14F)); // Size / Weight
        tblEntry.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 14F)); // Purchase Cost
        tblEntry.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 14F)); // Selling Price
        tblEntry.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 9F));  // Stock Qty
        tblEntry.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 9F));  // Min Alert
        tblEntry.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 15F)); // SKU / Barcode
        tblEntry.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 12F)); // + Add

        tblEntry.RowStyles.Add(new RowStyle(SizeType.Absolute, 20F));
        tblEntry.RowStyles.Add(new RowStyle(SizeType.Absolute, 34F));

        // Column Labels
        var lblColColor = MakeMiniLabel("Color(s)");
        _lblColSizeTitle = MakeMiniLabel("Size(s) / Weight *");
        var lblColCostTitle = MakeMiniLabel("Cost (PKR)");
        var lblColPrice = MakeMiniLabel("Price (PKR) *");
        var lblColStock = MakeMiniLabel("Stock Qty");
        var lblColMin = MakeMiniLabel("Min Alert");
        var lblColSku = MakeMiniLabel("SKU / Barcode");
        var lblColAction = MakeMiniLabel("");

        tblEntry.Controls.Add(lblColColor, 0, 0);
        tblEntry.Controls.Add(_lblColSizeTitle, 1, 0);
        tblEntry.Controls.Add(lblColCostTitle, 2, 0);
        tblEntry.Controls.Add(lblColPrice, 3, 0);
        tblEntry.Controls.Add(lblColStock, 4, 0);
        tblEntry.Controls.Add(lblColMin, 5, 0);
        tblEntry.Controls.Add(lblColSku, 6, 0);
        tblEntry.Controls.Add(lblColAction, 7, 0);

        // Inputs
        _txtVariantColor = MakeInputTextBox("e.g. Black, Red, Blue");
        _txtVariantSize  = MakeInputTextBox("e.g. S, M, L, XL");
        _txtVariantCostPrice = MakeInputTextBox("Cost (opt)");
        _txtVariantPrice = MakeInputTextBox("Selling price");

        _numVariantStock = new NumericUpDown
        {
            Dock = DockStyle.Fill,
            Height = 30,
            Minimum = 0,
            Maximum = 99999,
            Value = 10,
            BackColor = AppTheme.BackgroundInput,
            ForeColor = AppTheme.TextPrimary,
            Font = AppTheme.FontBodyBold,
            Margin = new Padding(2, 0, 4, 0)
        };

        _numVariantMinStock = new NumericUpDown
        {
            Dock = DockStyle.Fill,
            Height = 30,
            Minimum = 0,
            Maximum = 99999,
            Value = 2,
            BackColor = AppTheme.BackgroundInput,
            ForeColor = AppTheme.TextPrimary,
            Font = AppTheme.FontBodyBold,
            Margin = new Padding(2, 0, 4, 0)
        };

        _txtVariantSku = MakeInputTextBox("Optional SKU");

        _btnAddVariant = new Button
        {
            Text = "＋ Add",
            Dock = DockStyle.Fill,
            Height = 30,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            Cursor = Cursors.Hand,
            Margin = new Padding(2, 0, 0, 0)
        };
        AppTheme.StylePrimaryButton(_btnAddVariant);
        _btnAddVariant.Click += (_, __) => AddVariantRow();

        tblEntry.Controls.Add(_txtVariantColor, 0, 1);
        tblEntry.Controls.Add(_txtVariantSize, 1, 1);
        tblEntry.Controls.Add(_txtVariantCostPrice, 2, 1);
        tblEntry.Controls.Add(_txtVariantPrice, 3, 1);
        tblEntry.Controls.Add(_numVariantStock, 4, 1);
        tblEntry.Controls.Add(_numVariantMinStock, 5, 1);
        tblEntry.Controls.Add(_txtVariantSku, 6, 1);
        tblEntry.Controls.Add(_btnAddVariant, 7, 1);

        pnlEntryBox.Controls.Add(tblEntry);

        // 3. DataGridView of variants
        _gridVariants = new DataGridView
        {
            Dock = DockStyle.Fill,
            Height = 220,
            BackgroundColor = AppTheme.BackgroundCard,
            BorderStyle = BorderStyle.FixedSingle,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
            RowHeadersVisible = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            EnableHeadersVisualStyles = false,
            RowTemplate = { Height = 34 },
            Font = new Font("Segoe UI", 9.5f),
            Margin = new Padding(0, 4, 0, 4)
        };

        _gridVariants.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = AppTheme.NavyPrimary,
            ForeColor = AppTheme.SecondaryBackground,
                SelectionBackColor = AppTheme.NavyPrimary,
                SelectionForeColor = AppTheme.SecondaryBackground,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            Alignment = DataGridViewContentAlignment.MiddleLeft,
            Padding = new Padding(8, 0, 0, 0)
        };

        _gridVariants.DefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = AppTheme.BackgroundPanel,
            ForeColor = AppTheme.TextPrimary,
            SelectionBackColor = AppTheme.AccentPrimary,
            SelectionForeColor = AppTheme.TextOnAccent,
            Padding = new Padding(8, 0, 0, 0)
        };

        _gridVariants.Columns.Add(new DataGridViewTextBoxColumn { Name = "ColColor", HeaderText = "Color", FillWeight = 12, MinimumWidth = 70 });
        _gridVariants.Columns.Add(new DataGridViewTextBoxColumn { Name = "ColSize", HeaderText = "Size / Weight", FillWeight = 13, MinimumWidth = 80 });
        _gridVariants.Columns.Add(new DataGridViewTextBoxColumn { Name = "ColCostPrice", HeaderText = "Purchase Cost (PKR)", FillWeight = 14, MinimumWidth = 90 });
        _gridVariants.Columns.Add(new DataGridViewTextBoxColumn { Name = "ColPrice", HeaderText = "Selling Price (PKR)", FillWeight = 14, MinimumWidth = 90 });
        _gridVariants.Columns.Add(new DataGridViewTextBoxColumn { Name = "ColMargin", HeaderText = "Margin / Profit", FillWeight = 15, MinimumWidth = 95, ReadOnly = true });
        _gridVariants.Columns.Add(new DataGridViewTextBoxColumn { Name = "ColStock", HeaderText = "Stock", FillWeight = 9, MinimumWidth = 60 });
        _gridVariants.Columns.Add(new DataGridViewTextBoxColumn { Name = "ColMinStock", HeaderText = "Min Alert", FillWeight = 9, MinimumWidth = 60 });
        _gridVariants.Columns.Add(new DataGridViewTextBoxColumn { Name = "ColSku", HeaderText = "SKU / Barcode", FillWeight = 14, MinimumWidth = 85 });

        var btnDelCol = new DataGridViewButtonColumn
        {
            Name = "ColDelete",
            HeaderText = "Action",
            Text = "✕ Remove",
            UseColumnTextForButtonValue = true,
            FillWeight = 10,
            MinimumWidth = 65
        };
        _gridVariants.Columns.Add(btnDelCol);

        _gridVariants.CellContentClick += (s, e) =>
        {
            if (e.RowIndex >= 0 && e.ColumnIndex == _gridVariants.Columns["ColDelete"].Index)
            {
                _gridVariants.Rows.RemoveAt(e.RowIndex);
                UpdateVariantSummary();
            }
        };

        _gridVariants.CellValueChanged += (s, e) =>
        {
            if (e.RowIndex >= 0)
            {
                var colName = _gridVariants.Columns[e.ColumnIndex].Name;
                if (colName == "ColCostPrice" || colName == "ColPrice")
                {
                    var row = _gridVariants.Rows[e.RowIndex];
                    decimal.TryParse(row.Cells["ColCostPrice"].Value?.ToString(), out var cost);
                    decimal.TryParse(row.Cells["ColPrice"].Value?.ToString(), out var price);
                    decimal margin = price - cost;
                    decimal marginPct = cost > 0 ? ((margin / cost) * 100m) : 0m;
                    string marginStr = margin >= 0 ? $"+{margin:0.##} ({marginPct:0}%)" : $"{margin:0.##} ({marginPct:0}%)";
                    row.Cells["ColMargin"].Value = marginStr;
                }
            }
            UpdateVariantSummary();
        };

        // 4. Summary Footer Label
        _lblVariantCountSummary = new Label
        {
            Text = "Total Variant Stock: 0 units across 0 variants",
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            ForeColor = AppTheme.AccentSuccess,
            Dock = DockStyle.Fill,
            Height = 28,
            TextAlign = ContentAlignment.MiddleLeft,
            Margin = new Padding(0, 4, 0, 0)
        };

        card.Controls.Add(pnlVarHeader, 0, 0);
        card.Controls.Add(pnlEntryBox, 0, 1);
        card.Controls.Add(_gridVariants, 0, 2);
        card.Controls.Add(_lblVariantCountSummary, 0, 3);

        return card;
    }

    private void OnUnitChanged()
    {
        var unit = _cmbUnit.SelectedItem?.ToString()?.Trim() ?? "Pcs";
        var uLower = unit.ToLowerInvariant();

        if (uLower == "kg" || uLower.Contains("kilo"))
        {
            if (_lblSellingPrice != null) _lblSellingPrice.Text = $"Selling Price (PKR per {unit}) *";
            if (_lblPurchasePrice != null) _lblPurchasePrice.Text = $"Purchase Cost (Cost per {unit})";
            if (_lblColSizeTitle != null) _lblColSizeTitle.Text = $"Weights ({unit}) *";
            if (_txtVariantColor != null) _txtVariantColor.PlaceholderText = "Colors: e.g. Black, Red, Blue";
            if (_txtVariantSize != null) _txtVariantSize.PlaceholderText = $"Weights: e.g. 1 {unit}, 2.5 {unit}, 5 {unit}";
            if (_btnQuickSizes != null) _btnQuickSizes.Text = $"⚡ Preset Weights (1-25 {unit})";
            if (_gridVariants?.Columns["ColSize"] != null)
                _gridVariants.Columns["ColSize"].HeaderText = $"Weight ({unit})";
        }
        else if (uLower == "g" || uLower == "gm" || uLower.Contains("gram"))
        {
            if (_lblSellingPrice != null) _lblSellingPrice.Text = $"Selling Price (PKR per {unit}) *";
            if (_lblPurchasePrice != null) _lblPurchasePrice.Text = $"Purchase Cost (Cost per {unit})";
            if (_lblColSizeTitle != null) _lblColSizeTitle.Text = $"Weights ({unit}) *";
            if (_txtVariantColor != null) _txtVariantColor.PlaceholderText = "Colors: e.g. Black, Red, Blue";
            if (_txtVariantSize != null) _txtVariantSize.PlaceholderText = $"Weights: e.g. 250 {unit}, 500 {unit}";
            if (_btnQuickSizes != null) _btnQuickSizes.Text = $"⚡ Preset Grams (100-1000{unit})";
            if (_gridVariants?.Columns["ColSize"] != null)
                _gridVariants.Columns["ColSize"].HeaderText = $"Weight ({unit})";
        }
        else if (uLower == "ft" || uLower.Contains("foot") || uLower.Contains("feet"))
        {
            if (_lblSellingPrice != null) _lblSellingPrice.Text = $"Selling Price (PKR per {unit}) *";
            if (_lblPurchasePrice != null) _lblPurchasePrice.Text = $"Purchase Cost (Cost per {unit})";
            if (_lblColSizeTitle != null) _lblColSizeTitle.Text = $"Lengths ({unit}) *";
            if (_txtVariantColor != null) _txtVariantColor.PlaceholderText = "Colors: e.g. Black, Red, Blue";
            if (_txtVariantSize != null) _txtVariantSize.PlaceholderText = $"Lengths: e.g. 3 {unit}, 5 {unit}, 6 {unit}";
            if (_btnQuickSizes != null) _btnQuickSizes.Text = $"⚡ Preset Lengths (3-8 {unit})";
            if (_gridVariants?.Columns["ColSize"] != null)
                _gridVariants.Columns["ColSize"].HeaderText = $"Length ({unit})";
        }
        else if (uLower == "m" || uLower == "meter" || uLower == "metre" || uLower == "yd" || uLower.Contains("yard"))
        {
            if (_lblSellingPrice != null) _lblSellingPrice.Text = $"Selling Price (PKR per {unit}) *";
            if (_lblPurchasePrice != null) _lblPurchasePrice.Text = $"Purchase Cost (Cost per {unit})";
            if (_lblColSizeTitle != null) _lblColSizeTitle.Text = $"Lengths ({unit}) *";
            if (_txtVariantColor != null) _txtVariantColor.PlaceholderText = "Colors: e.g. Black, Red, Blue";
            if (_txtVariantSize != null) _txtVariantSize.PlaceholderText = $"Lengths: e.g. 2 {unit}, 5 {unit}";
            if (_btnQuickSizes != null) _btnQuickSizes.Text = $"⚡ Preset Lengths (1-10 {unit})";
            if (_gridVariants?.Columns["ColSize"] != null)
                _gridVariants.Columns["ColSize"].HeaderText = $"Length ({unit})";
        }
        else if (uLower == "box" || uLower == "doz" || uLower == "dozen" || uLower == "pack" || uLower == "pair" || uLower == "set")
        {
            if (_lblSellingPrice != null) _lblSellingPrice.Text = $"Selling Price (PKR per {unit}) *";
            if (_lblPurchasePrice != null) _lblPurchasePrice.Text = $"Purchase Cost (Cost per {unit})";
            if (_lblColSizeTitle != null) _lblColSizeTitle.Text = $"Variants / Packs ({unit})";
            if (_txtVariantColor != null) _txtVariantColor.PlaceholderText = "Colors: e.g. Black, Red, Blue";
            if (_txtVariantSize != null) _txtVariantSize.PlaceholderText = $"Packs: e.g. Pack of 3, 6, 12";
            if (_btnQuickSizes != null) _btnQuickSizes.Text = $"⚡ Preset Pack Sizes";
            if (_gridVariants?.Columns["ColSize"] != null)
                _gridVariants.Columns["ColSize"].HeaderText = $"Variant ({unit})";
        }
        else
        {
            if (_lblSellingPrice != null) _lblSellingPrice.Text = string.Equals(unit, "Pcs", StringComparison.OrdinalIgnoreCase) ? "Selling Price (Retail / Piece) *" : $"Selling Price (PKR per {unit}) *";
            if (_lblPurchasePrice != null) _lblPurchasePrice.Text = string.Equals(unit, "Pcs", StringComparison.OrdinalIgnoreCase) ? "Purchase Cost (Cost per Piece)" : $"Purchase Cost (Cost per {unit})";
            if (_lblColSizeTitle != null) _lblColSizeTitle.Text = "Sizes (e.g. S, M, L, XL)";
            if (_txtVariantColor != null) _txtVariantColor.PlaceholderText = "Colors: e.g. Black, Red, Blue";
            if (_txtVariantSize != null) _txtVariantSize.PlaceholderText = "Sizes: e.g. S, M, L, XL, 42";
            if (_btnQuickSizes != null) _btnQuickSizes.Text = "⚡ Preset Sizes (S-XXL)";
            if (_gridVariants?.Columns["ColSize"] != null)
                _gridVariants.Columns["ColSize"].HeaderText = "Size";
        }
    }

    private static double? TryExtractNumber(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var match = System.Text.RegularExpressions.Regex.Match(text.Trim(), @"^([0-9]+(\.[0-9]+)?)");
        if (match.Success && double.TryParse(match.Groups[1].Value, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double val))
        {
            return val;
        }
        return null;
    }

    private void AddVariantRow(string? color = null, string? size = null, int? stock = null, int? minStock = null, string? sku = null, decimal? additionalPrice = null, decimal? explicitPrice = null, decimal? purchasePrice = null, int? id = null)
    {
        var rawColor = (color ?? _txtVariantColor.Text).Trim();
        var rawSize = (size ?? _txtVariantSize.Text).Trim();
        var st = stock ?? (int)_numVariantStock.Value;
        var ms = minStock ?? (int)_numVariantMinStock.Value;
        var sk = sku ?? _txtVariantSku.Text.Trim();

        if (string.IsNullOrWhiteSpace(rawColor) && string.IsNullOrWhiteSpace(rawSize))
        {
            UIHelper.ShowWarning("Please enter at least a Color or Size/Weight for the variant.");
            return;
        }

        // Support comma, semicolon, slash separation for multiple colors/sizes simultaneously
        var colorList = rawColor.Split(new[] { ',', ';', '/' }, StringSplitOptions.RemoveEmptyEntries)
                                .Select(c => c.Trim())
                                .Where(c => !string.IsNullOrEmpty(c))
                                .ToList();
        if (colorList.Count == 0) colorList.Add("");

        var sizeList = rawSize.Split(new[] { ',', ';', '/' }, StringSplitOptions.RemoveEmptyEntries)
                              .Select(s => s.Trim())
                              .Where(s => !string.IsNullOrEmpty(s))
                              .ToList();
        if (sizeList.Count == 0) sizeList.Add("");

        decimal.TryParse(_txtPurchasePrice.Text, out var baseCost);
        decimal.TryParse(_txtSellingPrice.Text, out var basePrice);
        var unit = _cmbUnit.SelectedItem?.ToString() ?? "Pcs";

        int addedCount = 0;
        foreach (var c in colorList)
        {
            foreach (var s in sizeList)
            {
                if (string.IsNullOrWhiteSpace(c) && string.IsNullOrWhiteSpace(s))
                    continue;

                // Check for duplicate combination in grid
                bool exists = false;
                foreach (DataGridViewRow existingRow in _gridVariants.Rows)
                {
                    var rc = existingRow.Cells["ColColor"].Value?.ToString()?.Trim() ?? "";
                    var rs = existingRow.Cells["ColSize"].Value?.ToString()?.Trim() ?? "";
                    if (string.Equals(rc, c, StringComparison.OrdinalIgnoreCase) &&
                        string.Equals(rs, s, StringComparison.OrdinalIgnoreCase))
                    {
                        exists = true;
                        break;
                    }
                }
                if (exists) continue;

                decimal varCost;
                if (purchasePrice.HasValue && purchasePrice.Value >= 0)
                {
                    varCost = purchasePrice.Value;
                }
                else if (!string.IsNullOrWhiteSpace(_txtVariantCostPrice.Text) && decimal.TryParse(_txtVariantCostPrice.Text, out var cFromTxt) && cFromTxt >= 0)
                {
                    varCost = cFromTxt;
                }
                else
                {
                    varCost = POSBilling.Business.Helpers.CostCalculator.CalculateCostFromSizeAndUnit(baseCost, unit, s);
                }

                decimal varPrice;
                if (explicitPrice.HasValue)
                {
                    varPrice = explicitPrice.Value;
                }
                else if (additionalPrice.HasValue)
                {
                    varPrice = basePrice + additionalPrice.Value;
                }
                else if (!string.IsNullOrWhiteSpace(_txtVariantPrice.Text) && decimal.TryParse(_txtVariantPrice.Text, out var pFromTxt))
                {
                    varPrice = pFromTxt;
                }
                else
                {
                    var numVal = TryExtractNumber(s);
                    if (numVal.HasValue && basePrice > 0 && unit != "Pcs")
                    {
                        varPrice = (decimal)numVal.Value * basePrice;
                    }
                    else
                    {
                        varPrice = basePrice;
                    }
                }

                decimal margin = varPrice - varCost;
                decimal marginPct = varCost > 0 ? ((margin / varCost) * 100m) : 0m;
                string marginStr = margin >= 0 ? $"+{margin:0.##} ({marginPct:0}%)" : $"{margin:0.##} ({marginPct:0}%)";

                string itemSku = sk;
                if (!string.IsNullOrWhiteSpace(sk) && (colorList.Count > 1 || sizeList.Count > 1))
                {
                    var suffixParts = new List<string>();
                    if (!string.IsNullOrWhiteSpace(c)) suffixParts.Add(c.Replace(" ", ""));
                    if (!string.IsNullOrWhiteSpace(s)) suffixParts.Add(s.Replace(" ", ""));
                    if (suffixParts.Count > 0)
                        itemSku = $"{sk}-{string.Join("-", suffixParts)}";
                }

                int rowIdx = _gridVariants.Rows.Add(c, s, varCost.ToString("0.##"), varPrice.ToString("0.##"), marginStr, st.ToString(), ms.ToString(), itemSku);
                if (id.HasValue && id.Value > 0)
                {
                    _gridVariants.Rows[rowIdx].Tag = id.Value;
                }
                addedCount++;
            }
        }

        if (color == null && size == null)
        {
            _txtVariantColor.Text = "";
            _txtVariantSize.Text = "";
            _txtVariantCostPrice.Text = "";
            _txtVariantPrice.Text = "";
            _txtVariantSku.Text = "";
            _txtVariantColor.Focus();
        }

        UpdateVariantSummary();
    }

    private void OpenBulkMatrixGenerator()
    {
        decimal.TryParse(_txtPurchasePrice.Text, out var baseCost);
        decimal.TryParse(_txtSellingPrice.Text, out var basePrice);
        var unit = _cmbUnit.SelectedItem?.ToString() ?? "Pcs";

        using var dlg = new BulkVariantMatrixDialog(unit, baseCost, basePrice);
        if (dlg.ShowDialog(this) == DialogResult.OK && dlg.GeneratedVariants.Count > 0)
        {
            int addedCount = 0;
            foreach (var v in dlg.GeneratedVariants)
            {
                bool exists = false;
                foreach (DataGridViewRow row in _gridVariants.Rows)
                {
                    var rc = row.Cells["ColColor"].Value?.ToString()?.Trim() ?? "";
                    var rs = row.Cells["ColSize"].Value?.ToString()?.Trim() ?? "";
                    if (string.Equals(rc, v.Color, StringComparison.OrdinalIgnoreCase) &&
                        string.Equals(rs, v.Size, StringComparison.OrdinalIgnoreCase))
                    {
                        exists = true;
                        break;
                    }
                }

                if (!exists)
                {
                    decimal margin = v.SellingPrice - v.PurchaseCost;
                    decimal marginPct = v.PurchaseCost > 0 ? ((margin / v.PurchaseCost) * 100m) : 0m;
                    string marginStr = margin >= 0 ? $"+{margin:0.##} ({marginPct:0}%)" : $"{margin:0.##} ({marginPct:0}%)";

                    _gridVariants.Rows.Add(
                        v.Color,
                        v.Size,
                        v.PurchaseCost.ToString("0.##"),
                        v.SellingPrice.ToString("0.##"),
                        marginStr,
                        v.Stock.ToString(),
                        v.MinStock.ToString(),
                        v.Sku
                    );
                    addedCount++;
                }
            }

            UpdateVariantSummary();
            UIHelper.ShowSuccess($"Successfully added {addedCount} variant combinations to the product!");
        }
    }

    private void QuickAddSizes()
    {
        var rawColors = _txtVariantColor.Text.Trim();
        var defaultStock = (int)_numVariantStock.Value;
        var defaultMinStock = (int)_numVariantMinStock.Value;
        var unit = _cmbUnit.SelectedItem?.ToString() ?? "Pcs";

        decimal.TryParse(_txtPurchasePrice.Text, out var baseCost);
        decimal.TryParse(_txtSellingPrice.Text, out var basePrice);

        string[] presets;
        var uLower = unit.ToLowerInvariant();
        if (uLower == "kg" || uLower.Contains("kilo"))
            presets = new[] { "1 Kg", "2 Kg", "2.5 Kg", "5 Kg", "7.5 Kg", "10 Kg", "15 Kg", "20 Kg", "25 Kg" };
        else if (uLower == "g" || uLower == "gm" || uLower.Contains("gram"))
            presets = new[] { "100 g", "250 g", "500 g", "1000 g" };
        else if (uLower == "ft" || uLower.Contains("foot") || uLower.Contains("feet"))
            presets = new[] { "3 Ft", "4 Ft", "5 Ft", "6 Ft", "7 Ft", "8 Ft" };
        else if (uLower == "m" || uLower == "meter" || uLower == "metre" || uLower == "yd")
            presets = new[] { "1 m", "2 m", "3 m", "5 m", "10 m" };
        else if (uLower == "box" || uLower == "doz" || uLower == "dozen" || uLower == "pack" || uLower == "pair" || uLower == "set")
            presets = new[] { "1 " + unit, "2 " + unit, "3 " + unit, "5 " + unit, "10 " + unit };
        else
            presets = new[] { "S", "M", "L", "XL", "XXL" };

        var colorList = rawColors.Split(new[] { ',', ';', '/' }, StringSplitOptions.RemoveEmptyEntries)
                                 .Select(c => c.Trim())
                                 .Where(c => !string.IsNullOrEmpty(c))
                                 .ToList();
        if (colorList.Count == 0) colorList.Add("");

        foreach (var col in colorList)
        {
            foreach (var sz in presets)
            {
                decimal? varCost = POSBilling.Business.Helpers.CostCalculator.CalculateCostFromSizeAndUnit(baseCost, unit, sz);
                decimal? addPrice = null;
                var numVal = TryExtractNumber(sz);
                if (numVal.HasValue && basePrice > 0 && unit != "Pcs")
                {
                    decimal totalVarPrice = (decimal)numVal.Value * basePrice;
                    addPrice = totalVarPrice - basePrice;
                }

                AddVariantRow(col, sz, defaultStock, defaultMinStock, "", additionalPrice: addPrice, purchasePrice: varCost);
            }
        }
    }

    private void UpdateVariantSummary()
    {
        int totalStock = 0;
        int count = _gridVariants.Rows.Count;

        foreach (DataGridViewRow row in _gridVariants.Rows)
        {
            if (int.TryParse(row.Cells["ColStock"].Value?.ToString(), out int q))
            {
                totalStock += q;
            }
        }

        _lblVariantCountSummary.Text = $"Total Variant Stock: {totalStock} units across {count} variants (Synchronized with product inventory)";

        if (_txtCurrentStock != null && _lblCurrentStock != null)
        {
            if (count > 0)
            {
                _txtCurrentStock.Text = totalStock.ToString();
                _txtCurrentStock.ReadOnly = true;
                _txtCurrentStock.Enabled = false;
                _lblCurrentStock.Text = "Current Stock (Auto-Summed from Variants)";
            }
            else
            {
                _txtCurrentStock.ReadOnly = false;
                _txtCurrentStock.Enabled = true;
                _lblCurrentStock.Text = "Current Stock (Initial / On-Hand) *";
            }
        }
    }

    // ── Helper Builders ───────────────────────────────────────────────────────

    private static TableLayoutPanel CreateCardTable(int rowCount)
    {
        var card = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            ColumnCount = 1,
            RowCount = rowCount,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = AppTheme.BackgroundPanel,
            Padding = new Padding(18, 14, 18, 16),
            Margin = new Padding(0, 0, 0, 16)
        };
        card.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        card.Paint += (s, e) =>
        {
            using var pen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, card.Width - 1, card.Height - 1);
        };
        return card;
    }

    private static Label CreateCardHeader(string title) => new()
    {
        Text = title,
        Font = new Font("Segoe UI", 11f, FontStyle.Bold),
        ForeColor = AppTheme.AccentPrimary,
        Dock = DockStyle.Fill,
        Height = 26,
        Margin = new Padding(0, 0, 0, 6)
    };

    private static Panel CreateField(string labelText, Control control, int height = 62)
    {
        var pnl = new Panel
        {
            Dock = DockStyle.Fill,
            Height = height,
            Margin = new Padding(4, 2, 4, 4)
        };

        var lbl = new Label
        {
            Text = labelText,
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            ForeColor = AppTheme.TextSecondary,
            Dock = DockStyle.Top,
            Height = 22,
            TextAlign = ContentAlignment.BottomLeft
        };

        control.Dock = DockStyle.Bottom;
        control.Height = 32;

        pnl.Controls.Add(lbl);
        pnl.Controls.Add(control);
        return pnl;
    }

    private static Panel CreateFieldWithLabel(string labelText, Control control, out Label labelRef, int height = 62)
    {
        var pnl = new Panel
        {
            Dock = DockStyle.Fill,
            Height = height,
            Margin = new Padding(4, 2, 4, 4)
        };

        labelRef = new Label
        {
            Text = labelText,
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            ForeColor = AppTheme.TextSecondary,
            Dock = DockStyle.Top,
            Height = 22,
            TextAlign = ContentAlignment.BottomLeft
        };

        control.Dock = DockStyle.Bottom;
        control.Height = 32;

        pnl.Controls.Add(labelRef);
        pnl.Controls.Add(control);
        return pnl;
    }

    private static Label MakeMiniLabel(string text) => new()
    {
        Text = text,
        Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
        ForeColor = AppTheme.TextSecondary,
        Dock = DockStyle.Fill,
        TextAlign = ContentAlignment.BottomLeft,
        Margin = new Padding(2, 0, 4, 0)
    };

    private static TextBox MakeTextBox(string placeholder) => new()
    {
        PlaceholderText = placeholder,
        BackColor = AppTheme.BackgroundInput,
        ForeColor = AppTheme.TextPrimary,
        BorderStyle = BorderStyle.FixedSingle,
        Font = AppTheme.FontBody,
        Height = 32
    };

    private static TextBox MakeInputTextBox(string placeholder) => new()
    {
        PlaceholderText = placeholder,
        BackColor = AppTheme.BackgroundInput,
        ForeColor = AppTheme.TextPrimary,
        BorderStyle = BorderStyle.FixedSingle,
        Font = AppTheme.FontBody,
        Dock = DockStyle.Fill,
        Height = 30,
        Margin = new Padding(2, 0, 4, 0)
    };

    private static ComboBox MakeComboBox() => new()
    {
        DropDownStyle = ComboBoxStyle.DropDownList,
        BackColor = AppTheme.BackgroundInput,
        ForeColor = AppTheme.TextPrimary,
        FlatStyle = FlatStyle.Flat,
        Font = AppTheme.FontBody,
        Height = 32
    };

    // ── Data Loading ──────────────────────────────────────────────────────────

    private async Task LoadLookupDataAsync()
    {
        try
        {
            // Load categories
            var categories = await _dbContext.Categories
                .Where(c => c.IsActive).OrderBy(c => c.Name).ToListAsync();
            if (categories.Count == 0)
            {
                var defaultCat = new Category { Name = "General", Description = "General Products", IsActive = true, CreatedAt = DateTime.Now };
                _dbContext.Categories.Add(defaultCat);
                await _dbContext.SaveChangesAsync();
                categories.Add(defaultCat);
            }
            _cmbCategory.DisplayMember = nameof(Category.Name);
            _cmbCategory.ValueMember   = nameof(Category.Id);
            _cmbCategory.DataSource    = categories;

            // Load brands
            var brands = await _dbContext.Brands
                .Where(b => b.IsActive).OrderBy(b => b.Name).ToListAsync();
            var brandList = new List<Brand> { new Brand { Id = 0, Name = "— None —" } };
            brandList.AddRange(brands);
            _cmbBrand.DisplayMember = nameof(Brand.Name);
            _cmbBrand.ValueMember   = nameof(Brand.Id);
            _cmbBrand.DataSource    = brandList;

            // Load units of measurement from database
            var dbUnits = await _dbContext.UnitsOfMeasure
                .Where(u => u.IsActive).OrderBy(u => u.Name).ToListAsync();
            var unitList = new List<string>();
            foreach (var u in dbUnits)
            {
                var sym = !string.IsNullOrWhiteSpace(u.Symbol) ? u.Symbol.Trim() : u.Name.Trim();
                if (!unitList.Contains(sym, StringComparer.OrdinalIgnoreCase))
                {
                    unitList.Add(sym);
                }
            }
            if (unitList.Count == 0)
            {
                unitList.AddRange(new[] { "Pcs", "Pair" });
            }

            _cmbUnit.Items.Clear();
            _cmbUnit.Items.AddRange(unitList.Cast<object>().ToArray());

            // If editing, populate fields
            if (_productId.HasValue)
            {
                var p = await _productService.GetByIdAsync(_productId.Value);
                if (p is not null)
                {
                    _txtName.Text          = p.Name;
                    _txtBarcode.Text       = p.Barcode ?? string.Empty;
                    _txtDescription.Text   = p.Description ?? string.Empty;

                    if (categories.Any(c => c.Id == p.CategoryId))
                        _cmbCategory.SelectedValue = p.CategoryId;
                    else if (_cmbCategory.Items.Count > 0)
                        _cmbCategory.SelectedIndex = 0;

                    if (p.BrandId.HasValue && brands.Any(b => b.Id == p.BrandId.Value))
                        _cmbBrand.SelectedValue = p.BrandId.Value;
                    else
                        _cmbBrand.SelectedIndex = 0;
                    _txtSport.Text         = p.Sport ?? string.Empty;
                    _txtMaterial.Text      = p.Material ?? string.Empty;
                    _txtWarrantyDays.Text  = p.WarrantyDays?.ToString() ?? "0";
                    _txtPurchasePrice.Text = p.PurchasePrice.ToString("0.##");
                    _txtSellingPrice.Text  = p.SellingPrice.ToString("0.##");
                    _txtCurrentStock.Text  = p.CurrentStock.ToString();
                    _txtMinimumStock.Text  = p.MinimumStock.ToString();
                    _txtImagePath.Text     = p.ImagePath ?? string.Empty;

                    // Set unit
                    var unitStr = string.IsNullOrWhiteSpace(p.Unit) ? "Pcs" : p.Unit;
                    if (!_cmbUnit.Items.Contains(unitStr))
                    {
                        _cmbUnit.Items.Add(unitStr);
                    }
                    var uIdx = _cmbUnit.Items.IndexOf(unitStr);
                    _cmbUnit.SelectedIndex = uIdx >= 0 ? uIdx : 0;
                    OnUnitChanged();

                    // Set gender
                    var gIdx = _cmbGender.Items.IndexOf(p.Gender ?? "");
                    _cmbGender.SelectedIndex = gIdx >= 0 ? gIdx : 0;

                    // Load variants with their respective saved MinimumStock thresholds, purchase cost, and additional prices!
                    if (p.Variants != null && p.Variants.Count > 0)
                    {
                        foreach (var v in p.Variants)
                        {
                            AddVariantRow(v.Color, v.Size, v.CurrentStock, v.MinimumStock, v.Sku, additionalPrice: v.AdditionalPrice, purchasePrice: v.PurchasePrice, id: v.Id);
                        }
                    }
                    UpdateVariantSummary();
                }
            }
            else
            {
                if (_cmbUnit.SelectedIndex < 0 && _cmbUnit.Items.Count > 0)
                {
                    _cmbUnit.SelectedIndex = 0;
                }
                OnUnitChanged();
            }
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Failed to load product editor: {ex.Message}");
            DialogResult = DialogResult.Abort;
            Close();
        }
    }

    private void BrowseImage()
    {
        using var dlg = new OpenFileDialog
        {
            Filter = "Image Files|*.png;*.jpg;*.jpeg;*.bmp;*.gif|All Files|*.*"
        };
        if (dlg.ShowDialog(this) == DialogResult.OK)
            _txtImagePath.Text = dlg.FileName;
    }

    // ── Save ──────────────────────────────────────────────────────────────────

    private async Task SaveAsync()
    {
        var name = _txtName.Text.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            UIHelper.ShowWarning("Please enter a product name.");
            return;
        }

        int? categoryId = null;
        if (_cmbCategory.SelectedValue is int cId && cId > 0)
        {
            categoryId = cId;
        }
        else if (_cmbCategory.SelectedItem is Category cat && cat.Id > 0)
        {
            categoryId = cat.Id;
        }

        if (!categoryId.HasValue)
        {
            UIHelper.ShowWarning("Please select a category.");
            _cmbCategory.Focus();
            return;
        }

        if (!decimal.TryParse(_txtPurchasePrice.Text, out var purchasePrice) ||
            !decimal.TryParse(_txtSellingPrice.Text, out var sellingPrice))
        {
            UIHelper.ShowWarning("Please enter valid numeric values for prices.");
            return;
        }

        if (purchasePrice < 0)
        {
            UIHelper.ShowWarning("Purchase price cannot be negative.");
            _txtPurchasePrice.Focus();
            return;
        }

        if (sellingPrice <= purchasePrice)
        {
            UIHelper.ShowWarning($"Selling Price ({UIHelper.FormatCurrency(sellingPrice)}) must be greater than Purchase Price ({UIHelper.FormatCurrency(purchasePrice)}).");
            _txtSellingPrice.Focus();
            return;
        }

        int? warrantyDays = null;
        if (int.TryParse(_txtWarrantyDays.Text, out var wd) && wd > 0)
            warrantyDays = wd;

        int? brandId = null;
        if (_cmbBrand.SelectedValue is int bid && bid > 0)
        {
            brandId = bid;
        }
        else if (_cmbBrand.SelectedItem is Brand br && br.Id > 0)
        {
            brandId = br.Id;
        }

        var gender  = _cmbGender.SelectedItem?.ToString();
        if (string.IsNullOrWhiteSpace(gender)) gender = null;
        var unit = _cmbUnit.SelectedItem?.ToString() ?? "Pcs";

        // Collect Variants including specific MinimumStock thresholds, custom purchase costs & prices
        var variants = new List<CreateProductVariantDto>();
        foreach (DataGridViewRow row in _gridVariants.Rows)
        {
            var colColor = row.Cells["ColColor"].Value?.ToString()?.Trim();
            var colSize  = row.Cells["ColSize"].Value?.ToString()?.Trim();
            var colSku   = row.Cells["ColSku"].Value?.ToString()?.Trim();
            var costStr  = row.Cells["ColCostPrice"].Value?.ToString()?.Trim();
            var priceStr = row.Cells["ColPrice"].Value?.ToString()?.Trim();
            int.TryParse(row.Cells["ColStock"].Value?.ToString(), out int stockVal);
            int.TryParse(row.Cells["ColMinStock"].Value?.ToString(), out int minVal);

            decimal? varPurchasePrice = null;
            if (decimal.TryParse(costStr, out var cPrice) && cPrice >= 0)
            {
                varPurchasePrice = cPrice;
            }
            else
            {
                varPurchasePrice = POSBilling.Business.Helpers.CostCalculator.CalculateCostFromSizeAndUnit(purchasePrice, unit, colSize);
            }

            decimal? addPrice = null;
            if (decimal.TryParse(priceStr, out var vPrice))
            {
                var threshold = varPurchasePrice ?? purchasePrice;
                if (vPrice <= threshold)
                {
                    var varDesc = string.Join(" ", new[] { colColor, colSize }.Where(x => !string.IsNullOrEmpty(x)));
                    var varLabel = string.IsNullOrEmpty(varDesc) ? "Variant" : $"Variant '{varDesc}'";
                    UIHelper.ShowWarning($"{varLabel} selling price ({UIHelper.FormatCurrency(vPrice)}) must be greater than Purchase Cost ({UIHelper.FormatCurrency(threshold)}).");
                    return;
                }
                addPrice = vPrice - sellingPrice;
            }

            int? varId = row.Tag is int id ? id : (int?)null;
            if (!string.IsNullOrWhiteSpace(colColor) || !string.IsNullOrWhiteSpace(colSize))
            {
                variants.Add(new CreateProductVariantDto(
                    varId,
                    NullIfEmpty(colSize),
                    NullIfEmpty(colColor),
                    NullIfEmpty(colSku),
                    Math.Max(0, stockVal),
                    minVal >= 0 ? minVal : 2,
                    addPrice,
                    varPurchasePrice
                ));
            }
        }

        string? finalImagePath = null;
        var enteredPath = _txtImagePath.Text.Trim();
        if (!string.IsNullOrWhiteSpace(enteredPath))
        {
            finalImagePath = ImageHelper.SaveAndOptimizeProductImage(enteredPath, _productId) ?? NullIfEmpty(enteredPath);
        }

        if (!string.IsNullOrWhiteSpace(finalImagePath))
        {
            ImageCache.Invalidate(finalImagePath);
        }

        if (!int.TryParse(_txtCurrentStock.Text, out var currentStock) || currentStock < 0)
        {
            UIHelper.ShowWarning("Please enter a valid non-negative number for Current Stock.");
            _txtCurrentStock.Focus();
            return;
        }

        if (!int.TryParse(_txtMinimumStock.Text, out var minimumStock) || minimumStock < 0)
        {
            UIHelper.ShowWarning("Please enter a valid non-negative number for Minimum Stock Alert.");
            _txtMinimumStock.Focus();
            return;
        }

        var dto = new CreateProductDto(
            name,
            NullIfEmpty(_txtBarcode.Text),
            NullIfEmpty(_txtDescription.Text),
            categoryId.Value,
            brandId,
            null,
            null,
            NullIfEmpty(_txtSport.Text),
            NullIfEmpty(_txtMaterial.Text),
            gender,
            null,
            warrantyDays,
            purchasePrice,
            sellingPrice,
            finalImagePath,
            variants,
            unit,
            currentStock,
            minimumStock
        );

        try
        {
            if (_productId.HasValue)
                await _productService.UpdateAsync(_productId.Value, dto);
            else
                await _productService.CreateAsync(dto);

            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Save failed: {ex.Message}\n\nInner: {ex.InnerException?.Message}");
        }
    }

    private void OpenBarcodePrintDialog()
    {
        var productName = _txtName.Text.Trim();
        if (string.IsNullOrWhiteSpace(productName))
        {
            UIHelper.ShowWarning("Please enter a Product Name before generating labels.");
            _txtName.Focus();
            return;
        }

        decimal.TryParse(_txtSellingPrice.Text, out var basePrice);
        int.TryParse(_txtCurrentStock.Text, out var baseStock);

        var labelItems = new List<LabelPrintItemDto>();
        var rowMap = new Dictionary<LabelPrintItemDto, DataGridViewRow>();

        if (_gridVariants.Rows.Count > 0)
        {
            foreach (DataGridViewRow row in _gridVariants.Rows)
            {
                if (row.IsNewRow) continue;

                var color = row.Cells["ColColor"].Value?.ToString()?.Trim();
                var size = row.Cells["ColSize"].Value?.ToString()?.Trim();
                var sku = row.Cells["ColSku"].Value?.ToString()?.Trim() ?? string.Empty;
                decimal.TryParse(row.Cells["ColPrice"].Value?.ToString(), out var varPrice);
                int.TryParse(row.Cells["ColStock"].Value?.ToString(), out var varStock);

                var parts = new[] { color, size }.Where(x => !string.IsNullOrWhiteSpace(x));
                string variantLabel = string.Join(" / ", parts);

                var item = new LabelPrintItemDto
                {
                    ProductName = productName,
                    VariantLabel = string.IsNullOrWhiteSpace(variantLabel) ? null : variantLabel,
                    Code = sku,
                    SellingPrice = varPrice > 0 ? varPrice : basePrice,
                    CurrentStock = varStock,
                    PrintQuantity = varStock > 0 ? varStock : 1,
                    IsSelected = true
                };
                labelItems.Add(item);
                rowMap[item] = row;
            }
        }
        else
        {
            labelItems.Add(new LabelPrintItemDto
            {
                ProductName = productName,
                VariantLabel = null,
                Code = _txtBarcode.Text.Trim(),
                SellingPrice = basePrice,
                CurrentStock = baseStock,
                PrintQuantity = baseStock > 0 ? baseStock : 1,
                IsSelected = true
            });
        }

        var barcodeService = _serviceProvider.GetRequiredService<IBarcodeGeneratorService>();
        var settingService = _serviceProvider.GetRequiredService<ISettingService>();

        using var dlg = new BarcodePrintDialog(barcodeService, settingService, labelItems);
        dlg.ShowDialog(this);

        // Sync any newly generated or edited barcodes/SKUs back to the form so Save persists them
        if (_gridVariants.Rows.Count > 0)
        {
            foreach (var kvp in rowMap)
            {
                if (!string.IsNullOrWhiteSpace(kvp.Key.Code))
                {
                    kvp.Value.Cells["ColSku"].Value = kvp.Key.Code;
                }
            }
        }
        else if (labelItems.Count > 0 && !string.IsNullOrWhiteSpace(labelItems[0].Code))
        {
            _txtBarcode.Text = labelItems[0].Code;
        }
    }

    private static string? NullIfEmpty(string? s)
        => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}

