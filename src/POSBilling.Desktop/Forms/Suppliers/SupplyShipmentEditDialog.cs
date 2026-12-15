using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Extensions.DependencyInjection;
using POSBilling.Business.DTOs;
using POSBilling.Business.Interfaces;
using POSBilling.Common.Enums;
using POSBilling.Desktop.Helpers;

namespace POSBilling.Desktop.Forms.Suppliers;

public sealed class SupplyShipmentEditDialog : Form
{
    private readonly int? _shipmentId;
    private readonly SupplyType _initialType;
    private readonly IServiceProvider _serviceProvider;
    private readonly ISupplyService _supplyService;
    private readonly IProductService _productService;
    private readonly ICategoryService _categoryService;
    private readonly IBrandService _brandService;
    private readonly IBillOcrEngine _ocrEngine;

    // Controls - Top Metadata
    private ComboBox _cboType = null!;
    private ComboBox _cboStatus = null!;
    private TextBox _txtPartyName = null!;
    private TextBox _txtPhone = null!;
    private TextBox _txtPort = null!;
    private TextBox _txtInvoiceNumber = null!;
    private DateTimePicker _dtpShipmentDate = null!;
    private DateTimePicker _dtpDueDate = null!;
    private CheckBox _chkHasDueDate = null!;
    private TextBox _txtNotes = null!;
    private Button _btnScanOcr = null!;

    // Grid & Line Items Toolbar
    private ComboBox _cboProductQuickAdd = null!;
    private Button _btnAddSelectedProd = null!;
    private DataGridView _gridItems = null!;

    // Financial Summary Controls
    private TextBox _txtSubTotal = null!;
    private TextBox _txtTax = null!;
    private TextBox _txtDiscount = null!;
    private TextBox _txtGrandTotal = null!;
    private TextBox _txtPaidAmount = null!;
    private TextBox _txtBalanceDue = null!;

    // Catalogs
    private List<ProductDto> _allProducts = new();
    private List<CategoryDto> _allCategories = new();
    private List<BrandDto> _allBrands = new();
    private SupplyShipmentDto? _existingShipment;

    public SupplyShipmentDto? SavedShipment { get; private set; }

    public SupplyShipmentEditDialog(
        IServiceProvider serviceProvider,
        int? shipmentId = null,
        SupplyType defaultType = SupplyType.Import)
    {
        _serviceProvider = serviceProvider;
        _shipmentId = shipmentId;
        _initialType = defaultType;
        _supplyService = serviceProvider.GetRequiredService<ISupplyService>();
        _productService = serviceProvider.GetRequiredService<IProductService>();
        _categoryService = serviceProvider.GetRequiredService<ICategoryService>();
        _brandService = serviceProvider.GetRequiredService<IBrandService>();
        _ocrEngine = serviceProvider.GetRequiredService<IBillOcrEngine>();

        InitializeComponent();
        _ = LoadInitialDataAsync();
    }

    private void InitializeComponent()
    {
        Text = _shipmentId.HasValue ? "Edit Supply Consignment" : "New Supply Consignment / Inward-Outward Order";
        Size = new Size(1260, 840);
        MinimumSize = new Size(1100, 720);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = AppTheme.BackgroundDark;
        ForeColor = AppTheme.TextPrimary;
        Font = AppTheme.FontBody;
        WindowState = FormWindowState.Normal;

        // ── 1. Top Header ────────────────────────────────────────────────────────
        var header = new Panel
        {
            Dock = DockStyle.Top,
            Height = 70,
            BackColor = AppTheme.BackgroundPanel,
            Padding = new Padding(20, 10, 20, 10)
        };

        var lblTitle = new Label
        {
            Text = _shipmentId.HasValue ? "✏️ Edit Supply Consignment Record" : "🚚 Record New Supply Consignment",
            Font = AppTheme.FontTitle,
            ForeColor = AppTheme.AccentPrimary,
            AutoSize = true,
            Location = new Point(20, 12)
        };
        var lblSubtitle = new Label
        {
            Text = "Manage Inward (Procurement/Stock In) and Outward (Export/Distribution) with custom product entry, category & brand tagging.",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            AutoSize = true,
            Location = new Point(22, 42)
        };

        _btnScanOcr = new Button
        {
            Text = "🤖 Scan Bill with AI (RapidOCR)",
            Size = new Size(240, 42),
            BackColor = AppTheme.AccentPrimary,
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = AppTheme.FontButton,
            Anchor = AnchorStyles.Right | AnchorStyles.Top,
            Location = new Point(header.Width - 265, 14),
            Cursor = Cursors.Hand
        };
        _btnScanOcr.FlatAppearance.BorderSize = 0;
        _btnScanOcr.Click += BtnScanOcr_Click;
        _btnScanOcr.Visible = (_initialType == SupplyType.Import);

        header.Controls.AddRange(new Control[] { lblTitle, lblSubtitle, _btnScanOcr });

        // ── 2. Bottom Footer ─────────────────────────────────────────────────────
        var footer = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 65,
            BackColor = AppTheme.BackgroundPanel,
            Padding = new Padding(20, 12, 20, 12)
        };

        var btnSave = new Button
        {
            Text = "💾 Save Consignment & Sync Inventory",
            Size = new Size(290, 42),
            BackColor = AppTheme.AccentSuccess,
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = AppTheme.FontButton,
            Anchor = AnchorStyles.Right | AnchorStyles.Top,
            Location = new Point(footer.Width - 430, 11),
            Cursor = Cursors.Hand
        };
        btnSave.FlatAppearance.BorderSize = 0;
        btnSave.Click += async (s, e) => await SaveShipmentAsync();

