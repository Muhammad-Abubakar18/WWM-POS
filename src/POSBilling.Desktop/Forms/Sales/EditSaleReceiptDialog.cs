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

namespace POSBilling.Desktop.Forms.Sales;

public sealed class EditSaleReceiptDialog : Form
{
    private readonly SaleDto _sale;
    private readonly IServiceProvider? _serviceProvider;
    public SaleDto? UpdatedSale { get; private set; }

    private TextBox _txtCustomerName = null!;
    private TextBox _txtCustomerPhone = null!;
    private ComboBox _cmbSalesman = null!;
    private ComboBox _cmbPaymentMethod = null!;
    private ComboBox _cmbOrderType = null!;
    private TextBox _txtSearchProduct = null!;
    private ComboBox _cmbProductSearch = null!;
    private Button _btnAddProduct = null!;
    private Button _btnAddOutsource = null!;
    private TextBox _txtDiscount = null!;
    private TextBox _txtReturnAmount = null!;
    private TextBox _txtTax = null!;
    private TextBox _txtPrevPending = null!;
    private TextBox _txtPaidAmount = null!;
    private DataGridView _gridItems = null!;
    private Label _lblSubTotal = null!;
    private Label _lblDiscount = null!;
    private Label _lblTax = null!;
    private Label _lblGrandTotal = null!;
    private Label _lblStatusInfo = null!;
    private Button _btnSave = null!;

    private readonly List<ItemRowModel> _itemRows = new();
    private List<ProductDto> _availableProducts = new();

    private sealed class ItemRowModel
    {
        public int Id { get; set; } // 0 for newly added items
        public int? ProductId { get; set; }
        public int? ProductVariantId { get; set; }
        public string ProductName { get; set; } = "";
        public string? SelectedSize { get; set; }
        public string? SelectedColor { get; set; }
        public bool IsOutsourced { get; set; }
        public string? OutsourceItemName { get; set; }
        public string? OutsourceSupplier { get; set; }
        public decimal UnitCost { get; set; }
        public bool IsCostSettled { get; set; }
        public int Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal DiscountPercent { get; set; }
        public string? CustomPrices { get; set; }
        public decimal BasePrice { get; set; }
        public int AvailableStock { get; set; }
        public int OriginalQuantity { get; set; }

        public decimal LineTotal
        {
            get
            {
                var gross = Quantity * UnitPrice;
                return gross - (gross * DiscountPercent / 100m);
            }
        }
    }

    private sealed class ProductDropdownItem
    {
        public ProductDto Product { get; }
        public ProductDropdownItem(ProductDto product) => Product = product;
        public override string ToString()
        {
            int totalStock = (Product.Variants != null && Product.Variants.Count > 0)
                ? Product.Variants.Where(v => v.IsActive).Sum(v => v.CurrentStock)
                : Product.CurrentStock;
            string stockText = totalStock > 0 ? $" (Stock: {totalStock})" : " (Out of stock)";
            string priceText = Product.SellingPrice > 0 ? $" — PKR {Product.SellingPrice:N0}" : "";
            return $"{Product.Name}{priceText}{stockText}";
        }
    }

    public EditSaleReceiptDialog(SaleDto sale, IServiceProvider? serviceProvider)
    {
        _sale = sale;
        _serviceProvider = serviceProvider;
        InitializeUI();
        LoadSaleData();
    }

    private void InitializeUI()
    {
        Text = $"Edit Receipt — {_sale.InvoiceNumber}";
        Size = new Size(1040, 750);
        MinimumSize = new Size(980, 680);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = AppTheme.BackgroundDark;
        ForeColor = AppTheme.TextPrimary;
        Font = AppTheme.FontBody;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;

        var mainPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 5,
            Padding = new Padding(16, 12, 16, 12),
            Margin = new Padding(0)
        };
        mainPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 76F));  // Info Card (Customer, Salesman, Payment, OrderType)
        mainPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 46F));  // Add Product Action Bar
        mainPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));  // Grid
        mainPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 95F));  // Summary Card
        mainPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 48F));  // Bottom Action Buttons

        // ── 1. Header & Metadata Edit Card ──
        var pnlHeader = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.BackgroundCard,
            Padding = new Padding(10, 6, 10, 6),
            Margin = new Padding(0, 0, 0, 6)
        };
        pnlHeader.Paint += (s, e) =>
        {
            using var pen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, pnlHeader.Width - 1, pnlHeader.Height - 1);
        };

        var metaTable = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 5,
            RowCount = 1,
            Margin = new Padding(0)
        };
        metaTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 23F));
        metaTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20F));
        metaTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 19F));
        metaTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 19F));
        metaTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 19F));
        metaTable.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        _txtCustomerName = CreateTextBox();
        _txtCustomerPhone = CreateTextBox();
        _cmbSalesman = CreateComboBox();
        _cmbPaymentMethod = CreateComboBox();
        _cmbOrderType = CreateComboBox();

        _cmbPaymentMethod.Items.AddRange(Enum.GetValues<PaymentMethod>().Cast<object>().ToArray());
        _cmbOrderType.Items.AddRange(Enum.GetValues<OrderType>().Cast<object>().ToArray());

        metaTable.Controls.Add(CreateFieldPanel("Customer Name", _txtCustomerName), 0, 0);
        metaTable.Controls.Add(CreateFieldPanel("Customer Phone", _txtCustomerPhone), 1, 0);
        metaTable.Controls.Add(CreateFieldPanel("Salesman", _cmbSalesman), 2, 0);
        metaTable.Controls.Add(CreateFieldPanel("Payment Method", _cmbPaymentMethod), 3, 0);
        metaTable.Controls.Add(CreateFieldPanel("Order Type", _cmbOrderType), 4, 0);

        pnlHeader.Controls.Add(metaTable);

        // ── 2. Add Product Bar ──
        var pnlAddProduct = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 1,
            Margin = new Padding(0, 0, 0, 6)
        };
        pnlAddProduct.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42F)); // Search input box
        pnlAddProduct.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58F)); // Filtered products dropdown
        pnlAddProduct.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 140F)); // ➕ Add Product
        pnlAddProduct.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 185F)); // 🤝 + Outsource Item

        _txtSearchProduct = new TextBox
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.BackgroundPanel,
            ForeColor = AppTheme.TextPrimary,
            BorderStyle = BorderStyle.FixedSingle,
            Font = new Font("Segoe UI", 9.5f),
            Margin = new Padding(0, 4, 6, 4)
        };
        _txtSearchProduct.PlaceholderText = "🔍 Type to filter (e.g. 'fr', '2kg', 'dumble')...";
        _txtSearchProduct.TextChanged += (s, e) => FilterAvailableProducts(_txtSearchProduct.Text);
        _txtSearchProduct.KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                AddSelectedProduct();
            }
            else if (e.KeyCode == Keys.Down)
            {
                if (_cmbProductSearch.Items.Count > 0)
                {
                    _cmbProductSearch.Focus();
                    _cmbProductSearch.DroppedDown = true;
                }
            }
        };

        _cmbProductSearch = new ComboBox
        {
            Dock = DockStyle.Fill,
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = AppTheme.FontBody,
            BackColor = AppTheme.BackgroundPanel,
            ForeColor = AppTheme.TextPrimary,
            Margin = new Padding(0, 4, 6, 4)
        };
        _cmbProductSearch.KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                AddSelectedProduct();
            }
        };

        _btnAddProduct = new Button
        {
            Text = "➕ Add Product",
            Dock = DockStyle.Fill,
            Height = 34,
            Margin = new Padding(0, 3, 6, 3),
            Cursor = Cursors.Hand,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
        };
        AppTheme.StylePrimaryButton(_btnAddProduct);
        _btnAddProduct.Click += (s, e) => AddSelectedProduct();

        _btnAddOutsource = new Button
        {
            Text = "🤝 + Outsource Item",
            Dock = DockStyle.Fill,
            Height = 34,
            Margin = new Padding(0, 3, 0, 3),
            Cursor = Cursors.Hand,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
        };
        AppTheme.StyleCustomColorButton(_btnAddOutsource, Color.FromArgb(13, 148, 136));
        _btnAddOutsource.Click += (s, e) => AddOutsourceItem();

        pnlAddProduct.Controls.Add(_txtSearchProduct, 0, 0);
        pnlAddProduct.Controls.Add(_cmbProductSearch, 1, 0);
        pnlAddProduct.Controls.Add(_btnAddProduct, 2, 0);
        pnlAddProduct.Controls.Add(_btnAddOutsource, 3, 0);

        // ── 3. Items Grid ──
        _gridItems = new DataGridView
        {
            Dock = DockStyle.Fill,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            SelectionMode = DataGridViewSelectionMode.CellSelect,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            BackgroundColor = AppTheme.BackgroundCard,
            RowHeadersVisible = false,
            RowTemplate = { Height = 34 },
            ColumnHeadersHeight = 34,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            EnableHeadersVisualStyles = false,
            GridColor = AppTheme.BorderDefault,
            Margin = new Padding(0, 0, 0, 6),
            Font = new Font("Segoe UI", 9.5f)
        };

        _gridItems.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = AppTheme.NavyPrimary,
            ForeColor = AppTheme.SecondaryBackground,
                SelectionBackColor = AppTheme.NavyPrimary,
                SelectionForeColor = AppTheme.SecondaryBackground,
            Font = AppTheme.FontBodyBold,
            Alignment = DataGridViewContentAlignment.MiddleLeft,
            Padding = new Padding(6, 0, 6, 0)
        };

        _gridItems.DefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = AppTheme.BackgroundCard,
            ForeColor = AppTheme.TextPrimary,
            SelectionBackColor = Color.FromArgb(238, 242, 255),
            SelectionForeColor = AppTheme.TextPrimary,
            Padding = new Padding(6, 0, 6, 0)
        };

        _gridItems.Columns.Add(new DataGridViewTextBoxColumn { Name = "ColItem", HeaderText = "Purchased Item", FillWeight = 210, MinimumWidth = 140, ReadOnly = true });
        _gridItems.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "ColQty",
            HeaderText = "Qty ✎",
            FillWeight = 65,
            MinimumWidth = 60,
            ReadOnly = false,
            DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold) }
        });
        _gridItems.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "ColPrice",
            HeaderText = "Unit Price (PKR) ✎",
            FillWeight = 125,
            MinimumWidth = 115,
            ReadOnly = false,
            DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight, ForeColor = AppTheme.AccentPrimary, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold) }
        });
        _gridItems.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "ColDisc",
            HeaderText = "Disc % ✎",
            FillWeight = 75,
            MinimumWidth = 65,
            ReadOnly = false,
            DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight }
        });
        _gridItems.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "ColTotal",
            HeaderText = "Line Total",
            FillWeight = 105,
            MinimumWidth = 90,
            ReadOnly = true,
            DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold) }
        });

        var colDelete = new DataGridViewButtonColumn
        {
            Name = "ColDelete",
            HeaderText = "Action",
            Text = "🗑 Remove",
            UseColumnTextForButtonValue = true,
            FillWeight = 90,
            MinimumWidth = 85,
            FlatStyle = FlatStyle.Flat
        };
        colDelete.DefaultCellStyle.ForeColor = AppTheme.AccentDanger;
        colDelete.DefaultCellStyle.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
        colDelete.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
        _gridItems.Columns.Add(colDelete);

        _gridItems.CellContentClick += GridItems_CellContentClick;
        _gridItems.CellValueChanged += GridItems_CellValueChanged;
        _gridItems.CellEndEdit += (s, e) => RecalculateTotals();

        // ── 4. Summary & Financials ──
        var pnlSummary = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.BackgroundCard,
            Padding = new Padding(12, 6, 12, 6),
            Margin = new Padding(0, 0, 0, 6)
        };
        pnlSummary.Paint += (s, e) =>
        {
            using var pen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, pnlSummary.Width - 1, pnlSummary.Height - 1);
        };

        var sumLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 7,
            RowCount = 1,
            Margin = new Padding(0)
        };
        sumLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 14F)); // SubTotal
        sumLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 13F)); // Discount (PKR)
        sumLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 13F)); // Return (PKR)
        sumLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 11F)); // Tax (%)
        sumLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 15F)); // Prev. Pending (PKR)
        sumLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 17F)); // Grand Total
        sumLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 17F)); // Paid Amount (PKR)
        sumLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        _txtDiscount = CreateTextBox();
        _txtReturnAmount = CreateTextBox();
        _txtTax = CreateTextBox();
        _txtPrevPending = CreateTextBox();
        _txtPaidAmount = CreateTextBox();
        _txtDiscount.TextChanged += (s, e) => RecalculateTotals();
        _txtReturnAmount.TextChanged += (s, e) => RecalculateTotals();
        _txtTax.TextChanged += (s, e) => RecalculateTotals();
        _txtPrevPending.TextChanged += (s, e) => RecalculateTotals();
        _txtPaidAmount.TextChanged += (s, e) => RecalculateTotals();
        _txtPrevPending.Enter += (s, e) => { if (_txtPrevPending.Text == "0") _txtPrevPending.SelectAll(); };

        _lblSubTotal = new Label { Text = "PKR 0", Font = new Font("Segoe UI", 11.5f, FontStyle.Bold), ForeColor = AppTheme.TextPrimary, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
        _lblDiscount = new Label { Text = "-PKR 0", Font = AppTheme.FontSmall, ForeColor = AppTheme.TextSecondary, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
        _lblTax = new Label { Text = "+PKR 0", Font = AppTheme.FontSmall, ForeColor = AppTheme.TextSecondary, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
        _lblGrandTotal = new Label { Text = "PKR 0", Font = new Font("Segoe UI", 13f, FontStyle.Bold), ForeColor = AppTheme.AccentSuccess, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };

        sumLayout.Controls.Add(CreateFieldPanel("SubTotal", _lblSubTotal), 0, 0);
        sumLayout.Controls.Add(CreateFieldPanel("Discount (PKR)", _txtDiscount), 1, 0);
        sumLayout.Controls.Add(CreateFieldPanel("Return (PKR)", _txtReturnAmount), 2, 0);
        sumLayout.Controls.Add(CreateFieldPanel("Tax (%)", _txtTax), 3, 0);
        sumLayout.Controls.Add(CreateFieldPanel("Prev. Pending (PKR)", _txtPrevPending), 4, 0);
        sumLayout.Controls.Add(CreateFieldPanel("Grand Total", _lblGrandTotal), 5, 0);
        sumLayout.Controls.Add(CreateFieldPanel("Paid Amount (PKR)", _txtPaidAmount), 6, 0);

        pnlSummary.Controls.Add(sumLayout);

        // ── 5. Bottom Action Buttons ──
        var pnlBottom = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0) };
        _lblStatusInfo = new Label
        {
            Text = "Status:  ✓ Completed",
            Font = new Font("Segoe UI", 10f, FontStyle.Bold),
            ForeColor = AppTheme.AccentSuccess,
            Location = new Point(4, 8),
            AutoSize = true
        };

        _btnSave = new Button
        {
            Text = "💾 Save Changes",
            Width = 160,
            Height = 38,
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Location = new Point(pnlBottom.Width - 160, 4),
            Cursor = Cursors.Hand,
            Font = new Font("Segoe UI", 10f, FontStyle.Bold)
        };
        AppTheme.StylePrimaryButton(_btnSave);
        _btnSave.Click += async (s, e) => await SaveChangesAsync();

        var btnCancel = new Button
        {
            Text = "Cancel",
            Width = 100,
            Height = 38,
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Location = new Point(pnlBottom.Width - 270, 4),
            Cursor = Cursors.Hand
        };
        AppTheme.StyleSecondaryButton(btnCancel);
        btnCancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };

        pnlBottom.Controls.Add(_lblStatusInfo);
        pnlBottom.Controls.Add(_btnSave);
        pnlBottom.Controls.Add(btnCancel);

        mainPanel.Controls.Add(pnlHeader, 0, 0);
        mainPanel.Controls.Add(pnlAddProduct, 0, 1);
        mainPanel.Controls.Add(_gridItems, 0, 2);
        mainPanel.Controls.Add(pnlSummary, 0, 3);
        mainPanel.Controls.Add(pnlBottom, 0, 4);

        Controls.Add(mainPanel);
    }

    private static TextBox CreateTextBox()
    {
        return new TextBox
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.BackgroundPanel,
            ForeColor = AppTheme.TextPrimary,
            BorderStyle = BorderStyle.FixedSingle,
            Font = new Font("Segoe UI", 10f)
        };
    }

    private static ComboBox CreateComboBox()
    {
        return new ComboBox
        {
            Dock = DockStyle.Fill,
            DropDownStyle = ComboBoxStyle.DropDownList,
            BackColor = AppTheme.BackgroundPanel,
            ForeColor = AppTheme.TextPrimary,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 9.5f)
        };
    }

    private static TableLayoutPanel CreateFieldPanel(string labelText, Control control)
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            RowCount = 2,
            ColumnCount = 1,
            Margin = new Padding(4, 2, 4, 2),
            Padding = new Padding(0)
        };
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 22F));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        var lbl = new Label
        {
            Text = labelText,
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.BottomLeft,
            Margin = new Padding(0)
        };
        control.Dock = DockStyle.Fill;
        control.Margin = new Padding(0, 2, 0, 0);

        panel.Controls.Add(lbl, 0, 0);
        panel.Controls.Add(control, 0, 1);
        return panel;
    }

    private async void LoadSaleData()
    {
        _txtCustomerName.Text = _sale.CustomerName ?? "";
        _txtCustomerPhone.Text = _sale.CustomerPhone ?? "";
        _cmbPaymentMethod.SelectedItem = _sale.PaymentMethod;
        _cmbOrderType.SelectedItem = _sale.OrderType;
        _txtDiscount.Text = _sale.DiscountAmount.ToString("0.##");
        _txtReturnAmount.Text = _sale.ReturnAmount.ToString("0.##");
        _txtTax.Text = _sale.TaxPercent.ToString("0.##");
        _txtPrevPending.Text = _sale.PreviousPendingAmount.ToString("0.##");
        _txtPaidAmount.Text = _sale.PaidAmount.ToString("0.##");

        _cmbPaymentMethod.SelectedIndexChanged += (s, e) =>
        {
            if (_cmbPaymentMethod.SelectedItem is PaymentMethod pm)
            {
                decimal.TryParse(_txtDiscount.Text, out decimal disc);
                decimal.TryParse(_txtReturnAmount.Text, out decimal returnAmt);
                decimal.TryParse(_txtTax.Text, out decimal taxPct);
                decimal.TryParse(_txtPrevPending.Text, out decimal prevPending);
                decimal subTotal = _itemRows.Sum(r => r.LineTotal);
                decimal taxAmt = Math.Round(subTotal * (taxPct / 100m), 2);
                decimal grandTotal = Math.Max(0, Math.Round(subTotal - disc - returnAmt + taxAmt + prevPending, 0, MidpointRounding.AwayFromZero));

                if (pm == PaymentMethod.PayLater)
                {
                    if (_sale.PaymentMethod != PaymentMethod.PayLater &&
                        (_txtPaidAmount.Text == _sale.TotalAmount.ToString("0.##") || _txtPaidAmount.Text == grandTotal.ToString("0.##")))
                    {
                        _txtPaidAmount.Text = "0";
                    }

                    // Prompt for Customer Name and Phone Number when changing to Pending (Pay Later)
                    using var custDialog = new Forms.Billing.CustomerPromptDialog(
                        grandTotal,
                        _txtCustomerName.Text.Trim(),
                        _txtCustomerPhone.Text.Trim(),
                        null,
                        null,
                        isPendingBill: true
                    );

                    if (custDialog.ShowDialog(this) == DialogResult.OK && !custDialog.IsSkipped)
                    {
                        if (!string.IsNullOrWhiteSpace(custDialog.CustomerName))
                        {
                            _txtCustomerName.Text = custDialog.CustomerName;
                        }
                        if (!string.IsNullOrWhiteSpace(custDialog.CustomerPhone))
                        {
                            _txtCustomerPhone.Text = custDialog.CustomerPhone;
                        }
                    }
                }
                else
                {
                    if (_txtPaidAmount.Text == "0" || string.IsNullOrWhiteSpace(_txtPaidAmount.Text))
                    {
                        _txtPaidAmount.Text = grandTotal.ToString("0.##");
                    }
                }
                RecalculateTotals();
            }
        };

        // Load salesmen & products
        if (_serviceProvider != null)
        {
            try
            {
                var salesmanService = _serviceProvider.GetService<ISalesmanService>();
                if (salesmanService != null)
                {
                    var salesmen = (await salesmanService.GetAllAsync()).ToList();
                    _cmbSalesman.DisplayMember = "Name";
                    _cmbSalesman.ValueMember = "Id";
                    _cmbSalesman.DataSource = salesmen;
                    if (_sale.SalesmanId.HasValue)
                    {
                        _cmbSalesman.SelectedValue = _sale.SalesmanId.Value;
                    }
                }
            }
            catch { }

            try
            {
                var productService = _serviceProvider.GetService<IProductService>();
                if (productService != null)
                {
                    var prods = await productService.GetAllAsync();
                    _availableProducts = prods.OrderBy(p => p.Name).ToList();
                    FilterAvailableProducts("");
                }
            }
            catch { }
        }

        _itemRows.Clear();
        foreach (var item in _sale.Items)
        {
            decimal basePrice = item.UnitPrice;
            int availStock = item.Quantity;

            if (!item.IsOutsourced && item.ProductId.HasValue)
            {
                var prod = _availableProducts.FirstOrDefault(p => p.Id == item.ProductId.Value);
                if (prod != null)
                {
                    if (item.ProductVariantId.HasValue && prod.Variants != null)
                    {
                        var variant = prod.Variants.FirstOrDefault(v => v.Id == item.ProductVariantId.Value);
                        basePrice = variant?.PurchasePrice is > 0 ? variant.PurchasePrice.Value : prod.PurchasePrice;
                        availStock = item.Quantity + (variant?.CurrentStock ?? 0);
                    }
                    else
                    {
                        basePrice = prod.PurchasePrice;
                        availStock = item.Quantity + prod.CurrentStock;
                    }
                }
            }

            var rowModel = new ItemRowModel
            {
                Id = item.Id,
                ProductId = item.ProductId,
                ProductVariantId = item.ProductVariantId,
                ProductName = item.ProductName,
                Quantity = item.Quantity,
                UnitPrice = item.UnitPrice,
                DiscountPercent = item.DiscountPercent,
                CustomPrices = item.CustomPrices,
                SelectedSize = item.SelectedSize,
                SelectedColor = item.SelectedColor,
                IsOutsourced = item.IsOutsourced,
                OutsourceItemName = item.OutsourceItemName,
                OutsourceSupplier = item.OutsourceSupplier,
                UnitCost = item.UnitCost,
                IsCostSettled = item.IsCostSettled,
                BasePrice = basePrice,
                AvailableStock = availStock,
                OriginalQuantity = item.Quantity
            };
            _itemRows.Add(rowModel);
        }

        RefreshGridRows();
        RecalculateTotals();
    }

    private void RefreshGridRows()
    {
        _gridItems.Rows.Clear();
        foreach (var item in _itemRows)
        {
            string priceDisplay = !string.IsNullOrWhiteSpace(item.CustomPrices)
                ? item.CustomPrices
                : (item.UnitPrice % 1 == 0 ? item.UnitPrice.ToString("0") : item.UnitPrice.ToString("0.##"));

            _gridItems.Rows.Add(
                item.ProductName,
                item.Quantity.ToString(),
                priceDisplay,
                item.DiscountPercent.ToString("0.##"),
                UIHelper.FormatCurrency(item.LineTotal),
                "🗑 Remove"
            );
        }
    }

    private void GridItems_CellContentClick(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0 || e.RowIndex >= _itemRows.Count) return;

        if (e.ColumnIndex == _gridItems.Columns["ColDelete"].Index)
        {
            if (_itemRows.Count <= 1)
            {
                UIHelper.ShowWarning("A receipt must contain at least one product. You cannot remove the only item.");
                return;
            }

            var item = _itemRows[e.RowIndex];
            if (UIHelper.Confirm($"Remove '{item.ProductName}' from this receipt?"))
            {
                _itemRows.RemoveAt(e.RowIndex);
                RefreshGridRows();
                RecalculateTotals();
            }
        }
    }

    private void FilterAvailableProducts(string query)
    {
        var trimmed = (query ?? "").Trim().ToLowerInvariant();
        var tokens = trimmed.Split(new[] { ' ', ',', '-', '/' }, StringSplitOptions.RemoveEmptyEntries);

        List<ProductDto> filtered;
        var activeProds = _availableProducts.Where(p => p.IsActive).ToList();
        if (tokens.Length == 0)
        {
            filtered = activeProds;
        }
        else
        {
            filtered = activeProds.Where(p =>
            {
                var variantBlob = p.Variants != null ? string.Join(" ", p.Variants.Select(v => $"{v.Size} {v.Color} {v.Sku}")) : "";
                var searchBlob = $"{p.Name} {p.Barcode} {p.Description} {p.CategoryName} {p.BrandName} {p.Size} {p.Color} {p.Sport} {variantBlob}".ToLowerInvariant();
                return tokens.All(t => searchBlob.Contains(t));
            }).ToList();
        }

        _cmbProductSearch.BeginUpdate();
        _cmbProductSearch.Items.Clear();
        foreach (var p in filtered)
        {
            _cmbProductSearch.Items.Add(new ProductDropdownItem(p));
        }
        if (_cmbProductSearch.Items.Count > 0)
        {
            _cmbProductSearch.SelectedIndex = 0;
        }
        _cmbProductSearch.EndUpdate();
    }

    private void AddSelectedProduct()
    {
        if (_cmbProductSearch.SelectedItem is not ProductDropdownItem item || item.Product == null)
        {
            UIHelper.ShowWarning("Please select a product to add from the dropdown.");
            return;
        }

        var prod = item.Product;
        if (prod.Variants != null && prod.Variants.Count > 0)
        {
            using var dlg = new POSBilling.Desktop.Forms.Billing.VariantSelectionDialog(prod);
            if (dlg.ShowDialog(this) == DialogResult.OK && dlg.SelectedItems.Any())
            {
                foreach (var vItem in dlg.SelectedItems)
                {
                    var existing = _itemRows.FirstOrDefault(r => r.ProductId == prod.Id && r.ProductVariantId == vItem.Variant.Id);
                    if (existing != null)
                    {
                        if (existing.Quantity + vItem.Quantity > existing.AvailableStock)
                        {
                            UIHelper.ShowWarning($"Cannot add more '{prod.Name}'. Maximum available stock is {existing.AvailableStock}.");
                            continue;
                        }
                        existing.Quantity += vItem.Quantity;
                    }
                    else
                    {
                        var vLabel = $"{prod.Name} ({(vItem.Variant.Color ?? "")} {(vItem.Variant.Size ?? "")})".Trim();
                        var vPurchaseFloor = vItem.Variant.PurchasePrice is > 0 ? vItem.Variant.PurchasePrice.Value : prod.PurchasePrice;
                        var vDefaultPrice = prod.SellingPrice + (vItem.Variant.AdditionalPrice ?? 0m);
                        var vPrice = vItem.CustomPrice > 0 ? vItem.CustomPrice : vDefaultPrice;
                        if (vPurchaseFloor > 0 && vPrice < vPurchaseFloor) vPrice = vPurchaseFloor;

                        _itemRows.Add(new ItemRowModel
                        {
                            Id = 0,
                            ProductId = prod.Id,
                            ProductVariantId = vItem.Variant.Id,
                            ProductName = vLabel,
                            SelectedSize = vItem.Variant.Size,
                            SelectedColor = vItem.Variant.Color,
                            Quantity = vItem.Quantity,
                            UnitPrice = vPrice,
                            DiscountPercent = 0,
                            CustomPrices = vItem.CustomPrice > 0 ? vItem.CustomPrice.ToString("0") : null,
                            BasePrice = vPurchaseFloor,
                            AvailableStock = vItem.Variant.CurrentStock,
                            OriginalQuantity = 0
                        });
                    }
                }
                RefreshGridRows();
                RecalculateTotals();
                _txtSearchProduct.Text = "";
                FilterAvailableProducts("");
                _txtSearchProduct.Focus();
            }
        }
        else
        {
            var existing = _itemRows.FirstOrDefault(r => r.ProductId == prod.Id && !r.ProductVariantId.HasValue && !r.IsOutsourced);
            if (existing != null)
            {
                if (existing.Quantity + 1 > existing.AvailableStock)
                {
                    UIHelper.ShowWarning($"Cannot add more '{prod.Name}'. Maximum available stock is {existing.AvailableStock}.");
                    return;
                }
                existing.Quantity += 1;
            }
            else
            {
                if (prod.CurrentStock <= 0)
                {
                    UIHelper.ShowWarning($"⚠️ '{prod.Name}' is OUT OF STOCK (0 units available)!");
                    return;
                }

                _itemRows.Add(new ItemRowModel
                {
                    Id = 0,
                    ProductId = prod.Id,
                    ProductName = prod.Name,
                    Quantity = 1,
                    UnitPrice = prod.SellingPrice,
                    DiscountPercent = 0,
                    BasePrice = prod.PurchasePrice,
                    AvailableStock = prod.CurrentStock,
                    OriginalQuantity = 0
                });
            }
            RefreshGridRows();
            RecalculateTotals();
            _txtSearchProduct.Text = "";
            FilterAvailableProducts("");
            _txtSearchProduct.Focus();
        }
    }

    private void AddOutsourceItem()
    {
        using var dlg = new POSBilling.Desktop.Forms.Billing.AddOutsourceItemDialog();
        if (dlg.ShowDialog(this) == DialogResult.OK && dlg.Result != null)
        {
            var res = dlg.Result;
            _itemRows.Add(new ItemRowModel
            {
                Id = 0,
                ProductId = null,
                ProductName = $"{res.ItemName} (Outsourced)",
                Quantity = res.Quantity,
                UnitPrice = res.SellingPrice,
                DiscountPercent = 0,
                IsOutsourced = true,
                OutsourceItemName = res.ItemName,
                OutsourceSupplier = res.SupplierName,
                UnitCost = res.UnitCost,
                IsCostSettled = res.IsCostSettled
            });
            RefreshGridRows();
            RecalculateTotals();
        }
    }

    private void GridItems_CellValueChanged(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0 || e.RowIndex >= _itemRows.Count) return;
        var row = _itemRows[e.RowIndex];
        var gridRow = _gridItems.Rows[e.RowIndex];

        string colName = _gridItems.Columns[e.ColumnIndex].Name;

        if (colName == "ColQty")
        {
            if (int.TryParse(gridRow.Cells["ColQty"].Value?.ToString(), out int q) && q > 0)
            {
                if (!row.IsOutsourced && row.ProductId.HasValue && q > row.AvailableStock)
                {
                    UIHelper.ShowWarning($"Cannot set quantity to {q}. Total available stock is {row.AvailableStock} (Current in shop: {row.AvailableStock - row.OriginalQuantity}, Already in this receipt: {row.OriginalQuantity}).");
                    gridRow.Cells["ColQty"].Value = row.Quantity.ToString();
                    return;
                }
                row.Quantity = q;
            }
            else
            {
                gridRow.Cells["ColQty"].Value = row.Quantity.ToString();
            }
        }
        else if (colName == "ColPrice")
        {
            var valStr = gridRow.Cells["ColPrice"].Value?.ToString() ?? "";
            if (decimal.TryParse(valStr, out decimal p) && p >= 0)
            {
                if (!row.IsOutsourced && row.BasePrice > 0 && p < row.BasePrice)
                {
                    UIHelper.ShowWarning($"Price cannot be less than purchase price of {UIHelper.FormatCurrency(row.BasePrice)}. Replaced with purchase price.");
                    p = row.BasePrice;
                    gridRow.Cells["ColPrice"].Value = p % 1 == 0 ? p.ToString("0") : p.ToString("0.##");
                }
                row.UnitPrice = p;
                row.CustomPrices = null;
            }
            else
            {
                row.CustomPrices = valStr;
            }
        }
        else if (colName == "ColDisc")
        {
            if (decimal.TryParse(gridRow.Cells["ColDisc"].Value?.ToString(), out decimal d) && d >= 0 && d <= 100)
            {
                row.DiscountPercent = d;
            }
            else
            {
                gridRow.Cells["ColDisc"].Value = row.DiscountPercent.ToString("0.##");
            }
        }

        gridRow.Cells["ColTotal"].Value = UIHelper.FormatCurrency(row.LineTotal);
        RecalculateTotals();
    }

    private void RecalculateTotals()
    {
        decimal subTotal = _itemRows.Sum(r => r.LineTotal);
        decimal.TryParse(_txtDiscount.Text, out decimal disc);
        decimal.TryParse(_txtReturnAmount.Text, out decimal returnAmt);
        decimal.TryParse(_txtTax.Text, out decimal taxPct);
        decimal.TryParse(_txtPrevPending.Text, out decimal prevPending);

        decimal taxAmt = Math.Round(subTotal * (taxPct / 100m), 2);
        decimal grandTotal = Math.Max(0, Math.Round(subTotal - disc - returnAmt + taxAmt + prevPending, 0, MidpointRounding.AwayFromZero));

        _lblSubTotal.Text = UIHelper.FormatCurrency(subTotal);
        _lblDiscount.Text = disc > 0 ? $"-{UIHelper.FormatCurrency(disc)}" : "PKR 0";
        _lblTax.Text = taxAmt > 0 ? $"+{UIHelper.FormatCurrency(taxAmt)}" : "PKR 0";
        _lblGrandTotal.Text = UIHelper.FormatCurrency(grandTotal);

        decimal.TryParse(_txtPaidAmount.Text, out decimal paid);
        var pm = _cmbPaymentMethod.SelectedItem is PaymentMethod m ? m : _sale.PaymentMethod;

        if (pm == PaymentMethod.PayLater)
        {
            if (paid >= grandTotal && grandTotal > 0)
            {
                _lblStatusInfo.Text = $"Status:  ✓ Completed (Fully Paid: {UIHelper.FormatCurrency(paid)})";
                _lblStatusInfo.ForeColor = AppTheme.AccentSuccess;
            }
            else
            {
                decimal remaining = Math.Max(0, grandTotal - paid);
                _lblStatusInfo.Text = $"Status:  ⏳ Pending Bill (Outstanding Due: {UIHelper.FormatCurrency(remaining)})";
                _lblStatusInfo.ForeColor = AppTheme.AccentWarning;
            }
        }
        else
        {
            if (paid >= grandTotal || paid <= 0)
            {
                _lblStatusInfo.Text = "Status:  ✓ Completed";
                _lblStatusInfo.ForeColor = AppTheme.AccentSuccess;
            }
            else
            {
                decimal remaining = Math.Max(0, grandTotal - paid);
                _lblStatusInfo.Text = $"Status:  ⏳ Partial / Pending (Due: {UIHelper.FormatCurrency(remaining)})";
                _lblStatusInfo.ForeColor = AppTheme.AccentWarning;
            }
        }
    }

    private async Task SaveChangesAsync()
    {
        if (_serviceProvider == null)
        {
            UIHelper.ShowError("Service provider not available.");
            return;
        }

        if (_itemRows.Count == 0)
        {
            UIHelper.ShowError("A receipt must contain at least one item.");
            return;
        }

        decimal.TryParse(_txtDiscount.Text, out decimal disc);
        decimal.TryParse(_txtReturnAmount.Text, out decimal returnAmt);
        decimal.TryParse(_txtTax.Text, out decimal taxPct);
        decimal.TryParse(_txtPrevPending.Text, out decimal prevPending);
        decimal subTotal = _itemRows.Sum(r => r.LineTotal);

        if (disc > subTotal)
        {
            UIHelper.ShowError("Discount cannot exceed SubTotal.");
            return;
        }
        if (disc < 0)
        {
            UIHelper.ShowError("Discount cannot be negative.");
            return;
        }
        if (returnAmt < 0)
        {
            UIHelper.ShowError("Return amount cannot be negative.");
            return;
        }
        if (prevPending < 0)
        {
            UIHelper.ShowError("Previous pending amount cannot be negative.");
            return;
        }
        if (taxPct < 0)
        {
            UIHelper.ShowError("Tax percent cannot be negative.");
            return;
        }

        decimal taxAmt = Math.Round(subTotal * (taxPct / 100m), 2);
        decimal grandTotal = Math.Max(0, Math.Round(subTotal - disc - returnAmt + taxAmt + prevPending, 0, MidpointRounding.AwayFromZero));

        int? salesmanId = null;
        if (_cmbSalesman.SelectedValue is int sId && sId > 0)
            salesmanId = sId;

        var paymentMethod = (PaymentMethod)(_cmbPaymentMethod.SelectedItem ?? _sale.PaymentMethod);
        var orderType = (OrderType)(_cmbOrderType.SelectedItem ?? _sale.OrderType);

        decimal.TryParse(_txtPaidAmount.Text, out decimal paidAmt);
        if (paymentMethod != PaymentMethod.PayLater && paidAmt <= 0)
        {
            paidAmt = grandTotal;
        }

        if (paymentMethod == PaymentMethod.PayLater && string.IsNullOrWhiteSpace(_txtCustomerName.Text.Trim()) && string.IsNullOrWhiteSpace(_txtCustomerPhone.Text.Trim()))
        {
            using var custDialog = new Forms.Billing.CustomerPromptDialog(
                grandTotal,
                _txtCustomerName.Text.Trim(),
                _txtCustomerPhone.Text.Trim(),
                null,
                null,
                isPendingBill: true
            );

            if (custDialog.ShowDialog(this) == DialogResult.OK && !custDialog.IsSkipped)
            {
                if (!string.IsNullOrWhiteSpace(custDialog.CustomerName))
                    _txtCustomerName.Text = custDialog.CustomerName;
                if (!string.IsNullOrWhiteSpace(custDialog.CustomerPhone))
                    _txtCustomerPhone.Text = custDialog.CustomerPhone;
            }
        }

        foreach (var r in _itemRows)
        {
            if (!r.IsOutsourced && r.ProductId.HasValue)
            {
                if (r.Quantity > r.AvailableStock)
                {
                    UIHelper.ShowError($"Item '{r.ProductName}' exceeds available stock! Requested: {r.Quantity}, Available: {r.AvailableStock}.");
                    return;
                }
                if (r.BasePrice > 0 && r.UnitPrice < r.BasePrice)
                {
                    r.UnitPrice = r.BasePrice;
                }
            }
        }

        var updateItems = _itemRows.Select(r => new UpdateSaleItemDto(
            r.Id,
            r.Quantity,
            r.UnitPrice,
            r.DiscountPercent,
            r.CustomPrices,
            r.UnitCost,
            r.OutsourceSupplier,
            r.IsCostSettled,
            r.ProductId,
            r.ProductVariantId,
            r.ProductName,
            r.SelectedSize,
            r.SelectedColor,
            r.IsOutsourced,
            r.OutsourceItemName
        )).ToList();

        var dto = new UpdateSaleDto(
            _sale.Id,
            _txtCustomerName.Text.Trim(),
            _txtCustomerPhone.Text.Trim(),
            salesmanId,
            paymentMethod,
            orderType,
            disc,
            taxPct,
            paidAmt,
            updateItems,
            ReturnAmount: returnAmt,
            PreviousPendingAmount: prevPending
        );

        try
        {
            _btnSave.Enabled = false;
            var saleService = _serviceProvider.GetRequiredService<ISaleService>();
            UpdatedSale = await saleService.UpdateSaleAsync(dto);

            UIHelper.ShowSuccess($"Invoice #{_sale.InvoiceNumber} updated successfully!");
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            _btnSave.Enabled = true;
            UIHelper.ShowError($"Failed to update sale: {ex.Message}");
        }
    }
}