        var btnCancel = new Button
        {
            Text = "Cancel",
            Size = new Size(120, 42),
            BackColor = AppTheme.BackgroundCard,
            ForeColor = AppTheme.TextSecondary,
            FlatStyle = FlatStyle.Flat,
            Font = AppTheme.FontButton,
            Anchor = AnchorStyles.Right | AnchorStyles.Top,
            Location = new Point(footer.Width - 130, 11),
            Cursor = Cursors.Hand
        };
        btnCancel.FlatAppearance.BorderColor = AppTheme.BorderDefault;
        btnCancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };

        footer.Controls.AddRange(new Control[] { btnSave, btnCancel });

        // ── 3. Main Center Layout ────────────────────────────────────────────────
        var mainContainer = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.BackgroundDark,
            Padding = new Padding(16)
        };

        // ── 3.1 Metadata Section Panel (Responsive TableLayoutPanel) ──────────────
        var pnlMetaCard = new Panel
        {
            Dock = DockStyle.Top,
            Height = 155,
            BackColor = AppTheme.BackgroundCard,
            Padding = new Padding(12),
            Margin = new Padding(0, 0, 0, 12)
        };
        pnlMetaCard.Paint += (s, e) =>
        {
            using var p = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(p, 0, 0, pnlMetaCard.Width - 1, pnlMetaCard.Height - 1);
        };

        var metaLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 5,
            RowCount = 2,
            BackColor = Color.Transparent
        };
        metaLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 18f));
        metaLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 18f));
        metaLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 24f));
        metaLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 18f));
        metaLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 22f));

        metaLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));
        metaLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));

        // Row 1 Controls
        _cboType = new ComboBox
        {
            Dock = DockStyle.Fill,
            DropDownStyle = ComboBoxStyle.DropDownList,
            BackColor = AppTheme.BackgroundDark,
            ForeColor = AppTheme.TextPrimary,
            FlatStyle = FlatStyle.Flat
        };
        _cboType.Items.Add("Import (Inward)");
        _cboType.Items.Add("Export (Outward)");
        _cboType.SelectedIndex = _initialType == SupplyType.Import ? 0 : 1;
        _cboType.SelectedIndexChanged += async (s, e) =>
        {
            _btnScanOcr.Visible = (_cboType.SelectedIndex == 0);
            if (string.IsNullOrWhiteSpace(_txtInvoiceNumber.Text) || _txtInvoiceNumber.Text.StartsWith("IMP-") || _txtInvoiceNumber.Text.StartsWith("EXP-"))
            {
                var t = _cboType.SelectedIndex == 0 ? SupplyType.Import : SupplyType.Export;
                _txtInvoiceNumber.Text = await _supplyService.GenerateNextInvoiceNumberAsync(t);
            }
        };

        _cboStatus = new ComboBox
        {
            Dock = DockStyle.Fill,
            DropDownStyle = ComboBoxStyle.DropDownList,
            BackColor = AppTheme.BackgroundDark,
            ForeColor = AppTheme.TextPrimary,
            FlatStyle = FlatStyle.Flat
        };
        foreach (var status in Enum.GetValues<ShipmentStatus>())
        {
            _cboStatus.Items.Add(status.ToString());
        }
        _cboStatus.SelectedItem = ShipmentStatus.Received.ToString();

        _txtPartyName = new TextBox
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.BackgroundDark,
            ForeColor = AppTheme.TextPrimary,
            BorderStyle = BorderStyle.FixedSingle
        };

        _txtPhone = new TextBox
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.BackgroundDark,
            ForeColor = AppTheme.TextPrimary,
            BorderStyle = BorderStyle.FixedSingle
        };

        _txtInvoiceNumber = new TextBox
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.BackgroundDark,
            ForeColor = AppTheme.TextPrimary,
            BorderStyle = BorderStyle.FixedSingle
        };

        // Row 2 Controls
        _dtpShipmentDate = new DateTimePicker
        {
            Dock = DockStyle.Fill,
            Format = DateTimePickerFormat.Short,
            Value = DateTime.Now
        };

        var pnlDue = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };
        _chkHasDueDate = new CheckBox
        {
            Text = "Due Date:",
            Dock = DockStyle.Left,
            Width = 80,
            ForeColor = AppTheme.TextSecondary,
            AutoSize = false
        };
        _dtpDueDate = new DateTimePicker
        {
            Dock = DockStyle.Fill,
            Format = DateTimePickerFormat.Short,
            Value = DateTime.Now.AddDays(30),
            Enabled = false
        };
        _chkHasDueDate.CheckedChanged += (s, e) => _dtpDueDate.Enabled = _chkHasDueDate.Checked;
        pnlDue.Controls.Add(_dtpDueDate);
        pnlDue.Controls.Add(_chkHasDueDate);

        _txtPort = new TextBox
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.BackgroundDark,
            ForeColor = AppTheme.TextPrimary,
            BorderStyle = BorderStyle.FixedSingle
        };

        _txtNotes = new TextBox
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.BackgroundDark,
            ForeColor = AppTheme.TextPrimary,
            BorderStyle = BorderStyle.FixedSingle
        };

        // Add to TableLayout
        metaLayout.Controls.Add(CreateFieldContainer("Supply Type *", _cboType), 0, 0);
        metaLayout.Controls.Add(CreateFieldContainer("Shipment Status *", _cboStatus), 1, 0);
        metaLayout.Controls.Add(CreateFieldContainer("Supplier / Party Name *", _txtPartyName), 2, 0);
        metaLayout.Controls.Add(CreateFieldContainer("Contact Phone", _txtPhone), 3, 0);
        metaLayout.Controls.Add(CreateFieldContainer("Invoice / Ref # *", _txtInvoiceNumber), 4, 0);

        metaLayout.Controls.Add(CreateFieldContainer("Shipment Date", _dtpShipmentDate), 0, 1);
        metaLayout.Controls.Add(CreateFieldContainer("Payment Due Date", pnlDue), 1, 1);
        metaLayout.Controls.Add(CreateFieldContainer("Port / Origin / Destination", _txtPort), 2, 1);
        metaLayout.Controls.Add(CreateFieldContainer("Notes / Remarks", _txtNotes), 3, 1);
        metaLayout.SetColumnSpan(metaLayout.GetControlFromPosition(3, 1)!, 2);

        pnlMetaCard.Controls.Add(metaLayout);

        // ── 3.2 Financial Summary Bottom Panel (Responsive TableLayoutPanel) ──────
        var pnlFinancials = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 85,
            BackColor = AppTheme.BackgroundCard,
            Padding = new Padding(12, 6, 12, 6),
            Margin = new Padding(0, 10, 0, 0)
        };
        pnlFinancials.Paint += (s, e) =>
        {
            using var p = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(p, 0, 0, pnlFinancials.Width - 1, pnlFinancials.Height - 1);
        };

        var finLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 6,
            RowCount = 1,
            BackColor = Color.Transparent
        };
        for (int i = 0; i < 6; i++) finLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 16.66f));
        finLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        _txtSubTotal = new TextBox { Dock = DockStyle.Fill, ReadOnly = true, BackColor = AppTheme.BackgroundDark, ForeColor = AppTheme.TextPrimary, BorderStyle = BorderStyle.FixedSingle, Font = new Font("Segoe UI", 10.5f, FontStyle.Bold) };
        _txtTax = new TextBox { Dock = DockStyle.Fill, Text = "0", BackColor = AppTheme.BackgroundDark, ForeColor = AppTheme.TextPrimary, BorderStyle = BorderStyle.FixedSingle, Font = new Font("Segoe UI", 10.5f) };
        _txtTax.TextChanged += (s, e) => RecalculateTotals();

        _txtDiscount = new TextBox { Dock = DockStyle.Fill, Text = "0", BackColor = AppTheme.BackgroundDark, ForeColor = AppTheme.TextPrimary, BorderStyle = BorderStyle.FixedSingle, Font = new Font("Segoe UI", 10.5f) };
        _txtDiscount.TextChanged += (s, e) => RecalculateTotals();

        _txtGrandTotal = new TextBox { Dock = DockStyle.Fill, ReadOnly = true, BackColor = AppTheme.BackgroundDark, ForeColor = AppTheme.AccentPrimary, Font = new Font("Segoe UI", 11.5f, FontStyle.Bold), BorderStyle = BorderStyle.FixedSingle };
        _txtPaidAmount = new TextBox { Dock = DockStyle.Fill, Text = "0", BackColor = AppTheme.BackgroundDark, ForeColor = AppTheme.AccentSuccess, Font = new Font("Segoe UI", 11.5f, FontStyle.Bold), BorderStyle = BorderStyle.FixedSingle };
        _txtPaidAmount.TextChanged += (s, e) => RecalculateTotals();

        _txtBalanceDue = new TextBox { Dock = DockStyle.Fill, ReadOnly = true, BackColor = AppTheme.BackgroundDark, ForeColor = AppTheme.AccentDanger, Font = new Font("Segoe UI", 11.5f, FontStyle.Bold), BorderStyle = BorderStyle.FixedSingle };

        finLayout.Controls.Add(CreateFinBox("SubTotal (Rs.)", _txtSubTotal, AppTheme.TextSecondary), 0, 0);
        finLayout.Controls.Add(CreateFinBox("Tax / VAT (Rs.)", _txtTax, AppTheme.TextSecondary), 1, 0);
        finLayout.Controls.Add(CreateFinBox("Discount (Rs.)", _txtDiscount, AppTheme.TextSecondary), 2, 0);
        finLayout.Controls.Add(CreateFinBox("Grand Total (Rs.)", _txtGrandTotal, AppTheme.AccentPrimary), 3, 0);
        finLayout.Controls.Add(CreateFinBox("Paid Amount (Rs.)", _txtPaidAmount, AppTheme.AccentSuccess), 4, 0);
        finLayout.Controls.Add(CreateFinBox("Balance Due (Rs.)", _txtBalanceDue, AppTheme.AccentDanger), 5, 0);

        pnlFinancials.Controls.Add(finLayout);

        // ── 3.3 Line Items Grid Section (Middle Fill) ─────────────────────────────
        var pnlGridContainer = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.BackgroundDark,
            Padding = new Padding(0, 10, 0, 10)
        };

        var pnlGridHeader = new Panel
        {
            Dock = DockStyle.Top,
            Height = 44,
            BackColor = AppTheme.BackgroundDark
        };

        var lblGridTitle = new Label
        {
            Text = "📦 Consignment Line Items & Products",
            Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
            ForeColor = AppTheme.TextPrimary,
            Location = new Point(2, 10),
            AutoSize = true
        };

        // Right side product selection & action controls
        _cboProductQuickAdd = new ComboBox
        {
            Width = 260,
            Height = 32,
            DropDownStyle = ComboBoxStyle.DropDown,
            AutoCompleteMode = AutoCompleteMode.SuggestAppend,
            AutoCompleteSource = AutoCompleteSource.ListItems,
            BackColor = AppTheme.BackgroundDark,
            ForeColor = AppTheme.TextPrimary,
            FlatStyle = FlatStyle.Flat,
            Font = AppTheme.FontBody,
            Anchor = AnchorStyles.Right | AnchorStyles.Top,
            Location = new Point(pnlGridHeader.Width - 545, 6)
        };
        _cboProductQuickAdd.KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                AddProductFromQuickDropdown();
            }
        };

        _btnAddSelectedProd = new Button
        {
            Text = "＋ Add Product",
            Size = new Size(130, 32),
            BackColor = AppTheme.AccentPrimary,
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = AppTheme.FontButton,
            Anchor = AnchorStyles.Right | AnchorStyles.Top,
            Location = new Point(pnlGridHeader.Width - 275, 5),
            Cursor = Cursors.Hand
        };
        _btnAddSelectedProd.FlatAppearance.BorderSize = 0;
        _btnAddSelectedProd.Click += (s, e) => AddProductFromQuickDropdown();

        var btnAddRow = new Button
        {
            Text = "＋ Blank Item",
            Size = new Size(130, 32),
            BackColor = AppTheme.BackgroundCard,
            ForeColor = AppTheme.TextPrimary,
            FlatStyle = FlatStyle.Flat,
            Font = AppTheme.FontButton,
            Anchor = AnchorStyles.Right | AnchorStyles.Top,
            Location = new Point(pnlGridHeader.Width - 135, 5),
            Cursor = Cursors.Hand
        };
        btnAddRow.FlatAppearance.BorderColor = AppTheme.BorderDefault;
        btnAddRow.Click += (s, e) => AddEmptyItemRow();

        pnlGridHeader.Controls.AddRange(new Control[] { lblGridTitle, _cboProductQuickAdd, _btnAddSelectedProd, btnAddRow });

        _gridItems = new DataGridView
        {
            Dock = DockStyle.Fill,
            BackgroundColor = AppTheme.BackgroundDark,
            BorderStyle = BorderStyle.None,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = true,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.CellSelect,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            EnableHeadersVisualStyles = false,
            RowTemplate = { Height = 38 }
        };

        _gridItems.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = AppTheme.NavyPrimary,
            ForeColor = AppTheme.SecondaryBackground,
                SelectionBackColor = AppTheme.NavyPrimary,
                SelectionForeColor = AppTheme.SecondaryBackground,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            Padding = new Padding(8, 6, 8, 6),
            Alignment = DataGridViewContentAlignment.MiddleLeft
        };

        _gridItems.DefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = AppTheme.BackgroundDark,
            ForeColor = AppTheme.TextPrimary,
            Font = AppTheme.FontBody,
            SelectionBackColor = AppTheme.AccentHover,
            SelectionForeColor = Color.White,
            Padding = new Padding(6, 2, 6, 2)
        };

        // Define Grid Columns
        var colId = new DataGridViewTextBoxColumn { Name = "ItemId", HeaderText = "ID", Visible = false };
        var colProdName = new DataGridViewTextBoxColumn { Name = "ProductName", HeaderText = "Product Name *", FillWeight = 22 };
        var colCategory = new DataGridViewComboBoxColumn { Name = "CategoryId", HeaderText = "Category", FillWeight = 14, FlatStyle = FlatStyle.Flat };
        var colBrand = new DataGridViewComboBoxColumn { Name = "BrandId", HeaderText = "Brand", FillWeight = 12, FlatStyle = FlatStyle.Flat };
        var colSize = new DataGridViewTextBoxColumn { Name = "SelectedSize", HeaderText = "Size", FillWeight = 8 };
        var colColor = new DataGridViewTextBoxColumn { Name = "SelectedColor", HeaderText = "Color", FillWeight = 8 };
        var colQty = new DataGridViewTextBoxColumn { Name = "Quantity", HeaderText = "Qty *", FillWeight = 8 };
        var colPrice = new DataGridViewTextBoxColumn { Name = "UnitPrice", HeaderText = "Unit Cost (Rs.) *", FillWeight = 12 };
        var colSellingPrice = new DataGridViewTextBoxColumn { Name = "SellingPrice", HeaderText = "Selling Price (Rs.)", FillWeight = 13 };
        var colTotal = new DataGridViewTextBoxColumn { Name = "LineTotal", HeaderText = "Total (Rs.)", FillWeight = 12, ReadOnly = true };
        var colMatrix = new DataGridViewButtonColumn { Name = "BtnMatrix", HeaderText = "Variants 🎨", Text = "Matrix...", UseColumnTextForButtonValue = true, FillWeight = 10, FlatStyle = FlatStyle.Flat };
        var colDelete = new DataGridViewButtonColumn { Name = "BtnDelete", HeaderText = "Action", Text = "🗑 Del", UseColumnTextForButtonValue = true, FillWeight = 7, FlatStyle = FlatStyle.Flat };

        _gridItems.Columns.AddRange(new DataGridViewColumn[]
        {
            colId, colProdName, colCategory, colBrand, colSize, colColor, colQty, colPrice, colSellingPrice, colTotal, colMatrix, colDelete
        });

        _gridItems.CellValueChanged += GridItems_CellValueChanged;
        _gridItems.EditingControlShowing += GridItems_EditingControlShowing;
        _gridItems.DataError += (s, e) => { e.ThrowException = false; };
        _gridItems.CurrentCellDirtyStateChanged += (s, e) =>
        {
            if (_gridItems.IsCurrentCellDirty)
                _gridItems.CommitEdit(DataGridViewDataErrorContexts.Commit);
        };
        _gridItems.CellContentClick += GridItems_CellContentClick;

        pnlGridContainer.Controls.Add(_gridItems);
        pnlGridContainer.Controls.Add(pnlGridHeader);

        // Assemble Main Form
        mainContainer.Controls.Add(pnlGridContainer);
        mainContainer.Controls.Add(pnlFinancials);
        mainContainer.Controls.Add(pnlMetaCard);

        Controls.Add(mainContainer);
        Controls.Add(footer);
        Controls.Add(header);
    }

    private static Control CreateFieldContainer(string labelText, Control inputControl)
    {
        var panel = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(6, 4, 6, 4),
            BackColor = Color.Transparent
        };

        var lbl = new Label
        {
            Text = labelText,
            Dock = DockStyle.Top,
            Height = 20,
            Font = AppTheme.FontSmall,
            ForeColor = labelText.Contains('*') ? AppTheme.AccentPrimary : AppTheme.TextSecondary,
            TextAlign = ContentAlignment.BottomLeft
        };

        inputControl.Dock = DockStyle.Fill;

        panel.Controls.Add(inputControl);
        panel.Controls.Add(lbl);
        return panel;
    }

    private static Control CreateFinBox(string title, TextBox txtBox, Color titleColor)
    {
        var pnl = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(6, 2, 6, 2),
            BackColor = Color.Transparent
        };

        var lbl = new Label
        {
            Text = title,
            Dock = DockStyle.Top,
            Height = 22,
            Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
            ForeColor = titleColor,
            TextAlign = ContentAlignment.MiddleLeft
        };

        txtBox.Dock = DockStyle.Fill;

        pnl.Controls.Add(txtBox);
        pnl.Controls.Add(lbl);
        return pnl;
    }

    private async Task LoadInitialDataAsync()
    {
        try
        {
            var prods = await _productService.GetAllAsync();
            _allProducts = prods.ToList();

            var cats = await _categoryService.GetAllAsync();
            _allCategories = cats.OrderBy(c => c.Name).ToList();

            var brands = await _brandService.GetAllAsync();
            _allBrands = brands.OrderBy(b => b.Name).ToList();

            // Populate Category ComboBox Column
            var catCol = (DataGridViewComboBoxColumn)_gridItems.Columns["CategoryId"];
            catCol.Items.Clear();
            catCol.Items.Add(new KeyValuePair<int?, string>(null, "- Category -"));
            foreach (var c in _allCategories)
            {
                catCol.Items.Add(new KeyValuePair<int?, string>(c.Id, c.Name));
            }
            catCol.DisplayMember = "Value";
            catCol.ValueMember = "Key";

            // Populate Brand ComboBox Column
            var brandCol = (DataGridViewComboBoxColumn)_gridItems.Columns["BrandId"];
            brandCol.Items.Clear();
            brandCol.Items.Add(new KeyValuePair<int?, string>(null, "- Brand -"));
            foreach (var b in _allBrands)
            {
                brandCol.Items.Add(new KeyValuePair<int?, string>(b.Id, b.Name));
            }
            brandCol.DisplayMember = "Value";
            brandCol.ValueMember = "Key";

            // Populate Quick Product Dropdown
            _cboProductQuickAdd.Items.Clear();
            _cboProductQuickAdd.Items.Add("-- Select / Type Product Name ▾ --");
            foreach (var p in _allProducts.OrderBy(x => x.Name))
            {
                _cboProductQuickAdd.Items.Add(p.Name);
            }
            _cboProductQuickAdd.SelectedIndex = 0;

            if (_shipmentId.HasValue)
            {
                _existingShipment = await _supplyService.GetShipmentByIdAsync(_shipmentId.Value);
                if (_existingShipment != null)
                {
                    PopulateFromShipment(_existingShipment);
                }
            }
            else
            {
                _txtInvoiceNumber.Text = await _supplyService.GenerateNextInvoiceNumberAsync(_initialType);
                AddEmptyItemRow();
            }
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Failed to initialize shipment form: {ex.Message}");
        }
    }

    private void PopulateFromShipment(SupplyShipmentDto s)
    {
        _cboType.SelectedIndex = s.Type == SupplyType.Import ? 0 : 1;
        _cboStatus.SelectedItem = s.ShipmentStatus.ToString();
        _txtInvoiceNumber.Text = s.InvoiceNumber;
        _txtPartyName.Text = s.PartyName;
        _txtPhone.Text = s.ContactPhone ?? "";
        _txtPort.Text = s.CountryOrPort ?? "";
        _dtpShipmentDate.Value = s.OrderDate;
        _txtNotes.Text = s.Notes ?? "";

        if (s.DueDate.HasValue)
        {
            _chkHasDueDate.Checked = true;
            _dtpDueDate.Value = s.DueDate.Value;
        }

        _gridItems.Rows.Clear();
        foreach (var item in s.Items)
        {
            int rIdx = _gridItems.Rows.Add();
            var row = _gridItems.Rows[rIdx];
            row.Cells["ItemId"].Value = item.Id;
            row.Cells["ProductName"].Value = item.ProductName;

            // Link existing product's category and brand if available
            var p = _allProducts.FirstOrDefault(x => x.Id == item.ProductId || string.Equals(x.Name, item.ProductName, StringComparison.OrdinalIgnoreCase));
            int? catId = item.CategoryId ?? (p != null && p.CategoryId > 0 ? p.CategoryId : (int?)null);
            int? brandId = item.BrandId ?? (p != null ? p.BrandId : (int?)null);

            row.Cells["CategoryId"].Value = catId;
            row.Cells["BrandId"].Value = brandId;
            row.Cells["SelectedSize"].Value = item.SelectedSize ?? "";
            row.Cells["SelectedColor"].Value = item.SelectedColor ?? "";
            row.Cells["Quantity"].Value = item.Quantity.ToString();
            row.Cells["UnitPrice"].Value = item.UnitPrice.ToString("N2");
            decimal sellPrice = item.SellingPrice > 0 ? item.SellingPrice : (p != null ? p.SellingPrice : 0);
            row.Cells["SellingPrice"].Value = sellPrice.ToString("N2");
            row.Cells["LineTotal"].Value = item.TotalPrice.ToString("N2");
            row.Tag = (item.ProductId, item.ProductVariantId);
        }

        _txtTax.Text = s.TaxAmount.ToString("0.##");
        _txtDiscount.Text = s.DiscountAmount.ToString("0.##");
        _txtPaidAmount.Text = s.PaidAmount.ToString("0.##");

        RecalculateTotals();
    }

    public void LoadFromOcrResult(SupplyShipmentDto draft)
    {
        _cboType.SelectedIndex = draft.Type == SupplyType.Import ? 0 : 1;
        _cboStatus.SelectedItem = draft.ShipmentStatus.ToString();
        _txtPartyName.Text = draft.PartyName;
        _dtpShipmentDate.Value = draft.OrderDate;
        _txtNotes.Text = draft.Notes ?? "";

        _gridItems.Rows.Clear();
        foreach (var item in draft.Items)
        {
            int rIdx = _gridItems.Rows.Add();
            var row = _gridItems.Rows[rIdx];
            row.Cells["ItemId"].Value = 0;
            row.Cells["ProductName"].Value = item.ProductName;

            var p = _allProducts.FirstOrDefault(x => x.Id == item.ProductId || string.Equals(x.Name, item.ProductName, StringComparison.OrdinalIgnoreCase));
            int? catId = item.CategoryId ?? (p != null && p.CategoryId > 0 ? p.CategoryId : (int?)null);
            int? brandId = item.BrandId ?? (p != null ? p.BrandId : (int?)null);

            row.Cells["CategoryId"].Value = catId;
            row.Cells["BrandId"].Value = brandId;
            row.Cells["SelectedSize"].Value = item.SelectedSize ?? "";
            row.Cells["SelectedColor"].Value = item.SelectedColor ?? "";
            row.Cells["Quantity"].Value = item.Quantity.ToString();
            row.Cells["UnitPrice"].Value = item.UnitPrice.ToString("N2");
            decimal sellPrice = item.SellingPrice > 0 ? item.SellingPrice : (p != null && p.SellingPrice > 0 ? p.SellingPrice : Math.Round(item.UnitPrice * 1.25m, 2));
            row.Cells["SellingPrice"].Value = sellPrice.ToString("N2");
            row.Cells["LineTotal"].Value = (item.Quantity * item.UnitPrice).ToString("N2");
            row.Tag = (item.ProductId, item.ProductVariantId);
        }

        RecalculateTotals();
    }

    private void AddProductFromQuickDropdown()
    {
        var selectedText = _cboProductQuickAdd.Text?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(selectedText) || selectedText.StartsWith("--"))
        {
            UIHelper.ShowWarning("Please select or type a product name to add.");
            _cboProductQuickAdd.Focus();
            return;
        }

        var matched = _allProducts.FirstOrDefault(p => string.Equals(p.Name, selectedText, StringComparison.OrdinalIgnoreCase));
        if (matched != null)
        {
            AddProductRow(matched);
        }
        else
        {
            AddCustomItemRow(selectedText);
        }

        _cboProductQuickAdd.SelectedIndex = 0;
    }

    private void AddProductRow(ProductDto prod)
    {
        int rIdx = _gridItems.Rows.Add();
        var row = _gridItems.Rows[rIdx];
        row.Cells["ItemId"].Value = 0;
        row.Cells["ProductName"].Value = prod.Name;
        row.Cells["CategoryId"].Value = prod.CategoryId > 0 ? prod.CategoryId : (int?)null;
        row.Cells["BrandId"].Value = prod.BrandId;
        row.Cells["SelectedSize"].Value = prod.Size ?? "";
        row.Cells["SelectedColor"].Value = prod.Color ?? "";
        row.Cells["Quantity"].Value = "1";

        decimal cost = _cboType.SelectedIndex == 0 ? prod.PurchasePrice : prod.SellingPrice;
        row.Cells["UnitPrice"].Value = cost.ToString("N2");
        row.Cells["SellingPrice"].Value = prod.SellingPrice.ToString("N2");
        row.Cells["LineTotal"].Value = cost.ToString("N2");
        row.Tag = (prod.Id, (int?)null);

        RecalculateTotals();
    }

    private void AddCustomItemRow(string customName)
    {
        int rIdx = _gridItems.Rows.Add();
        var row = _gridItems.Rows[rIdx];
        row.Cells["ItemId"].Value = 0;
        row.Cells["ProductName"].Value = customName;
        row.Cells["CategoryId"].Value = null;
        row.Cells["BrandId"].Value = null;
        row.Cells["SelectedSize"].Value = "";
        row.Cells["SelectedColor"].Value = "";
        row.Cells["Quantity"].Value = "1";
        row.Cells["UnitPrice"].Value = "0.00";
        row.Cells["SellingPrice"].Value = "0.00";
        row.Cells["LineTotal"].Value = "0.00";
        row.Tag = (0, (int?)null);

        RecalculateTotals();
    }

    private void AddEmptyItemRow()
    {
        int rIdx = _gridItems.Rows.Add();
        var row = _gridItems.Rows[rIdx];
        row.Cells["ItemId"].Value = 0;
        row.Cells["ProductName"].Value = "";
        row.Cells["CategoryId"].Value = null;
        row.Cells["BrandId"].Value = null;
        row.Cells["SelectedSize"].Value = "";
        row.Cells["SelectedColor"].Value = "";
        row.Cells["Quantity"].Value = "1";
        row.Cells["UnitPrice"].Value = "0.00";
        row.Cells["SellingPrice"].Value = "0.00";
        row.Cells["LineTotal"].Value = "0.00";
        row.Tag = (0, (int?)null);
    }

    private void GridItems_EditingControlShowing(object? sender, DataGridViewEditingControlShowingEventArgs e)
    {
        if (_gridItems.CurrentCell != null && _gridItems.CurrentCell.ColumnIndex == _gridItems.Columns["ProductName"].Index)
        {
            if (e.Control is TextBox tb)
            {
                tb.AutoCompleteMode = AutoCompleteMode.SuggestAppend;
                tb.AutoCompleteSource = AutoCompleteSource.CustomSource;
                var ac = new AutoCompleteStringCollection();
                ac.AddRange(_allProducts.Select(p => p.Name).Where(n => !string.IsNullOrWhiteSpace(n)).Distinct().ToArray());
                tb.AutoCompleteCustomSource = ac;
            }
        }
    }

    private void GridItems_CellValueChanged(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0 || e.RowIndex >= _gridItems.Rows.Count) return;
        var row = _gridItems.Rows[e.RowIndex];

        // Auto-match when Product Name is typed
        if (e.ColumnIndex == _gridItems.Columns["ProductName"].Index)
        {
            string enteredName = row.Cells["ProductName"].Value?.ToString()?.Trim() ?? "";
            if (!string.IsNullOrWhiteSpace(enteredName))
            {
                var match = _allProducts.FirstOrDefault(x => string.Equals(x.Name, enteredName, StringComparison.OrdinalIgnoreCase));
                if (match != null)
                {
                    if (row.Cells["CategoryId"].Value == null && match.CategoryId > 0)
                        row.Cells["CategoryId"].Value = match.CategoryId;

                    if (row.Cells["BrandId"].Value == null && match.BrandId.HasValue)
                        row.Cells["BrandId"].Value = match.BrandId;

                    var priceStr = row.Cells["UnitPrice"].Value?.ToString();
                    if (string.IsNullOrWhiteSpace(priceStr) || priceStr == "0.00" || priceStr == "0")
                    {
                        decimal cost = _cboType.SelectedIndex == 0 ? match.PurchasePrice : match.SellingPrice;
                        row.Cells["UnitPrice"].Value = cost.ToString("N2");
                    }

                    var sellStr = row.Cells["SellingPrice"].Value?.ToString();
                    if (string.IsNullOrWhiteSpace(sellStr) || sellStr == "0.00" || sellStr == "0")
                    {
                        row.Cells["SellingPrice"].Value = match.SellingPrice.ToString("N2");
                    }

                    if (string.IsNullOrWhiteSpace(row.Cells["SelectedSize"].Value?.ToString()) && !string.IsNullOrWhiteSpace(match.Size))
                        row.Cells["SelectedSize"].Value = match.Size;

                    if (string.IsNullOrWhiteSpace(row.Cells["SelectedColor"].Value?.ToString()) && !string.IsNullOrWhiteSpace(match.Color))
                        row.Cells["SelectedColor"].Value = match.Color;

                    row.Tag = (match.Id, (int?)null);
                }
            }
        }

        // Recalculate Line Total
        if (e.ColumnIndex == _gridItems.Columns["Quantity"].Index || e.ColumnIndex == _gridItems.Columns["UnitPrice"].Index)
        {
            var qStr = row.Cells["Quantity"].Value?.ToString();
            var pStr = row.Cells["UnitPrice"].Value?.ToString();

            int.TryParse(qStr, out int q);
            decimal.TryParse(pStr, out decimal p);

            row.Cells["LineTotal"].Value = (q * p).ToString("N2");
        }

        RecalculateTotals();
    }

    private void GridItems_CellContentClick(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0 || e.RowIndex >= _gridItems.Rows.Count) return;
        var row = _gridItems.Rows[e.RowIndex];

        if (e.ColumnIndex == _gridItems.Columns["BtnDelete"].Index)
        {
            _gridItems.Rows.RemoveAt(e.RowIndex);
            RecalculateTotals();
        }
        else if (e.ColumnIndex == _gridItems.Columns["BtnMatrix"].Index)
        {
            string pName = row.Cells["ProductName"].Value?.ToString()?.Trim() ?? "";
            if (string.IsNullOrWhiteSpace(pName))
            {
                UIHelper.ShowWarning("Please enter a Product Name before configuring variant distribution.");
                return;
            }

            decimal.TryParse(row.Cells["UnitPrice"].Value?.ToString(), out decimal unitPrice);
            int? catId = row.Cells["CategoryId"].Value as int?;
            int? brandId = row.Cells["BrandId"].Value as int?;

            int pId = 0;
            if (row.Tag is ValueTuple<int, int?> tagVal)
            {
                pId = tagVal.Item1;
            }

            var matchedProd = _allProducts.FirstOrDefault(x => x.Id == pId || string.Equals(x.Name, pName, StringComparison.OrdinalIgnoreCase));
            var variants = matchedProd?.Variants ?? new List<ProductVariantDto>();

            var existingItem = new List<SupplyShipmentItemDto>();
            int.TryParse(row.Cells["Quantity"].Value?.ToString(), out int curQty);
            existingItem.Add(new SupplyShipmentItemDto
            {
                ProductId = pId,
                ProductName = pName,
                CategoryId = catId,
                BrandId = brandId,
                ProductVariantId = (row.Tag is ValueTuple<int, int?> t2) ? t2.Item2 : null,
                SelectedSize = row.Cells["SelectedSize"].Value?.ToString(),
                SelectedColor = row.Cells["SelectedColor"].Value?.ToString(),
                Quantity = curQty > 0 ? curQty : 1,
                UnitPrice = unitPrice
            });

            using var dlg = new SupplyVariantBreakdownDialog(pId, pName, unitPrice, variants, existingItem, catId, brandId);
            if (dlg.ShowDialog(this) == DialogResult.OK && dlg.ResultItems.Count > 0)
            {
                _gridItems.Rows.RemoveAt(e.RowIndex);
                foreach (var vItem in dlg.ResultItems)
                {
                    int rIdx = _gridItems.Rows.Add();
                    var newRow = _gridItems.Rows[rIdx];
                    newRow.Cells["ItemId"].Value = 0;
                    newRow.Cells["ProductName"].Value = pName;
                    newRow.Cells["CategoryId"].Value = catId;
                    newRow.Cells["BrandId"].Value = brandId;
                    newRow.Cells["SelectedSize"].Value = vItem.SelectedSize ?? "";
                    newRow.Cells["SelectedColor"].Value = vItem.SelectedColor ?? "";
                    newRow.Cells["Quantity"].Value = vItem.Quantity.ToString();
                    newRow.Cells["UnitPrice"].Value = vItem.UnitPrice.ToString("N2");
                    newRow.Cells["SellingPrice"].Value = (vItem.SellingPrice > 0 ? vItem.SellingPrice : (vItem.UnitPrice > 0 ? Math.Round(vItem.UnitPrice * 1.25m, 2) : 0)).ToString("N2");
                    newRow.Cells["LineTotal"].Value = (vItem.Quantity * vItem.UnitPrice).ToString("N2");
                    newRow.Tag = (pId, vItem.ProductVariantId);
                }
                RecalculateTotals();
            }
        }
    }

    private void RecalculateTotals()
    {
        decimal subTotal = 0;
        foreach (DataGridViewRow row in _gridItems.Rows)
        {
            var totStr = row.Cells["LineTotal"].Value?.ToString();
            if (decimal.TryParse(totStr, out decimal t))
            {
                subTotal += t;
            }
        }

        _txtSubTotal.Text = subTotal.ToString("N2");

        decimal.TryParse(_txtTax.Text, out decimal tax);
        decimal.TryParse(_txtDiscount.Text, out decimal discount);
        decimal.TryParse(_txtPaidAmount.Text, out decimal paid);

        decimal grandTotal = Math.Max(0, subTotal + tax - discount);
        decimal balanceDue = Math.Max(0, grandTotal - paid);

        _txtGrandTotal.Text = grandTotal.ToString("N2");
        _txtBalanceDue.Text = balanceDue.ToString("N2");
    }

    private async void BtnScanOcr_Click(object? sender, EventArgs e)
    {
        using var ofd = new OpenFileDialog
        {
            Title = "Select Supplier Invoice / Bill Image",
            Filter = "Image Files (*.png;*.jpg;*.jpeg;*.bmp;*.webp;*.pdf)|*.png;*.jpg;*.jpeg;*.bmp;*.webp;*.pdf|All Files (*.*)|*.*"
        };

        if (ofd.ShowDialog() != DialogResult.OK) return;

        try
        {
            _btnScanOcr.Enabled = false;
            _btnScanOcr.Text = "⏳ Running RapidOCR AI Scanner...";
            Cursor = Cursors.WaitCursor;

            var ocrResult = await _ocrEngine.ScanBillAsync(ofd.FileName);

            Cursor = Cursors.Default;
            _btnScanOcr.Enabled = true;
            _btnScanOcr.Text = "🤖 Scan Bill with AI (RapidOCR)";

            using var reviewDlg = new BillImportReviewDialog(ofd.FileName, ocrResult, _serviceProvider);
            if (reviewDlg.ShowDialog(this) == DialogResult.OK && reviewDlg.ResultShipment != null)
            {
                LoadFromOcrResult(reviewDlg.ResultShipment);
                UIHelper.ShowSuccess("Bill extracted and loaded into consignment form successfully!");
            }
        }
        catch (Exception ex)
        {
            Cursor = Cursors.Default;
            _btnScanOcr.Enabled = true;
            _btnScanOcr.Text = "🤖 Scan Bill with AI (RapidOCR)";
            UIHelper.ShowError($"OCR scanning encountered an error: {ex.Message}");
        }
    }

    private async Task SaveShipmentAsync()
    {
        string party = _txtPartyName.Text.Trim();
        if (string.IsNullOrWhiteSpace(party))
        {
            UIHelper.ShowWarning("Please enter Supplier or Recipient Party Name.");
            _txtPartyName.Focus();
            return;
        }

        var supplyType = _cboType.SelectedIndex == 0 ? SupplyType.Import : SupplyType.Export;
        Enum.TryParse<ShipmentStatus>(_cboStatus.SelectedItem?.ToString(), out var status);

        var items = new List<SupplyShipmentItemDto>();
        foreach (DataGridViewRow row in _gridItems.Rows)
        {
            string name = row.Cells["ProductName"].Value?.ToString()?.Trim() ?? "";
            int? catId = row.Cells["CategoryId"].Value as int?;
            int? brandId = row.Cells["BrandId"].Value as int?;
            string size = row.Cells["SelectedSize"].Value?.ToString()?.Trim() ?? "";
            string color = row.Cells["SelectedColor"].Value?.ToString()?.Trim() ?? "";
            string qStr = row.Cells["Quantity"].Value?.ToString() ?? "0";
            string pStr = row.Cells["UnitPrice"].Value?.ToString() ?? "0";
            string sStr = row.Cells["SellingPrice"].Value?.ToString() ?? "0";

            int? vId = null;
            int pId = 0;
            if (row.Tag is ValueTuple<int, int?> tagVal)
            {
                pId = tagVal.Item1;
                vId = tagVal.Item2;
            }

            int.TryParse(qStr, out int qty);
            decimal.TryParse(pStr, out decimal price);
            decimal.TryParse(sStr, out decimal sellingPrice);

            if (qty > 0 && !string.IsNullOrWhiteSpace(name))
            {
                decimal effectiveSellingPrice = sellingPrice > 0 ? sellingPrice : (price > 0 ? Math.Round(price * 1.25m, 2) : 0);

                // Ensure product exists in database catalog; if not, create it on-the-fly!
                if (pId == 0)
                {
                    var existing = _allProducts.FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase));
                    if (existing != null)
                    {
                        pId = existing.Id;
                    }
                    else
                    {
                        int effectiveCatId = catId ?? (_allCategories.FirstOrDefault()?.Id ?? 1);
                        var newProdDto = new CreateProductDto(
                            Name: name,
                            Barcode: null,
                            Description: $"Auto-created from Consignment {supplyType}",
                            CategoryId: effectiveCatId,
                            BrandId: brandId,
                            Size: string.IsNullOrWhiteSpace(size) ? null : size,
                            Color: string.IsNullOrWhiteSpace(color) ? null : color,
                            Sport: null,
                            Material: null,
                            Gender: null,
                            ParentProductId: null,
                            WarrantyDays: 0,
                            PurchasePrice: price,
                            SellingPrice: effectiveSellingPrice,
                            ImagePath: null,
                            Variants: null,
                            Unit: "Pcs"
                        );

                        try
                        {
                            var createdProd = await _productService.CreateAsync(newProdDto);
                            pId = createdProd.Id;
                            _allProducts.Add(createdProd);
                        }
                        catch
                        {
                            // If creation fails (e.g. duplicate key or edge case), fallback to first product
                            pId = _allProducts.FirstOrDefault()?.Id ?? 1;
                        }
                    }
                }

                items.Add(new SupplyShipmentItemDto
                {
                    ProductId = pId,
                    ProductName = name,
                    CategoryId = catId,
                    BrandId = brandId,
                    ProductVariantId = vId,
                    SelectedSize = size,
                    SelectedColor = color,
                    Quantity = qty,
                    UnitPrice = price,
                    SellingPrice = effectiveSellingPrice,
                    TotalPrice = qty * price
                });
            }
        }

        if (items.Count == 0)
        {
            UIHelper.ShowWarning("Please add at least one line item with a valid Product Name and Quantity.");
            return;
        }

        decimal.TryParse(_txtTax.Text, out decimal tax);
        decimal.TryParse(_txtDiscount.Text, out decimal discount);
        decimal.TryParse(_txtPaidAmount.Text, out decimal paid);

        try
        {
            var shipmentDto = new SupplyShipmentDto
            {
                Id = _shipmentId ?? 0,
                Type = supplyType,
                ShipmentStatus = status,
                InvoiceNumber = _txtInvoiceNumber.Text.Trim(),
                PartyName = party,
                ContactPhone = _txtPhone.Text.Trim(),
                CountryOrPort = _txtPort.Text.Trim(),
                OrderDate = _dtpShipmentDate.Value,
                DueDate = _chkHasDueDate.Checked ? _dtpDueDate.Value : null,
                TaxAmount = tax,
                DiscountAmount = discount,
                PaidAmount = paid,
                Notes = _txtNotes.Text.Trim(),
                Items = items
            };

            if (_shipmentId.HasValue)
            {
                SavedShipment = await _supplyService.UpdateShipmentAsync(shipmentDto);
                UIHelper.ShowSuccess("Supply consignment updated successfully!");
            }
            else
            {
                SavedShipment = await _supplyService.CreateShipmentAsync(shipmentDto);
                using var actDlg = new SupplyReceiptActionDialog(SavedShipment);
                actDlg.ShowDialog(this);
            }

            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Failed to save supply shipment: {ex.Message}");
        }
    }
}
