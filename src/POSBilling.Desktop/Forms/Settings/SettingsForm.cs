using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using POSBilling.Business.DTOs;
using POSBilling.Business.Interfaces;
using POSBilling.Common.Enums;
using POSBilling.Data.Context;
using POSBilling.Desktop.Helpers;

namespace POSBilling.Desktop.Forms.Settings;

public partial class SettingsForm : Form
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ISettingService _settingService;

    // General Info Controls
    private TextBox _txtBusinessName = null!;
    private TextBox _txtBusinessPhone = null!;
    private TextBox _txtBusinessAddress = null!;
    private TextBox _txtCurrency = null!;
    private TextBox _txtTaxPercent = null!;
    private CheckBox _chkDefaultCustomerMode = null!;
    private ComboBox _cmbAiBillProvider = null!;
    private TextBox _txtAiBillApiKey = null!;
    private TextBox _txtAiBillModel = null!;
    private NumericUpDown _numAiBillDailyLimit = null!;
    private NumericUpDown _numAiBillCooldown = null!;

    // Receipt Customization Controls
    private RadioButton _rbPaper58 = null!;
    private RadioButton _rbPaper80 = null!;
    private ComboBox _cmbFontFamily = null!;
    private Label _lblHeaderSize = null!;
    private ComboBox _cmbHeaderFontSize = null!;
    private Label _lblBodySize = null!;
    private ComboBox _cmbBodyFontSize = null!;
    private Label _lblTotalSize = null!;
    private ComboBox _cmbTotalFontSize = null!;
    private Label _lblFooterSize = null!;
    private ComboBox _cmbFooterFontSize = null!;

    private CheckBox _chkShowLogo = null!;
    private CheckBox _chkShowStoreName = null!;
    private CheckBox _chkShowAddress = null!;
    private CheckBox _chkShowPhone = null!;
    private CheckBox _chkShowTaxNumber = null!;
    private CheckBox _chkShowHeaderNote = null!;
    private CheckBox _chkShowInvoiceNumber = null!;
    private CheckBox _chkShowDateTime = null!;
    private CheckBox _chkShowSalesman = null!;
    private CheckBox _chkShowCustomer = null!;
    private CheckBox _chkShowPaymentMethod = null!;
    private CheckBox _chkShowTaxSummary = null!;
    private CheckBox _chkShowChangeReturn = null!;
    private CheckBox _chkShowBarcode = null!;
    private CheckBox _chkShowReturnPolicy = null!;
    private CheckBox _chkShowFooterNote = null!;
    private CheckBox _chkShowProductVariants = null!;

    private TextBox _txtReceiptHeader = null!;
    private TextBox _txtReceiptFooter = null!;
    private TextBox _txtReturnPolicy = null!;

    private CheckBox _chkAutoCutPaper = null!;
    private CheckBox _chkOpenCashDrawer = null!;

    private ComboBox _cmbLeftMargin = null!;
    private ComboBox _cmbPrintableWidth = null!;
    private ComboBox _cmbSectionSpacing = null!;

    private PictureBox _picLogo = null!;
    private string? _currentLogoBase64;
    private PictureBox _picReceiptPreview = null!;
    private Panel _previewScrollPanel = null!;

    private TextBox _txtAutoBackupDir = null!;
    private Label _lblLastBackup = null!;
    private CheckBox _chkAutoBackupScheduled = null!;
    private ComboBox _cmbAutoBackupTime = null!;
    private CheckBox _chkAutoBackupOnStartup = null!;
    private NumericUpDown _numRetentionDays = null!;

    // Printer Settings Controls
    private ComboBox _cmbPrintMode = null!;
    private ComboBox _cmbCashierPrinter = null!;
    private ComboBox _cmbKitchenPrinter = null!;
    private ComboBox _cmbReceiptCopies = null!;
    private ComboBox _cmbLabelPrinter = null!;
    private NumericUpDown _numLabelWidthMm = null!;
    private NumericUpDown _numLabelHeightMm = null!;
    private ComboBox _cmbLabelCodeType = null!;
    private CheckBox _chkLabelShowStore = null!;
    private CheckBox _chkLabelShowPrice = null!;
    private CheckBox _chkLabelShowDiscountPrice = null!;

    // Security Controls
    private ComboBox _cmbQ1 = null!;
    private TextBox _txtA1 = null!;
    private ComboBox _cmbQ2 = null!;
    private TextBox _txtA2 = null!;
    private ComboBox _cmbQ3 = null!;
    private TextBox _txtA3 = null!;
    private TextBox _txtMasterKey = null!;

    private bool _isLoading = false;

    public SettingsForm(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
        _settingService = serviceProvider.GetRequiredService<ISettingService>();

        InitializeComponent();
        this.Load += async (s, e) => await LoadSettingsAsync();
    }

    private void InitializeComponent()
    {
        this.Text = "Walk & Wear Mall — System & Hardware Settings";
        this.BackColor = AppTheme.BackgroundDark;
        this.Font = AppTheme.FontBody;
        this.Size = new Size(1180, 780);
        this.MinimumSize = new Size(980, 620);
        this.StartPosition = FormStartPosition.CenterParent;

        // Root TableLayoutPanel ensures 100% reliable layout structure with no overlapping
        var rootTable = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = AppTheme.BackgroundDark,
            Padding = new Padding(12),
            Margin = new Padding(0)
        };
        rootTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 45F)); // Row 0: Top Header
        rootTable.RowStyles.Add(new RowStyle(SizeType.Percent, 100F)); // Row 1: TabControl
        rootTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 50F)); // Row 2: Bottom Save Bar
        this.Controls.Add(rootTable);

        // --- Row 0: Header ---
        var pnlHeader = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 4) };
        var lblTitle = new Label
        {
            Text = "System Settings & Hardware",
            Font = AppTheme.FontTitle,
            ForeColor = AppTheme.TextPrimary,
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(4, 8)
        };
        pnlHeader.Controls.Add(lblTitle);
        rootTable.Controls.Add(pnlHeader, 0, 0);

        // --- Row 1: TabControl ---
        var tabs = new TabControl
        {
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI", 10.5f)
        };
        rootTable.Controls.Add(tabs, 0, 1);

        // --- Row 2: Bottom Action Bar ---
        var pnlBottom = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 6, 0, 0) };
        var btnSave = new Button
        {
            Text = "💾 Save Settings",
            Width = 175,
            Height = 40,
            Location = new Point(4, 4),
            Font = new Font("Segoe UI", 10.5f, FontStyle.Bold)
        };
        AppTheme.StylePrimaryButton(btnSave);
        btnSave.Click += async (s, e) => await SaveSettingsAsync();
        pnlBottom.Controls.Add(btnSave);
        rootTable.Controls.Add(pnlBottom, 0, 2);

        // ==========================================
        // TAB 1: GENERAL INFO
        // ==========================================
        var tabGeneral = new TabPage("General Info");
        tabGeneral.BackColor = AppTheme.BackgroundPanel;

        _txtBusinessName = new TextBox { Width = 380, Font = new Font("Segoe UI", 11f) };
        _txtBusinessPhone = new TextBox { Width = 380, Font = new Font("Segoe UI", 11f) };
        _txtBusinessAddress = new TextBox { Width = 380, Multiline = true, Height = 60, Font = new Font("Segoe UI", 11f) };
        _txtCurrency = new TextBox { Width = 140, Font = new Font("Segoe UI", 11f) };
        _txtTaxPercent = new TextBox { Width = 140, Font = new Font("Segoe UI", 11f) };
        _chkDefaultCustomerMode = new CheckBox
        {
            Text = "Enable Customer Mode by Default (hide product prices on billing tiles)",
            Checked = true,
            AutoSize = true,
            ForeColor = AppTheme.TextPrimary,
            Font = new Font("Segoe UI", 10.5f),
            Margin = new Padding(0, 6, 0, 0)
        };

        _cmbAiBillProvider = new ComboBox
        {
            Width = 340,
            Font = new Font("Segoe UI", 10.5f),
            DropDownStyle = ComboBoxStyle.DropDownList
        };
        _cmbAiBillProvider.Items.AddRange(new object[]
        {
            "OpenRouter (Free Auto-Model)",
            "Google Gemini (AI Studio Free)",
            "Offline OCR Only (No API)"
        });
        _cmbAiBillProvider.SelectedIndex = 0;

        var pnlAiKeyRow = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Margin = new Padding(0)
        };
        _txtAiBillApiKey = new TextBox
        {
            Width = 340,
            Font = new Font("Segoe UI", 10.5f),
            UseSystemPasswordChar = true,
            PlaceholderText = "Paste OpenRouter (sk-or-...) or Gemini API key..."
        };
        var btnToggleAiKey = new Button
        {
            Text = "👁",
            Width = 38,
            Height = 30,
            Margin = new Padding(6, 0, 6, 0)
        };
        AppTheme.StyleSecondaryButton(btnToggleAiKey);
        btnToggleAiKey.Click += (_, __) => _txtAiBillApiKey.UseSystemPasswordChar = !_txtAiBillApiKey.UseSystemPasswordChar;

        var btnTestAiKey = new Button
        {
            Text = "🔌 Test Key",
            Width = 105,
            Height = 30,
            Margin = new Padding(0)
        };
        AppTheme.StyleSecondaryButton(btnTestAiKey);
        btnTestAiKey.Click += async (_, __) =>
        {
            btnTestAiKey.Enabled = false;
            btnTestAiKey.Text = "Testing...";
            try
            {
                var cfg = BuildAiBillSettingsFromUi();
                var (ok, msg) = await POSBilling.Business.Services.AiBillScannerService.TestConnectionAsync(cfg);
                if (ok) UIHelper.ShowSuccess(msg);
                else UIHelper.ShowError(msg);
            }
            finally
            {
                btnTestAiKey.Enabled = true;
                btnTestAiKey.Text = "🔌 Test Key";
            }
        };
        pnlAiKeyRow.Controls.Add(_txtAiBillApiKey);
        pnlAiKeyRow.Controls.Add(btnToggleAiKey);
        pnlAiKeyRow.Controls.Add(btnTestAiKey);

        _txtAiBillModel = new TextBox
        {
            Width = 340,
            Font = new Font("Segoe UI", 10.5f),
            Text = "auto",
            PlaceholderText = "auto (automatically rotates free vision models)"
        };

        var pnlAiLimitsRow = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Margin = new Padding(0)
        };
        _numAiBillDailyLimit = new NumericUpDown
        {
            Width = 90,
            Minimum = 0,
            Maximum = 10000,
            Value = 50,
            Font = new Font("Segoe UI", 10.5f)
        };
        _numAiBillCooldown = new NumericUpDown
        {
            Width = 75,
            Minimum = 0,
            Maximum = 120,
            Value = 5,
            Font = new Font("Segoe UI", 10.5f)
        };
        pnlAiLimitsRow.Controls.Add(_numAiBillDailyLimit);
        pnlAiLimitsRow.Controls.Add(new Label { Text = "scans/day (0 = Unlimited)   Cooldown (sec):", ForeColor = AppTheme.TextSecondary, AutoSize = true, Margin = new Padding(8, 6, 8, 0) });
        pnlAiLimitsRow.Controls.Add(_numAiBillCooldown);

        _txtBusinessName.TextChanged += (s, e) => UpdateLiveReceiptPreview();
        _txtBusinessPhone.TextChanged += (s, e) => UpdateLiveReceiptPreview();
        _txtBusinessAddress.TextChanged += (s, e) => UpdateLiveReceiptPreview();
        _txtCurrency.TextChanged += (s, e) => UpdateLiveReceiptPreview();

        var layoutGeneral = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(25), ColumnCount = 2, RowCount = 11, AutoSize = true };
        layoutGeneral.Controls.Add(new Label { Text = "Business Name", ForeColor = AppTheme.TextPrimary, AutoSize = true }, 0, 0);
        layoutGeneral.Controls.Add(_txtBusinessName, 1, 0);
        layoutGeneral.Controls.Add(new Label { Text = "Phone / WhatsApp", ForeColor = AppTheme.TextPrimary, AutoSize = true }, 0, 1);
        layoutGeneral.Controls.Add(_txtBusinessPhone, 1, 1);
        layoutGeneral.Controls.Add(new Label { Text = "Store Address", ForeColor = AppTheme.TextPrimary, AutoSize = true }, 0, 2);
        layoutGeneral.Controls.Add(_txtBusinessAddress, 1, 2);
        layoutGeneral.Controls.Add(new Label { Text = "Currency Symbol", ForeColor = AppTheme.TextPrimary, AutoSize = true }, 0, 3);
        layoutGeneral.Controls.Add(_txtCurrency, 1, 3);
        layoutGeneral.Controls.Add(new Label { Text = "Default Tax %", ForeColor = AppTheme.TextPrimary, AutoSize = true }, 0, 4);
        layoutGeneral.Controls.Add(_txtTaxPercent, 1, 4);
        layoutGeneral.Controls.Add(new Label { Text = "Billing Terminal", ForeColor = AppTheme.TextPrimary, AutoSize = true }, 0, 5);
        layoutGeneral.Controls.Add(_chkDefaultCustomerMode, 1, 5);

        var lblAiHeading = new Label
        {
            Text = "📷 AI Handwritten Bill Scanner (OpenRouter Free / Gemini)",
            Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
            ForeColor = AppTheme.AccentPrimary,
            AutoSize = true,
            Margin = new Padding(0, 16, 0, 6)
        };
        layoutGeneral.Controls.Add(lblAiHeading, 0, 6);
        layoutGeneral.SetColumnSpan(lblAiHeading, 2);

        layoutGeneral.Controls.Add(new Label { Text = "AI Provider", ForeColor = AppTheme.TextPrimary, AutoSize = true, Anchor = AnchorStyles.Left }, 0, 7);
        layoutGeneral.Controls.Add(_cmbAiBillProvider, 1, 7);
        layoutGeneral.Controls.Add(new Label { Text = "API Key", ForeColor = AppTheme.TextPrimary, AutoSize = true, Anchor = AnchorStyles.Left }, 0, 8);
        layoutGeneral.Controls.Add(pnlAiKeyRow, 1, 8);
        layoutGeneral.Controls.Add(new Label { Text = "Vision Model", ForeColor = AppTheme.TextPrimary, AutoSize = true, Anchor = AnchorStyles.Left }, 0, 9);
        layoutGeneral.Controls.Add(_txtAiBillModel, 1, 9);
        layoutGeneral.Controls.Add(new Label { Text = "Daily Scan Limit", ForeColor = AppTheme.TextPrimary, AutoSize = true, Anchor = AnchorStyles.Left }, 0, 10);
        layoutGeneral.Controls.Add(pnlAiLimitsRow, 1, 10);

        tabGeneral.Controls.Add(layoutGeneral);
        tabs.TabPages.Add(tabGeneral);

        // ==========================================
        // TAB 2: RECEIPT CUSTOMIZATION (2/3 CONTROLS, 1/3 PREVIEW)
        // ==========================================
        var tabReceipt = new TabPage("Receipt Customization");
        tabReceipt.BackColor = AppTheme.BackgroundPanel;

        // 2-Column TableLayoutPanel: Left 65% (2/3) and Right 35% (1/3)
        var layoutReceipt = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = AppTheme.BackgroundPanel,
            Padding = new Padding(6),
            Margin = new Padding(0)
        };
        layoutReceipt.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 65F)); // 2/3 of screen
        layoutReceipt.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35F)); // 1/3 of screen (Preview)
        layoutReceipt.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        // --- LEFT PANEL: SCROLLABLE CONTROLS (2/3 of screen) ---
        var leftScrollPanel = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            BackColor = AppTheme.BackgroundPanel,
            Padding = new Padding(8)
        };

        // --- Section 1: Quick Preset Toolbar ---
        var pnlPresets = new Panel
        {
            Dock = DockStyle.Top,
            Height = 48,
            BackColor = AppTheme.BackgroundCard,
            Padding = new Padding(6),
            Margin = new Padding(0, 0, 0, 10)
        };
        pnlPresets.Paint += (s, e) =>
        {
            using var pen = new Pen(AppTheme.AccentPrimary, 1.5f);
            e.Graphics.DrawRectangle(pen, 0, 0, pnlPresets.Width - 1, pnlPresets.Height - 1);
        };

        var lblPresetTitle = new Label
        {
            Text = "⚡ Presets:",
            Font = AppTheme.FontBodyBold,
            ForeColor = AppTheme.AccentPrimary,
            Location = new Point(10, 14),
            AutoSize = true
        };

        var btnPreset58 = new Button
        {
            Text = "📄 57/58mm Default",
            Width = 175,
            Height = 32,
            Location = new Point(140, 7),
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
        };
        AppTheme.StyleSecondaryButton(btnPreset58);
        btnPreset58.Click += (s, e) => Apply58mmPreset();

        var btnPreset80 = new Button
        {
            Text = "📜 80mm Default",
            Width = 175,
            Height = 32,
            Location = new Point(325, 7),
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
        };
        AppTheme.StyleSecondaryButton(btnPreset80);
        btnPreset80.Click += (s, e) => Apply80mmPreset();

        pnlPresets.Controls.Add(lblPresetTitle);
        pnlPresets.Controls.Add(btnPreset58);
        pnlPresets.Controls.Add(btnPreset80);

        // --- Section 2: Paper Roll & Custom Text Sizes ---
        var grpTypography = new GroupBox
        {
            Text = " 📐 Paper Roll & Custom Text Sizes ",
            ForeColor = AppTheme.TextPrimary,
            Font = AppTheme.FontBodyBold,
            Dock = DockStyle.Top,
            Height = 215,
            Padding = new Padding(12),
            Margin = new Padding(0, 8, 0, 10)
        };

        // 1. Paper Size Radios (57/58mm vs 80mm)
        var pnlPaper = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 32,
            FlowDirection = FlowDirection.LeftToRight,
            Padding = new Padding(4, 0, 0, 0)
        };
        _rbPaper58 = new RadioButton { Text = "57/58mm (2-inch Thermal Roll)", AutoSize = true, Font = AppTheme.FontBody, ForeColor = AppTheme.TextPrimary, Margin = new Padding(0, 0, 20, 0) };
        _rbPaper80 = new RadioButton { Text = "80mm (3-inch Thermal Roll / Standard)", AutoSize = true, Font = AppTheme.FontBody, ForeColor = AppTheme.TextPrimary, Checked = true };

        _rbPaper58.CheckedChanged += (s, e) =>
        {
            if (_rbPaper58.Checked && !_isLoading)
            {
                UpdateFontSizeHints(is58mm: true, applyValues: true);
                UpdateLiveReceiptPreview();
            }
        };
        _rbPaper80.CheckedChanged += (s, e) =>
        {
            if (_rbPaper80.Checked && !_isLoading)
            {
                UpdateFontSizeHints(is58mm: false, applyValues: true);
                UpdateLiveReceiptPreview();
            }
        };
        pnlPaper.Controls.Add(_rbPaper58);
        pnlPaper.Controls.Add(_rbPaper80);

        // 2. Font Family Selector
        var pnlFontFamily = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 38,
            FlowDirection = FlowDirection.LeftToRight,
            Padding = new Padding(4, 4, 0, 0)
        };
        var lblFont = new Label { Text = "Font Family:", AutoSize = true, Font = AppTheme.FontBodyBold, ForeColor = AppTheme.TextPrimary, Margin = new Padding(0, 5, 10, 0) };
        _cmbFontFamily = new ComboBox { Width = 220, DropDownStyle = ComboBoxStyle.DropDownList, Font = AppTheme.FontBody };
        _cmbFontFamily.Items.AddRange(new[] { "Courier New", "Consolas", "Segoe UI", "Lucida Console" });
        _cmbFontFamily.SelectedIndex = 0;
        _cmbFontFamily.SelectedIndexChanged += (s, e) => UpdateLiveReceiptPreview();
        pnlFontFamily.Controls.Add(lblFont);
        pnlFontFamily.Controls.Add(_cmbFontFamily);

        // 3. 4 Size Selectors (with dynamic default hint labels)
        var tblFontSizes = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 65,
            ColumnCount = 4,
            RowCount = 1,
            Padding = new Padding(4, 6, 4, 0)
        };
        tblFontSizes.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
        tblFontSizes.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
        tblFontSizes.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
        tblFontSizes.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
        tblFontSizes.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        // Header Font Column
        var pnlH = new Panel { Dock = DockStyle.Fill, Margin = new Padding(2) };
        _lblHeaderSize = new Label { Text = "Header (Def: 14)", Font = new Font("Segoe UI", 9f, FontStyle.Bold), ForeColor = AppTheme.TextSecondary, Location = new Point(0, 0), AutoSize = true };
        _cmbHeaderFontSize = new ComboBox { Location = new Point(0, 22), Width = 110, DropDownStyle = ComboBoxStyle.DropDownList, Font = AppTheme.FontBody };
        _cmbHeaderFontSize.Items.AddRange(new[] { "7", "7.5", "8", "8.5", "9", "9.5", "10", "10.5", "11", "11.5", "12", "12.5", "13", "13.5", "14", "15", "16", "18", "20" });
        _cmbHeaderFontSize.SelectedItem = "14";
        _cmbHeaderFontSize.SelectedIndexChanged += (s, e) => UpdateLiveReceiptPreview();
        pnlH.Controls.Add(_lblHeaderSize);
        pnlH.Controls.Add(_cmbHeaderFontSize);

        // Body Font Column
        var pnlB = new Panel { Dock = DockStyle.Fill, Margin = new Padding(2) };
        _lblBodySize = new Label { Text = "Body (Def: 9)", Font = new Font("Segoe UI", 9f, FontStyle.Bold), ForeColor = AppTheme.TextSecondary, Location = new Point(0, 0), AutoSize = true };
        _cmbBodyFontSize = new ComboBox { Location = new Point(0, 22), Width = 110, DropDownStyle = ComboBoxStyle.DropDownList, Font = AppTheme.FontBody };
        _cmbBodyFontSize.Items.AddRange(new[] { "4.5", "5", "5.5", "6", "6.5", "7", "7.5", "8", "8.5", "9", "9.5", "10", "10.5", "11", "12" });
        _cmbBodyFontSize.SelectedItem = "9";
        _cmbBodyFontSize.SelectedIndexChanged += (s, e) => UpdateLiveReceiptPreview();
        pnlB.Controls.Add(_lblBodySize);
        pnlB.Controls.Add(_cmbBodyFontSize);

        // Total Font Column
        var pnlT = new Panel { Dock = DockStyle.Fill, Margin = new Padding(2) };
        _lblTotalSize = new Label { Text = "Total (Def: 12)", Font = new Font("Segoe UI", 9f, FontStyle.Bold), ForeColor = AppTheme.TextSecondary, Location = new Point(0, 0), AutoSize = true };
        _cmbTotalFontSize = new ComboBox { Location = new Point(0, 22), Width = 110, DropDownStyle = ComboBoxStyle.DropDownList, Font = AppTheme.FontBody };
        _cmbTotalFontSize.Items.AddRange(new[] { "5.5", "6", "6.5", "7", "7.5", "8", "8.5", "9", "9.5", "10", "10.5", "11", "11.5", "12", "13", "14", "15", "16" });
        _cmbTotalFontSize.SelectedItem = "12";
        _cmbTotalFontSize.SelectedIndexChanged += (s, e) => UpdateLiveReceiptPreview();
        pnlT.Controls.Add(_lblTotalSize);
        pnlT.Controls.Add(_cmbTotalFontSize);

        // Footer Font Column
        var pnlF = new Panel { Dock = DockStyle.Fill, Margin = new Padding(2) };
        _lblFooterSize = new Label { Text = "Footer (Def: 8.5)", Font = new Font("Segoe UI", 9f, FontStyle.Bold), ForeColor = AppTheme.TextSecondary, Location = new Point(0, 0), AutoSize = true };
        _cmbFooterFontSize = new ComboBox { Location = new Point(0, 22), Width = 110, DropDownStyle = ComboBoxStyle.DropDownList, Font = AppTheme.FontBody };
        _cmbFooterFontSize.Items.AddRange(new[] { "4.5", "5", "5.5", "6", "6.5", "7", "7.5", "8", "8.5", "9", "9.5", "10", "10.5", "11", "12" });
        _cmbFooterFontSize.SelectedItem = "8.5";
        _cmbFooterFontSize.SelectedIndexChanged += (s, e) => UpdateLiveReceiptPreview();
        pnlF.Controls.Add(_lblFooterSize);
        pnlF.Controls.Add(_cmbFooterFontSize);

        tblFontSizes.Controls.Add(pnlH, 0, 0);
        tblFontSizes.Controls.Add(pnlB, 1, 0);
        tblFontSizes.Controls.Add(pnlT, 2, 0);
        tblFontSizes.Controls.Add(pnlF, 3, 0);

        grpTypography.Controls.Add(tblFontSizes);
        grpTypography.Controls.Add(pnlFontFamily);
        grpTypography.Controls.Add(pnlPaper);

        // --- Section 2b: Margins, Width & Spacing (Padding) ---
        var grpMarginsSpacing = new GroupBox
        {
            Text = " 📏 Margins, Printable Width & Spacing (Custom Padding) ",
            ForeColor = AppTheme.TextPrimary,
            Font = AppTheme.FontBodyBold,
            Dock = DockStyle.Top,
            Height = 100,
            Padding = new Padding(10),
            Margin = new Padding(0, 8, 0, 10)
        };

        var tblSpacing = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            Padding = new Padding(2, 2, 2, 0)
        };
        tblSpacing.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33F));
        tblSpacing.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33F));
        tblSpacing.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33F));
        tblSpacing.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        // Column 1: Left Margin / Padding
        var pnlMargin = new Panel { Dock = DockStyle.Fill, Margin = new Padding(2) };
        var lblMargin = new Label { Text = "Left Margin / Padding:", Font = new Font("Segoe UI", 9f, FontStyle.Bold), ForeColor = AppTheme.TextSecondary, Location = new Point(0, 0), AutoSize = true };
        _cmbLeftMargin = new ComboBox { Location = new Point(0, 22), Width = 150, DropDownStyle = ComboBoxStyle.DropDownList, Font = AppTheme.FontBody };
        _cmbLeftMargin.Items.AddRange(new object[] { "0 px (No Margin)", "2 px (Recommended 58mm)", "4 px (Recommended 80mm)", "6 px", "8 px", "12 px", "16 px" });
        _cmbLeftMargin.SelectedIndex = 1;
        _cmbLeftMargin.SelectedIndexChanged += (s, e) => UpdateLiveReceiptPreview();
        pnlMargin.Controls.Add(lblMargin);
        pnlMargin.Controls.Add(_cmbLeftMargin);

        // Column 2: Printable Width
        var pnlWidth = new Panel { Dock = DockStyle.Fill, Margin = new Padding(2) };
        var lblWidth = new Label { Text = "Printable Roll Width:", Font = new Font("Segoe UI", 9f, FontStyle.Bold), ForeColor = AppTheme.TextSecondary, Location = new Point(0, 0), AutoSize = true };
        _cmbPrintableWidth = new ComboBox { Location = new Point(0, 22), Width = 150, DropDownStyle = ComboBoxStyle.DropDownList, Font = AppTheme.FontBody };
        _cmbPrintableWidth.Items.AddRange(new object[] { "Auto (Fit Paper Roll)", "175 px (Narrow 58mm)", "185 px (Standard 58mm)", "200 px (Wide 58mm)", "260 px (Narrow 80mm)", "270 px (Standard 80mm)", "285 px (Wide 80mm)" });
        _cmbPrintableWidth.SelectedIndex = 0;
        _cmbPrintableWidth.SelectedIndexChanged += (s, e) => UpdateLiveReceiptPreview();
        pnlWidth.Controls.Add(lblWidth);
        pnlWidth.Controls.Add(_cmbPrintableWidth);

        // Column 3: Section & Heading Spacing
        var pnlGap = new Panel { Dock = DockStyle.Fill, Margin = new Padding(2) };
        var lblGap = new Label { Text = "Heading & Section Spacing:", Font = new Font("Segoe UI", 9f, FontStyle.Bold), ForeColor = AppTheme.TextSecondary, Location = new Point(0, 0), AutoSize = true };
        _cmbSectionSpacing = new ComboBox { Location = new Point(0, 22), Width = 150, DropDownStyle = ComboBoxStyle.DropDownList, Font = AppTheme.FontBody };
        _cmbSectionSpacing.Items.AddRange(new object[] { "2 px (Compact)", "4 px (Normal) [Default]", "6 px (Relaxed)", "8 px (Spacious)", "12 px (Extra Wide)" });
        _cmbSectionSpacing.SelectedIndex = 1;
        _cmbSectionSpacing.SelectedIndexChanged += (s, e) => UpdateLiveReceiptPreview();
        pnlGap.Controls.Add(lblGap);
        pnlGap.Controls.Add(_cmbSectionSpacing);

        tblSpacing.Controls.Add(pnlMargin, 0, 0);
        tblSpacing.Controls.Add(pnlWidth, 1, 0);
        tblSpacing.Controls.Add(pnlGap, 2, 0);
        grpMarginsSpacing.Controls.Add(tblSpacing);

        // --- Section 3: What to Show on Receipt (Scrollable Box) ---
        var grpCheckboxes = new GroupBox
        {
            Text = " ☑️ What to Show on Receipt (Scroll to view all 17 options) ",
            ForeColor = AppTheme.TextPrimary,
            Font = AppTheme.FontBodyBold,
            Dock = DockStyle.Top,
            Height = 220,
            Padding = new Padding(8),
            Margin = new Padding(0, 8, 0, 10)
        };

        var pnlScrollCheckboxes = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            Padding = new Padding(6)
        };

        var chkLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 2,
            RowCount = 9,
            Padding = new Padding(0)
        };
        chkLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        chkLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));

        for (int i = 0; i < 9; i++)
        {
            chkLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 32F));
        }

        _chkShowLogo = CreateReceiptCheckBox("Show Store Logo");
        _chkShowStoreName = CreateReceiptCheckBox("Show Store Name");
        _chkShowAddress = CreateReceiptCheckBox("Show Store Address");
        _chkShowPhone = CreateReceiptCheckBox("Show Phone / WhatsApp");
        _chkShowTaxNumber = CreateReceiptCheckBox("Show NTN / Tax Number");
        _chkShowHeaderNote = CreateReceiptCheckBox("Show Header Greeting Note");
        _chkShowInvoiceNumber = CreateReceiptCheckBox("Show Invoice Number");
        _chkShowDateTime = CreateReceiptCheckBox("Show Date & Time");

        _chkShowSalesman = CreateReceiptCheckBox("Show Salesman Name");
        _chkShowCustomer = CreateReceiptCheckBox("Show Customer Details");
        _chkShowPaymentMethod = CreateReceiptCheckBox("Show Payment Method & Type");
        _chkShowTaxSummary = CreateReceiptCheckBox("Show Subtotal & Tax");
        _chkShowChangeReturn = CreateReceiptCheckBox("Show Cash & Change Due");
        _chkShowBarcode = CreateReceiptCheckBox("Show Invoice Barcode");
        _chkShowReturnPolicy = CreateReceiptCheckBox("Show Return Policy Note");
        _chkShowFooterNote = CreateReceiptCheckBox("Show Thank You / Footer Note");
        _chkShowProductVariants = CreateReceiptCheckBox("Show Product Variants");

        chkLayout.Controls.Add(_chkShowLogo, 0, 0);
        chkLayout.Controls.Add(_chkShowSalesman, 1, 0);

        chkLayout.Controls.Add(_chkShowStoreName, 0, 1);
        chkLayout.Controls.Add(_chkShowCustomer, 1, 1);

        chkLayout.Controls.Add(_chkShowAddress, 0, 2);
        chkLayout.Controls.Add(_chkShowPaymentMethod, 1, 2);

        chkLayout.Controls.Add(_chkShowPhone, 0, 3);
        chkLayout.Controls.Add(_chkShowTaxSummary, 1, 3);

        chkLayout.Controls.Add(_chkShowTaxNumber, 0, 4);
        chkLayout.Controls.Add(_chkShowChangeReturn, 1, 4);

        chkLayout.Controls.Add(_chkShowHeaderNote, 0, 5);
        chkLayout.Controls.Add(_chkShowBarcode, 1, 5);

        chkLayout.Controls.Add(_chkShowInvoiceNumber, 0, 6);
        chkLayout.Controls.Add(_chkShowReturnPolicy, 1, 6);

        chkLayout.Controls.Add(_chkShowDateTime, 0, 7);
        chkLayout.Controls.Add(_chkShowFooterNote, 1, 7);

        chkLayout.Controls.Add(_chkShowProductVariants, 0, 8);

        pnlScrollCheckboxes.Controls.Add(chkLayout);
        grpCheckboxes.Controls.Add(pnlScrollCheckboxes);

        // --- Section 4: Custom Notes & Policy ---
        var grpText = new GroupBox
        {
            Text = " ✍️ Custom Receipt Notes & Policy ",
            ForeColor = AppTheme.TextPrimary,
            Font = AppTheme.FontBodyBold,
            Dock = DockStyle.Top,
            Height = 210,
            Padding = new Padding(10),
            Margin = new Padding(0, 8, 0, 10)
        };

        var textLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 3, Padding = new Padding(0) };
        textLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 125));
        textLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        textLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 33.3f));
        textLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 33.3f));
        textLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 33.4f));

        _txtReceiptHeader = new TextBox { Dock = DockStyle.Fill, Multiline = true, Height = 42, Font = AppTheme.FontBody };
        _txtReceiptFooter = new TextBox { Dock = DockStyle.Fill, Multiline = true, Height = 42, Font = AppTheme.FontBody };
        _txtReturnPolicy = new TextBox { Dock = DockStyle.Fill, Multiline = true, Height = 42, Font = AppTheme.FontBody };

        _txtReceiptHeader.TextChanged += (s, e) => UpdateLiveReceiptPreview();
        _txtReceiptFooter.TextChanged += (s, e) => UpdateLiveReceiptPreview();
        _txtReturnPolicy.TextChanged += (s, e) => UpdateLiveReceiptPreview();

        textLayout.Controls.Add(new Label { Text = "Header Greeting:", ForeColor = AppTheme.TextPrimary, AutoSize = true, Font = AppTheme.FontBody, Anchor = AnchorStyles.Left }, 0, 0);
        textLayout.Controls.Add(_txtReceiptHeader, 1, 0);
        textLayout.Controls.Add(new Label { Text = "Footer Note:", ForeColor = AppTheme.TextPrimary, AutoSize = true, Font = AppTheme.FontBody, Anchor = AnchorStyles.Left }, 0, 1);
        textLayout.Controls.Add(_txtReceiptFooter, 1, 1);
        textLayout.Controls.Add(new Label { Text = "Return Policy:", ForeColor = AppTheme.TextPrimary, AutoSize = true, Font = AppTheme.FontBody, Anchor = AnchorStyles.Left }, 0, 2);
        textLayout.Controls.Add(_txtReturnPolicy, 1, 2);
        grpText.Controls.Add(textLayout);

        // --- Section 5: Store Logo & Hardware Automation ---
        var grpLogoHardware = new GroupBox
        {
            Text = " 🖼️ Store Logo & Hardware Automation ",
            ForeColor = AppTheme.TextPrimary,
            Font = AppTheme.FontBodyBold,
            Dock = DockStyle.Top,
            Height = 120,
            Padding = new Padding(12),
            Margin = new Padding(0, 8, 0, 15)
        };

        var tblLogoHardware = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            Padding = new Padding(0)
        };
        tblLogoHardware.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 75F));  // Column 0: Logo Image
        tblLogoHardware.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110F)); // Column 1: Buttons
        tblLogoHardware.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));  // Column 2: Checkboxes
        tblLogoHardware.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        // 1. Logo PictureBox
        _picLogo = new PictureBox
        {
            Width = 65,
            Height = 65,
            BorderStyle = BorderStyle.FixedSingle,
            SizeMode = PictureBoxSizeMode.Zoom,
            BackColor = Color.White,
            Location = new Point(0, 6)
        };
        var pnlPic = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0) };
        pnlPic.Controls.Add(_picLogo);

        // 2. Logo Buttons (Browse & Clear)
        var pnlButtons = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0) };
        var btnBrowseLogo = new Button { Text = "Browse", Width = 95, Height = 28, Location = new Point(5, 6), Font = AppTheme.FontBody };
        AppTheme.StyleSecondaryButton(btnBrowseLogo);
        btnBrowseLogo.Click += BtnBrowse_Click;

        var btnClearLogo = new Button { Text = "Clear", Width = 95, Height = 28, Location = new Point(5, 38), Font = AppTheme.FontBody };
        AppTheme.StyleDangerButton(btnClearLogo);
        btnClearLogo.Click += (s, e) =>
        {
            _picLogo.Image = null;
            _currentLogoBase64 = null;
            UpdateLiveReceiptPreview();
        };
        pnlButtons.Controls.Add(btnBrowseLogo);
        pnlButtons.Controls.Add(btnClearLogo);

        // 3. Hardware ESC/POS Checkboxes
        var pnlHwToggles = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0) };
        _chkAutoCutPaper = new CheckBox
        {
            Text = "Auto Cut Paper (ESC/POS)",
            Font = new Font("Segoe UI", 9.5f),
            ForeColor = AppTheme.TextPrimary,
            AutoSize = true,
            Location = new Point(15, 8),
            Checked = true,
            Cursor = Cursors.Hand
        };
        _chkAutoCutPaper.CheckedChanged += (s, e) => UpdateLiveReceiptPreview();

        _chkOpenCashDrawer = new CheckBox
        {
            Text = "Open Cash Drawer (ESC/POS)",
            Font = new Font("Segoe UI", 9.5f),
            ForeColor = AppTheme.TextPrimary,
            AutoSize = true,
            Location = new Point(15, 40),
            Cursor = Cursors.Hand
        };
        _chkOpenCashDrawer.CheckedChanged += (s, e) => UpdateLiveReceiptPreview();

        pnlHwToggles.Controls.Add(_chkAutoCutPaper);
        pnlHwToggles.Controls.Add(_chkOpenCashDrawer);

        tblLogoHardware.Controls.Add(pnlPic, 0, 0);
        tblLogoHardware.Controls.Add(pnlButtons, 1, 0);
        tblLogoHardware.Controls.Add(pnlHwToggles, 2, 0);

        grpLogoHardware.Controls.Add(tblLogoHardware);

        // Add to left panel in reverse order for DockStyle.Top stacking
        leftScrollPanel.Controls.Add(grpLogoHardware);
        leftScrollPanel.Controls.Add(grpText);
        leftScrollPanel.Controls.Add(grpCheckboxes);
        leftScrollPanel.Controls.Add(grpMarginsSpacing);
        leftScrollPanel.Controls.Add(grpTypography);
        leftScrollPanel.Controls.Add(pnlPresets);

        layoutReceipt.Controls.Add(leftScrollPanel, 0, 0);

        // --- RIGHT PANEL: LIVE THERMAL RECEIPT PREVIEW (1/3 of screen) ---
        var rightReceiptPanel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(30, 41, 59),
            Padding = new Padding(6)
        };

        var pnlPreviewHeader = new Panel
        {
            Dock = DockStyle.Top,
            Height = 36,
            BackColor = AppTheme.BackgroundCard,
            Padding = new Padding(6)
        };
        var lblPreviewTitle = new Label
        {
            Text = "👁️ Real-Time Preview (1/3 Screen)",
            Font = AppTheme.FontBodyBold,
            ForeColor = AppTheme.AccentPrimary,
            Dock = DockStyle.Left,
            AutoSize = true
        };
        pnlPreviewHeader.Controls.Add(lblPreviewTitle);
        rightReceiptPanel.Controls.Add(pnlPreviewHeader);

        _previewScrollPanel = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            BackColor = Color.FromArgb(51, 65, 85),
            Padding = new Padding(10)
        };

        _picReceiptPreview = new PictureBox
        {
            SizeMode = PictureBoxSizeMode.AutoSize,
            BackColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            Location = new Point(15, 10)
        };
        _previewScrollPanel.Controls.Add(_picReceiptPreview);
        _previewScrollPanel.Resize += (s, e) => CenterReceiptPreview();
        rightReceiptPanel.Controls.Add(_previewScrollPanel);

        layoutReceipt.Controls.Add(rightReceiptPanel, 1, 0);
        tabReceipt.Controls.Add(layoutReceipt);
        tabs.TabPages.Add(tabReceipt);

        // ==========================================
        // TAB 3: PRINTER SETTINGS
        // ==========================================
        var tabPrinter = new TabPage("Printer Settings");
        tabPrinter.BackColor = AppTheme.BackgroundPanel;

        var layoutPrinter = new TableLayoutPanel { Dock = DockStyle.Top, Padding = new Padding(20), ColumnCount = 2, RowCount = 8, AutoSize = true, Height = 340 };
        layoutPrinter.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 180));
        layoutPrinter.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        _cmbPrintMode = new ComboBox { Width = 400, Font = new Font("Segoe UI", 11f), DropDownStyle = ComboBoxStyle.DropDownList };
        _cmbPrintMode.Items.AddRange(new[]
        {
            "1 - Two Printers (Primary & Secondary)",
            "2 - Single Printer Direct (Bypass Preview)",
            "3 - Single Printer (Show Preview)"
        });
        _cmbPrintMode.SelectedIndexChanged += (s, e) =>
        {
            bool showPrinters = _cmbPrintMode.SelectedIndex == 0 || _cmbPrintMode.SelectedIndex == 1;
            _cmbCashierPrinter.Enabled = showPrinters;
            _cmbKitchenPrinter.Enabled = showPrinters;
        };

        _cmbCashierPrinter = new ComboBox { Width = 400, Font = new Font("Segoe UI", 11f), DropDownStyle = ComboBoxStyle.DropDownList };
        _cmbKitchenPrinter = new ComboBox { Width = 400, Font = new Font("Segoe UI", 11f), DropDownStyle = ComboBoxStyle.DropDownList };
        _cmbLabelPrinter = new ComboBox { Width = 400, Font = new Font("Segoe UI", 11f), DropDownStyle = ComboBoxStyle.DropDownList };

        try
        {
            foreach (string printer in System.Drawing.Printing.PrinterSettings.InstalledPrinters)
            {
                _cmbCashierPrinter.Items.Add(printer);
                _cmbKitchenPrinter.Items.Add(printer);
                _cmbLabelPrinter.Items.Add(printer);
            }
        }
        catch { /* Ignore if printer spooler fails */ }

        _cmbReceiptCopies = new ComboBox { Width = 400, Font = new Font("Segoe UI", 11f), DropDownStyle = ComboBoxStyle.DropDownList };
        _cmbReceiptCopies.Items.AddRange(new object[]
        {
            "1 Copy (Customer Receipt Only) [Default]",
            "2 Copies (Customer Copy + Store / Merchant Copy)",
            "3 Copies"
        });
        _cmbReceiptCopies.SelectedIndex = 0;

        layoutPrinter.Controls.Add(new Label { Text = "Print Mode", ForeColor = AppTheme.TextPrimary, AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
        layoutPrinter.Controls.Add(_cmbPrintMode, 1, 0);
        layoutPrinter.Controls.Add(new Label { Text = "Primary Printer", ForeColor = AppTheme.TextPrimary, AutoSize = true, Anchor = AnchorStyles.Left }, 0, 1);
        layoutPrinter.Controls.Add(_cmbCashierPrinter, 1, 1);
        layoutPrinter.Controls.Add(new Label { Text = "Secondary Printer", ForeColor = AppTheme.TextPrimary, AutoSize = true, Anchor = AnchorStyles.Left }, 0, 2);
        layoutPrinter.Controls.Add(_cmbKitchenPrinter, 1, 2);
        layoutPrinter.Controls.Add(new Label { Text = "Receipt Copies", ForeColor = AppTheme.TextPrimary, AutoSize = true, Anchor = AnchorStyles.Left }, 0, 3);
        layoutPrinter.Controls.Add(_cmbReceiptCopies, 1, 3);

        // Label / Barcode Printer Controls
        layoutPrinter.Controls.Add(new Label { Text = "Barcode / Label Printer", ForeColor = AppTheme.TextPrimary, AutoSize = true, Anchor = AnchorStyles.Left }, 0, 4);
        layoutPrinter.Controls.Add(_cmbLabelPrinter, 1, 4);

        var pnlLabelDim = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, Margin = new Padding(0, 4, 0, 4) };
        _numLabelWidthMm = new NumericUpDown { Width = 75, Minimum = 20, Maximum = 150, Value = 50, Font = new Font("Segoe UI", 10.5f) };
        _numLabelHeightMm = new NumericUpDown { Width = 75, Minimum = 15, Maximum = 120, Value = 25, Font = new Font("Segoe UI", 10.5f) };
        pnlLabelDim.Controls.Add(new Label { Text = "Width (mm):", ForeColor = AppTheme.TextSecondary, AutoSize = true, Margin = new Padding(0, 6, 4, 0) });
        pnlLabelDim.Controls.Add(_numLabelWidthMm);
        pnlLabelDim.Controls.Add(new Label { Text = "Height (mm):", ForeColor = AppTheme.TextSecondary, AutoSize = true, Margin = new Padding(12, 6, 4, 0) });
        pnlLabelDim.Controls.Add(_numLabelHeightMm);
        layoutPrinter.Controls.Add(new Label { Text = "Sticker Size (mm)", ForeColor = AppTheme.TextPrimary, AutoSize = true, Anchor = AnchorStyles.Left }, 0, 5);
        layoutPrinter.Controls.Add(pnlLabelDim, 1, 5);

        _cmbLabelCodeType = new ComboBox { Width = 240, Font = new Font("Segoe UI", 10.5f), DropDownStyle = ComboBoxStyle.DropDownList };
        _cmbLabelCodeType.Items.AddRange(new object[] { "Barcode (Code 128)", "QR Code" });
        _cmbLabelCodeType.SelectedIndex = 0;
        layoutPrinter.Controls.Add(new Label { Text = "Default Label Type", ForeColor = AppTheme.TextPrimary, AutoSize = true, Anchor = AnchorStyles.Left }, 0, 6);
        layoutPrinter.Controls.Add(_cmbLabelCodeType, 1, 6);

        var pnlLabelFlags = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, Margin = new Padding(0, 4, 0, 4) };
        _chkLabelShowStore = new CheckBox { Text = "Show Store Name", Checked = true, AutoSize = true, ForeColor = AppTheme.TextPrimary, Margin = new Padding(0, 2, 16, 0) };
        _chkLabelShowPrice = new CheckBox { Text = "Show Selling Price", Checked = true, AutoSize = true, ForeColor = AppTheme.TextPrimary, Margin = new Padding(0, 2, 16, 0) };
        _chkLabelShowDiscountPrice = new CheckBox { Text = "Show Discount Price by Default (2x / Sale Price)", Checked = false, AutoSize = true, ForeColor = AppTheme.TextPrimary, Margin = new Padding(0, 2, 0, 0) };
        pnlLabelFlags.Controls.Add(_chkLabelShowStore);
        pnlLabelFlags.Controls.Add(_chkLabelShowPrice);
        pnlLabelFlags.Controls.Add(_chkLabelShowDiscountPrice);
        layoutPrinter.Controls.Add(new Label { Text = "Sticker Details", ForeColor = AppTheme.TextPrimary, AutoSize = true, Anchor = AnchorStyles.Left }, 0, 7);
        layoutPrinter.Controls.Add(pnlLabelFlags, 1, 7);

        var pnlGuide = new Panel { Dock = DockStyle.Fill, Padding = new Padding(20, 0, 20, 20) };
        var txtGuide = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            Font = new Font("Segoe UI", 10f),
            BackColor = AppTheme.BackgroundPanel,
            ForeColor = AppTheme.TextPrimary,
            BorderStyle = BorderStyle.None,
            Text = string.Join(Environment.NewLine,
                "📖 THERMAL RECEIPT PRINTER SETUP GUIDE",
                "──────────────────────────────────────────────────────────",
                "",
                "1. Connect Printer Hardware:",
                "   • Plug your thermal printer (EPSON TM-T88, Xprinter, POS-58, POS-80) via USB.",
                "   • Ensure power is switched ON and the paper roll is correctly inserted.",
                "",
                "2. Install Printer Drivers:",
                "   • Install the official Windows drivers provided by your printer manufacturer.",
                "   • Ensure your printer is recognized in Windows 'Printers & scanners'.",
                "",
                "3. Configure Paper Size in Windows:",
                "   • Go to Windows Settings > Bluetooth & Devices > Printers & scanners.",
                "   • Select your printer and click 'Printer properties'.",
                "   • Open 'Device Settings' or 'Advanced' and ensure paper size matches your roll (58mm or 80mm).",
                "",
                "4. Select Printer in POS Settings:",
                "   • Select your printer in the 'Primary Printer' dropdown above.",
                "   • Choose your preferred 'Print Mode' (Preview or Direct Silent Print).",
                "",
                "5. Complete Orders:",
                "   • Completing a sale will automatically print your customized receipt layout."
            )
        };
        pnlGuide.Controls.Add(txtGuide);

        tabPrinter.Controls.Add(pnlGuide);
        tabPrinter.Controls.Add(layoutPrinter);
        tabs.TabPages.Add(tabPrinter);

        // ==========================================
        // TAB 4: DATABASE & BACKUP
        // ==========================================
        var tabDb = new TabPage("Database & Security");
        tabDb.BackColor = AppTheme.BackgroundPanel;
        tabDb.AutoScroll = true;

        var pnlDbScroll = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            Padding = new Padding(24, 16, 24, 24),
            BackColor = AppTheme.BackgroundPanel
        };

        var layoutCards = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 4,
            Margin = new Padding(0)
        };
        layoutCards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

        // ----------------------------------------------------
        // Card 1: ⏰ Scheduled Daily Automatic Backup
        // ----------------------------------------------------
        var pnlScheduleCard = new Panel
        {
            Dock = DockStyle.Top,
            Height = 135,
            BackColor = AppTheme.BackgroundCard,
            Padding = new Padding(20, 16, 20, 16),
            Margin = new Padding(0, 0, 0, 16)
        };
        pnlScheduleCard.Paint += (s, e) =>
        {
            using var pen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, pnlScheduleCard.Width - 1, pnlScheduleCard.Height - 1);
        };

        var lblScheduleTitle = new Label
        {
            Text = "⏰ Scheduled Daily Automatic Backup",
            Font = new Font("Segoe UI", 12f, FontStyle.Bold),
            ForeColor = AppTheme.AccentPrimary,
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(18, 14)
        };
        pnlScheduleCard.Controls.Add(lblScheduleTitle);

        _chkAutoBackupScheduled = new CheckBox
        {
            Text = "Enable Automatic Daily Backup at scheduled time",
            Font = AppTheme.FontBodyBold,
            ForeColor = AppTheme.TextPrimary,
            AutoSize = true,
            Checked = true,
            Location = new Point(20, 48)
        };
        pnlScheduleCard.Controls.Add(_chkAutoBackupScheduled);

        var pnlTimeRow = new FlowLayoutPanel
        {
            Location = new Point(18, 80),
            Size = new Size(880, 42),
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = Color.Transparent
        };

        var lblTimePrompt = new Label
        {
            Text = "Daily Backup Time:",
            Font = AppTheme.FontBodyBold,
            ForeColor = AppTheme.TextSecondary,
            AutoSize = true,
            Margin = new Padding(2, 6, 12, 0),
            UseMnemonic = false
        };
        pnlTimeRow.Controls.Add(lblTimePrompt);

        _cmbAutoBackupTime = new ComboBox
        {
            Width = 220,
            Height = 32,
            Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
            DropDownStyle = ComboBoxStyle.DropDownList,
            Margin = new Padding(0, 2, 16, 0)
        };
        string[] standardTimes = new[]
        {
            "12:00 AM (Midnight)", "01:00 AM", "02:00 AM", "03:00 AM", "04:00 AM", "05:00 AM",
            "06:00 AM", "07:00 AM", "08:00 AM", "09:00 AM", "10:00 AM", "11:00 AM",
            "12:00 PM (Noon)", "01:00 PM", "02:00 PM", "03:00 PM", "04:00 PM",
            "05:00 PM (Default)", "06:00 PM", "07:00 PM", "08:00 PM", "09:00 PM",
            "10:00 PM", "11:00 PM"
        };
        _cmbAutoBackupTime.Items.AddRange(standardTimes);
        _cmbAutoBackupTime.SelectedIndex = 17; // 05:00 PM
        pnlTimeRow.Controls.Add(_cmbAutoBackupTime);

        var lblScheduleHint = new Label
        {
            Text = "💡 If POS is running at this time, backup triggers automatically in background.",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            AutoSize = true,
            Margin = new Padding(0, 8, 0, 0),
            UseMnemonic = false
        };
        pnlTimeRow.Controls.Add(lblScheduleHint);

        pnlScheduleCard.Controls.Add(pnlTimeRow);

        _chkAutoBackupScheduled.CheckedChanged += (s, e) =>
        {
            _cmbAutoBackupTime.Enabled = _chkAutoBackupScheduled.Checked;
            lblTimePrompt.Enabled = _chkAutoBackupScheduled.Checked;
            lblScheduleHint.Enabled = _chkAutoBackupScheduled.Checked;
        };

        // ----------------------------------------------------
        // Card 2: 🚀 System Startup Backup
        // ----------------------------------------------------
        var pnlStartupCard = new Panel
        {
            Dock = DockStyle.Top,
            Height = 100,
            BackColor = AppTheme.BackgroundCard,
            Padding = new Padding(20, 16, 20, 16),
            Margin = new Padding(0, 0, 0, 16)
        };
        pnlStartupCard.Paint += (s, e) =>
        {
            using var pen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, pnlStartupCard.Width - 1, pnlStartupCard.Height - 1);
        };

        var lblStartupTitle = new Label
        {
            Text = "🚀 System Startup Backup",
            Font = new Font("Segoe UI", 12f, FontStyle.Bold),
            ForeColor = AppTheme.AccentSuccess,
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(18, 14)
        };
        pnlStartupCard.Controls.Add(lblStartupTitle);

        _chkAutoBackupOnStartup = new CheckBox
        {
            Text = "Automatically perform backup whenever the POS system starts / turns on",
            Font = AppTheme.FontBodyBold,
            ForeColor = AppTheme.TextPrimary,
            AutoSize = true,
            Checked = true,
            Location = new Point(20, 48)
        };
        pnlStartupCard.Controls.Add(_chkAutoBackupOnStartup);

        // ----------------------------------------------------
        // Card 3: 📁 Storage Location & Retention Policy
        // ----------------------------------------------------
        var pnlStorageCard = new Panel
        {
            Dock = DockStyle.Top,
            Height = 165,
            BackColor = AppTheme.BackgroundCard,
            Padding = new Padding(20, 16, 20, 16),
            Margin = new Padding(0, 0, 0, 16)
        };
        pnlStorageCard.Paint += (s, e) =>
        {
            using var pen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, pnlStorageCard.Width - 1, pnlStorageCard.Height - 1);
        };

        var lblStorageTitle = new Label
        {
            Text = "📁 Backup Directory & Retention Policy",
            Font = new Font("Segoe UI", 12f, FontStyle.Bold),
            ForeColor = AppTheme.AccentHover,
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(18, 14)
        };
        pnlStorageCard.Controls.Add(lblStorageTitle);

        var lblAutoBackup = new Label
        {
            Text = "Custom Backup Directory (e.g., Google Drive, OneDrive sync folder, or external USB drive):",
            Font = AppTheme.FontBody,
            ForeColor = AppTheme.TextSecondary,
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(20, 44)
        };
        pnlStorageCard.Controls.Add(lblAutoBackup);

        var pnlDirRow = new FlowLayoutPanel
        {
            Location = new Point(18, 70),
            Size = new Size(880, 42),
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = Color.Transparent
        };

        _txtAutoBackupDir = new TextBox
        {
            Width = 520,
            Height = 32,
            Font = new Font("Segoe UI", 10.5f),
            ReadOnly = true,
            BackColor = AppTheme.BackgroundPanel,
            ForeColor = AppTheme.TextPrimary,
            Margin = new Padding(2, 2, 10, 0)
        };
        pnlDirRow.Controls.Add(_txtAutoBackupDir);

        var btnBrowseAutoBackup = new Button
        {
            Text = "📂 Browse...",
            Width = 130,
            Height = 32,
            Font = AppTheme.FontBodyBold,
            Margin = new Padding(0, 0, 10, 0)
        };
        AppTheme.StyleSecondaryButton(btnBrowseAutoBackup);
        btnBrowseAutoBackup.Click += (s, e) =>
        {
            using var fbd = new FolderBrowserDialog { Description = "Select Automatic Backup Directory" };
            if (fbd.ShowDialog() == DialogResult.OK)
            {
                _txtAutoBackupDir.Text = fbd.SelectedPath;
                RefreshLastBackupTime();
            }
        };
        pnlDirRow.Controls.Add(btnBrowseAutoBackup);

        var btnClearAutoBackup = new Button
        {
            Text = "🔄 Reset Default",
            Width = 140,
            Height = 32,
            Font = AppTheme.FontBodyBold,
            Margin = new Padding(0)
        };
        AppTheme.StyleSecondaryButton(btnClearAutoBackup);
        btnClearAutoBackup.Click += (s, e) =>
        {
            _txtAutoBackupDir.Text = "";
            RefreshLastBackupTime();
        };
        pnlDirRow.Controls.Add(btnClearAutoBackup);

        pnlStorageCard.Controls.Add(pnlDirRow);

        var pnlRetentionRow = new FlowLayoutPanel
        {
            Location = new Point(18, 118),
            Size = new Size(880, 35),
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = Color.Transparent
        };

        var lblRetention = new Label
        {
            Text = "Keep daily backups for:",
            Font = AppTheme.FontBody,
            ForeColor = AppTheme.TextSecondary,
            AutoSize = true,
            Margin = new Padding(2, 4, 8, 0),
            UseMnemonic = false
        };
        pnlRetentionRow.Controls.Add(lblRetention);

        _numRetentionDays = new NumericUpDown
        {
            Minimum = 1,
            Maximum = 365,
            Value = 7,
            Width = 70,
            Font = AppTheme.FontBodyBold,
            Margin = new Padding(0, 2, 8, 0)
        };
        pnlRetentionRow.Controls.Add(_numRetentionDays);

        var lblDaysUnit = new Label
        {
            Text = "days",
            Font = AppTheme.FontBody,
            ForeColor = AppTheme.TextSecondary,
            AutoSize = true,
            Margin = new Padding(0, 4, 12, 0),
            UseMnemonic = false
        };
        pnlRetentionRow.Controls.Add(lblDaysUnit);

        var lblRetentionHint = new Label
        {
            Text = "(Backups older than this retention period will be automatically deleted)",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            AutoSize = true,
            Margin = new Padding(0, 5, 0, 0),
            UseMnemonic = false
        };
        pnlRetentionRow.Controls.Add(lblRetentionHint);

        pnlStorageCard.Controls.Add(pnlRetentionRow);

        // ----------------------------------------------------
        // Card 4: 💾 Manual Actions & Database Restore
        // ----------------------------------------------------
        var pnlActionCard = new Panel
        {
            Dock = DockStyle.Top,
            Height = 160,
            BackColor = AppTheme.BackgroundCard,
            Padding = new Padding(20, 16, 20, 16),
            Margin = new Padding(0, 0, 0, 16)
        };
        pnlActionCard.Paint += (s, e) =>
        {
            using var pen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, pnlActionCard.Width - 1, pnlActionCard.Height - 1);
        };

        var lblActionTitle = new Label
        {
            Text = "💾 Manual Backup & Database Restore",
            Font = new Font("Segoe UI", 12f, FontStyle.Bold),
            ForeColor = AppTheme.AccentWarning,
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(18, 14)
        };
        pnlActionCard.Controls.Add(lblActionTitle);

        var pnlButtonsRow = new FlowLayoutPanel
        {
            Location = new Point(18, 48),
            Size = new Size(880, 48),
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = Color.Transparent
        };

        var btnBackup = new Button
        {
            Text = "💾 Manual Backup Now",
            Width = 200,
            Height = 40,
            Font = AppTheme.FontBodyBold,
            Margin = new Padding(2, 0, 14, 0)
        };
        AppTheme.StyleSecondaryButton(btnBackup);
        btnBackup.Click += BtnBackup_Click;
        pnlButtonsRow.Controls.Add(btnBackup);

        var btnRestore = new Button
        {
            Text = "⚠️ Restore Database",
            Width = 200,
            Height = 40,
            Font = AppTheme.FontBodyBold,
            Margin = new Padding(0, 0, 14, 0)
        };
        AppTheme.StyleDangerButton(btnRestore);
        btnRestore.Click += BtnRestore_Click;
        pnlButtonsRow.Controls.Add(btnRestore);

        var btnOpenFolder = new Button
        {
            Text = "📂 Open Backups Folder",
            Width = 220,
            Height = 40,
            Font = AppTheme.FontBodyBold,
            Margin = new Padding(0, 0, 14, 0)
        };
        AppTheme.StyleSecondaryButton(btnOpenFolder);
        btnOpenFolder.Click += (s, e) =>
        {
            try
            {
                var dir = !string.IsNullOrWhiteSpace(_txtAutoBackupDir.Text) && Directory.Exists(_txtAutoBackupDir.Text)
                    ? _txtAutoBackupDir.Text
                    : POSBilling.Common.Helpers.AppPathHelper.GetDefaultBackupDirectory();
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = dir,
                    UseShellExecute = true,
                    Verb = "open"
                });
            }
            catch (Exception ex)
            {
                UIHelper.ShowError($"Could not open folder: {ex.Message}");
            }
        };
        pnlButtonsRow.Controls.Add(btnOpenFolder);

        var btnRepairMargins = new Button
        {
            Text = "🛠️ Recalibrate & Fix Margins",
            Width = 240,
            Height = 40,
            Font = AppTheme.FontBodyBold,
            Margin = new Padding(0)
        };
        AppTheme.StylePrimaryButton(btnRepairMargins);
        btnRepairMargins.Click += async (s, e) =>
        {
            var confirm = MessageBox.Show(
                "This will inspect all historical sales, verify purchase costs against product catalogs and measurement multipliers, and heal any corrupted margin calculations.\n\nDo you want to proceed?",
                "Recalibrate Profit Margins",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (confirm != DialogResult.Yes) return;

            try
            {
                using var scope = _serviceProvider.CreateScope();
                var repairService = scope.ServiceProvider.GetRequiredService<POSBilling.Business.Interfaces.IDatabaseRepairService>();
                var report = await repairService.RepairHistoricalCorruptedCostsAsync(forceRecalculateAll: false);

                if (report.Success)
                {
                    MessageBox.Show(
                        $"Profit Margin Diagnostics & Repair Complete!\n\n• Items Scanned: {report.TotalItemsScanned:N0}\n• Corrupted Costs Repaired: {report.RepairedCount:N0}\n• Total Cost Corrected: PKR {report.TotalCostDifferenceRepaired:N2}\n\nYour dashboard and profit reports are now fully synchronized.",
                        "Margin Integrity Restored",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                }
                else
                {
                    UIHelper.ShowError($"Diagnostic failed: {report.Message}");
                }
            }
            catch (Exception ex)
            {
                UIHelper.ShowError($"Margin repair failed: {ex.Message}");
            }
        };
        pnlButtonsRow.Controls.Add(btnRepairMargins);

        pnlActionCard.Controls.Add(pnlButtonsRow);

        // Status Panel Container
        var pnlStatus = new Panel
        {
            Location = new Point(20, 104),
            Size = new Size(840, 36),
            BackColor = AppTheme.BackgroundPanel,
            Padding = new Padding(12, 6, 12, 6)
        };
        pnlStatus.Paint += (s, e) =>
        {
            using var pen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, pnlStatus.Width - 1, pnlStatus.Height - 1);
        };

        _lblLastBackup = new Label
        {
            Text = "Last Backup Taken: Checking...",
            Font = new Font("Segoe UI", 9.5f, FontStyle.Italic),
            ForeColor = AppTheme.TextSecondary,
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(10, 8)
        };
        pnlStatus.Controls.Add(_lblLastBackup);
        pnlActionCard.Controls.Add(pnlStatus);

        layoutCards.Controls.Add(pnlScheduleCard, 0, 0);
        layoutCards.Controls.Add(pnlStartupCard, 0, 1);
        layoutCards.Controls.Add(pnlStorageCard, 0, 2);
        layoutCards.Controls.Add(pnlActionCard, 0, 3);

        pnlDbScroll.Controls.Add(layoutCards);
        tabDb.Controls.Add(pnlDbScroll);
        tabs.TabPages.Add(tabDb);


        // ==========================================
        // TAB 5: ADMIN SECURITY
        // ==========================================
        var tabSecurity = new TabPage("Admin Security");
        tabSecurity.BackColor = AppTheme.BackgroundPanel;

        var lblSecInfo = new Label
        {
            Text = "Configure Password Recovery options. These are used if you forget your password.",
            Font = new Font("Segoe UI", 11f),
            ForeColor = AppTheme.TextPrimary,
            AutoSize = true,
            MaximumSize = new Size(880, 0),
            Location = new Point(20, 20)
        };
        tabSecurity.Controls.Add(lblSecInfo);

        string[] questions = new[]
        {
            "What city were you born in?",
            "What is your mother's maiden name?",
            "What was the name of your first pet?",
            "What was the name of your first school?",
            "What is your favorite childhood friend's name?"
        };

        _cmbQ1 = new ComboBox { Width = 380, Location = new Point(20, 85), Font = new Font("Segoe UI", 11f), DropDownStyle = ComboBoxStyle.DropDownList };
        _cmbQ1.Items.AddRange(questions);
        _txtA1 = new TextBox { Width = 380, Location = new Point(440, 85), Font = new Font("Segoe UI", 11f) };

        _cmbQ2 = new ComboBox { Width = 380, Location = new Point(20, 165), Font = new Font("Segoe UI", 11f), DropDownStyle = ComboBoxStyle.DropDownList };
        _cmbQ2.Items.AddRange(questions);
        _txtA2 = new TextBox { Width = 380, Location = new Point(440, 165), Font = new Font("Segoe UI", 11f) };

        _cmbQ3 = new ComboBox { Width = 380, Location = new Point(20, 245), Font = new Font("Segoe UI", 11f), DropDownStyle = ComboBoxStyle.DropDownList };
        _cmbQ3.Items.AddRange(questions);
        _txtA3 = new TextBox { Width = 380, Location = new Point(440, 245), Font = new Font("Segoe UI", 11f) };

        tabSecurity.Controls.Add(new Label { Text = "Question 1:", Location = new Point(20, 60), ForeColor = AppTheme.TextPrimary, AutoSize = true, Font = new Font("Segoe UI", 10f) });
        tabSecurity.Controls.Add(_cmbQ1);
        tabSecurity.Controls.Add(new Label { Text = "Answer (Leave empty to keep existing):", Location = new Point(440, 60), ForeColor = AppTheme.TextPrimary, AutoSize = true, Font = new Font("Segoe UI", 10f) });
        tabSecurity.Controls.Add(_txtA1);

        tabSecurity.Controls.Add(new Label { Text = "Question 2:", Location = new Point(20, 140), ForeColor = AppTheme.TextPrimary, AutoSize = true, Font = new Font("Segoe UI", 10f) });
        tabSecurity.Controls.Add(_cmbQ2);
        tabSecurity.Controls.Add(new Label { Text = "Answer (Leave empty to keep existing):", Location = new Point(440, 140), ForeColor = AppTheme.TextPrimary, AutoSize = true, Font = new Font("Segoe UI", 10f) });
        tabSecurity.Controls.Add(_txtA2);

        tabSecurity.Controls.Add(new Label { Text = "Question 3:", Location = new Point(20, 220), ForeColor = AppTheme.TextPrimary, AutoSize = true, Font = new Font("Segoe UI", 10f) });
        tabSecurity.Controls.Add(_cmbQ3);
        tabSecurity.Controls.Add(new Label { Text = "Answer (Leave empty to keep existing):", Location = new Point(440, 220), ForeColor = AppTheme.TextPrimary, AutoSize = true, Font = new Font("Segoe UI", 10f) });
        tabSecurity.Controls.Add(_txtA3);

        var lblMasterKey = new Label { Text = "Master Recovery Key (Type your own or click Generate):", Location = new Point(20, 310), ForeColor = AppTheme.TextPrimary, AutoSize = true, Font = new Font("Segoe UI", 10f) };
        tabSecurity.Controls.Add(lblMasterKey);

        _txtMasterKey = new TextBox { Width = 380, Location = new Point(20, 335), Font = new Font("Consolas", 14f, FontStyle.Bold), ReadOnly = false, TextAlign = HorizontalAlignment.Center };
        tabSecurity.Controls.Add(_txtMasterKey);

        var btnGenerateKey = new Button { Text = "Generate Random Key", Width = 200, Height = 34, Location = new Point(440, 334) };
        AppTheme.StyleDangerButton(btnGenerateKey);
        btnGenerateKey.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
        btnGenerateKey.Click += (s, e) =>
        {
            var confirm = MessageBox.Show("Generating a new key will invalidate any old key. Continue?", "Warning", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (confirm == DialogResult.Yes)
            {
                _txtMasterKey.Text = "posbilling-" + Guid.NewGuid().ToString().Substring(0, 8).ToUpper() + "-" + Guid.NewGuid().ToString().Substring(0, 4).ToUpper();
            }
        };
        tabSecurity.Controls.Add(btnGenerateKey);

        tabs.TabPages.Add(tabSecurity);

        // ==========================================
        // TAB 6: DATA MANAGEMENT
        // ==========================================
        var tabData = new TabPage("Data Management");
        tabData.BackColor = AppTheme.BackgroundPanel;

        var lblDataInfo = new Label
        {
            Text = "DANGER ZONE: Wiping sales will permanently delete revenue data and receipt history.",
            Font = new Font("Segoe UI", 11f, FontStyle.Bold),
            ForeColor = AppTheme.AccentDanger,
            AutoSize = true,
            MaximumSize = new Size(880, 0),
            Location = new Point(20, 20)
        };
        tabData.Controls.Add(lblDataInfo);

        var btnResetToday = new Button { Text = "Reset Today's Sales", Width = 200, Height = 45, Location = new Point(20, 85) };
        AppTheme.StyleDangerButton(btnResetToday);
        btnResetToday.Click += BtnResetToday_Click;
        tabData.Controls.Add(btnResetToday);

        var btnResetMonth = new Button { Text = "Reset This Month's Sales", Width = 220, Height = 45, Location = new Point(240, 85) };
        AppTheme.StyleDangerButton(btnResetMonth);
        btnResetMonth.Click += BtnResetMonth_Click;
        tabData.Controls.Add(btnResetMonth);

        var btnFactoryReset = new Button { Text = "Factory Reset (Wipe All Data)", Width = 250, Height = 45, Location = new Point(480, 85) };
        AppTheme.StyleDangerButton(btnFactoryReset);
        btnFactoryReset.Click += BtnFactoryReset_Click;
        tabData.Controls.Add(btnFactoryReset);

        tabs.TabPages.Add(tabData);
    }

    private void UpdateFontSizeHints(bool is58mm, bool applyValues = false)
    {
        if (_lblHeaderSize == null) return;

        if (is58mm)
        {
            _lblHeaderSize.Text = "Header (Def: 11)";
            _lblBodySize.Text = "Body (Def: 7.5)";
            _lblTotalSize.Text = "Total (Def: 9.5)";
            _lblFooterSize.Text = "Footer (Def: 7.5)";

            if (applyValues)
            {
                _cmbHeaderFontSize.SelectedItem = "11";
                _cmbBodyFontSize.SelectedItem = "7.5";
                _cmbTotalFontSize.SelectedItem = "9.5";
                _cmbFooterFontSize.SelectedItem = "7.5";
            }
        }
        else
        {
            _lblHeaderSize.Text = "Header (Def: 14)";
            _lblBodySize.Text = "Body (Def: 9)";
            _lblTotalSize.Text = "Total (Def: 12)";
            _lblFooterSize.Text = "Footer (Def: 8.5)";

            if (applyValues)
            {
                _cmbHeaderFontSize.SelectedItem = "14";
                _cmbBodyFontSize.SelectedItem = "9";
                _cmbTotalFontSize.SelectedItem = "12";
                _cmbFooterFontSize.SelectedItem = "8.5";
            }
        }
    }

    private void CenterReceiptPreview()
    {
        if (_picReceiptPreview != null && _previewScrollPanel != null && _picReceiptPreview.Image != null)
        {
            int leftMargin = Math.Max(10, (_previewScrollPanel.ClientSize.Width - _picReceiptPreview.Width) / 2);
            _picReceiptPreview.Location = new Point(leftMargin, 10);
        }
    }

    private CheckBox CreateReceiptCheckBox(string text)
    {
        var chk = new CheckBox
        {
            Text = text,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Regular),
            ForeColor = AppTheme.TextPrimary,
            AutoSize = false,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            CheckAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(4, 0, 0, 0),
            Checked = true,
            Cursor = Cursors.Hand
        };
        chk.CheckedChanged += (s, e) => UpdateLiveReceiptPreview();
        return chk;
    }

    private void Apply58mmPreset()
    {
        var preset = ReceiptCustomizationDto.Get58mmDefault();
        ApplyReceiptConfigToUI(preset);
        UpdateLiveReceiptPreview();
    }

    private void Apply80mmPreset()
    {
        var preset = ReceiptCustomizationDto.Get80mmDefault();
        ApplyReceiptConfigToUI(preset);
        UpdateLiveReceiptPreview();
    }

    private ReceiptCustomizationDto GetCurrentReceiptConfigFromUI()
    {
        float.TryParse(_cmbHeaderFontSize.SelectedItem?.ToString(), out float hfs);
        float.TryParse(_cmbBodyFontSize.SelectedItem?.ToString(), out float bfs);
        float.TryParse(_cmbTotalFontSize.SelectedItem?.ToString(), out float tfs);
        float.TryParse(_cmbFooterFontSize.SelectedItem?.ToString(), out float ffs);

        int leftMargin = _rbPaper58.Checked ? 2 : 4;
        if (_cmbLeftMargin.SelectedItem != null)
        {
            string lmStr = _cmbLeftMargin.SelectedItem.ToString()!;
            int.TryParse(lmStr.Split(' ')[0], out leftMargin);
        }

        int printableWidth = 0;
        if (_cmbPrintableWidth.SelectedIndex > 0 && _cmbPrintableWidth.SelectedItem != null)
        {
            string pwStr = _cmbPrintableWidth.SelectedItem.ToString()!;
            int.TryParse(pwStr.Split(' ')[0], out printableWidth);
        }

        int sectionSpacing = 4;
        if (_cmbSectionSpacing.SelectedItem != null)
        {
            string ssStr = _cmbSectionSpacing.SelectedItem.ToString()!;
            int.TryParse(ssStr.Split(' ')[0], out sectionSpacing);
        }

        return new ReceiptCustomizationDto
        {
            PaperSize = _rbPaper58.Checked ? "58mm" : "80mm",
            FontFamily = _cmbFontFamily.SelectedItem?.ToString() ?? "Courier New",
            HeaderFontSize = hfs > 0 ? hfs : (_rbPaper58.Checked ? 11f : 14f),
            BodyFontSize = bfs > 0 ? bfs : (_rbPaper58.Checked ? 7.5f : 9f),
            TotalFontSize = tfs > 0 ? tfs : (_rbPaper58.Checked ? 9.5f : 12f),
            FooterFontSize = ffs > 0 ? ffs : (_rbPaper58.Checked ? 7.5f : 8.5f),
            LeftMargin = leftMargin,
            PrintableWidth = printableWidth,
            SectionSpacing = sectionSpacing,
            ShowLogo = _chkShowLogo.Checked,
            ShowStoreName = _chkShowStoreName.Checked,
            ShowAddress = _chkShowAddress.Checked,
            ShowPhone = _chkShowPhone.Checked,
            ShowTaxNumber = _chkShowTaxNumber.Checked,
            ShowHeaderNote = _chkShowHeaderNote.Checked,
            ShowInvoiceNumber = _chkShowInvoiceNumber.Checked,
            ShowDateTime = _chkShowDateTime.Checked,
            ShowSalesman = _chkShowSalesman.Checked,
            ShowCustomer = _chkShowCustomer.Checked,
            ShowPaymentMethod = _chkShowPaymentMethod.Checked,
            ShowTaxSummary = _chkShowTaxSummary.Checked,
            ShowChangeReturn = _chkShowChangeReturn.Checked,
            ShowProductVariants = _chkShowProductVariants.Checked,
            ShowBarcode = _chkShowBarcode.Checked,
            ShowReturnPolicy = _chkShowReturnPolicy.Checked,
            ShowFooterNote = _chkShowFooterNote.Checked,
            HeaderNote = _txtReceiptHeader.Text.Trim(),
            FooterNote = _txtReceiptFooter.Text.Trim(),
            ReturnPolicy = _txtReturnPolicy.Text.Trim(),
            AutoCutPaper = _chkAutoCutPaper.Checked,
            OpenCashDrawer = _chkOpenCashDrawer.Checked
        };
    }

    private void ApplyReceiptConfigToUI(ReceiptCustomizationDto dto)
    {
        _isLoading = true;
        try
        {
            bool is58 = dto.PaperSize == "58mm";
            if (is58) _rbPaper58.Checked = true;
            else _rbPaper80.Checked = true;

            UpdateFontSizeHints(is58, applyValues: false);

            if (_cmbFontFamily.Items.Contains(dto.FontFamily)) _cmbFontFamily.SelectedItem = dto.FontFamily;

            _cmbHeaderFontSize.SelectedItem = dto.HeaderFontSize.ToString();
            if (_cmbHeaderFontSize.SelectedIndex == -1) _cmbHeaderFontSize.SelectedIndex = is58 ? 1 : 5;

            _cmbBodyFontSize.SelectedItem = dto.BodyFontSize.ToString();
            if (_cmbBodyFontSize.SelectedIndex == -1) _cmbBodyFontSize.SelectedIndex = is58 ? 1 : 4;

            _cmbTotalFontSize.SelectedItem = dto.TotalFontSize.ToString();
            if (_cmbTotalFontSize.SelectedIndex == -1) _cmbTotalFontSize.SelectedIndex = is58 ? 1 : 4;

            _cmbFooterFontSize.SelectedItem = dto.FooterFontSize.ToString();
            if (_cmbFooterFontSize.SelectedIndex == -1) _cmbFooterFontSize.SelectedIndex = is58 ? 1 : 3;

            // Margins & Printable Width
            for (int i = 0; i < _cmbLeftMargin.Items.Count; i++)
            {
                var itemText = _cmbLeftMargin.Items[i]?.ToString() ?? "";
                if (itemText.StartsWith($"{dto.LeftMargin} "))
                {
                    _cmbLeftMargin.SelectedIndex = i;
                    break;
                }
            }
            if (_cmbLeftMargin.SelectedIndex == -1) _cmbLeftMargin.SelectedIndex = is58 ? 1 : 2;

            if (dto.PrintableWidth == 0)
            {
                _cmbPrintableWidth.SelectedIndex = 0;
            }
            else
            {
                for (int i = 0; i < _cmbPrintableWidth.Items.Count; i++)
                {
                    var itemText = _cmbPrintableWidth.Items[i]?.ToString() ?? "";
                    if (itemText.StartsWith($"{dto.PrintableWidth} "))
                    {
                        _cmbPrintableWidth.SelectedIndex = i;
                        break;
                    }
                }
                if (_cmbPrintableWidth.SelectedIndex == -1) _cmbPrintableWidth.SelectedIndex = 0;
            }

            // Section Spacing
            for (int i = 0; i < _cmbSectionSpacing.Items.Count; i++)
            {
                var itemText = _cmbSectionSpacing.Items[i]?.ToString() ?? "";
                if (itemText.StartsWith($"{dto.SectionSpacing} "))
                {
                    _cmbSectionSpacing.SelectedIndex = i;
                    break;
                }
            }
            if (_cmbSectionSpacing.SelectedIndex == -1) _cmbSectionSpacing.SelectedIndex = 1;

            _chkShowLogo.Checked = dto.ShowLogo;
            _chkShowStoreName.Checked = dto.ShowStoreName;
            _chkShowAddress.Checked = dto.ShowAddress;
            _chkShowPhone.Checked = dto.ShowPhone;
            _chkShowTaxNumber.Checked = dto.ShowTaxNumber;
            _chkShowHeaderNote.Checked = dto.ShowHeaderNote;
            _chkShowInvoiceNumber.Checked = dto.ShowInvoiceNumber;
            _chkShowDateTime.Checked = dto.ShowDateTime;
            _chkShowSalesman.Checked = dto.ShowSalesman;
            _chkShowCustomer.Checked = dto.ShowCustomer;
            _chkShowPaymentMethod.Checked = dto.ShowPaymentMethod;
            _chkShowTaxSummary.Checked = dto.ShowTaxSummary;
            _chkShowChangeReturn.Checked = dto.ShowChangeReturn;
            _chkShowProductVariants.Checked = dto.ShowProductVariants;
            _chkShowBarcode.Checked = dto.ShowBarcode;
            _chkShowReturnPolicy.Checked = dto.ShowReturnPolicy;
            _chkShowFooterNote.Checked = dto.ShowFooterNote;

            _txtReceiptHeader.Text = dto.HeaderNote;
            _txtReceiptFooter.Text = dto.FooterNote;
            _txtReturnPolicy.Text = dto.ReturnPolicy;

            _chkAutoCutPaper.Checked = dto.AutoCutPaper;
            _chkOpenCashDrawer.Checked = dto.OpenCashDrawer;
        }
        finally
        {
            _isLoading = false;
        }
    }

    private SaleDto GetSampleSaleForPreview()
    {
        return new SaleDto(
            Id: 1,
            InvoiceNumber: "INV-2026-0831",
            CustomerId: null,
            CustomerName: "Walk-in Customer",
            CustomerPhone: "0300-1234567",
            SalesmanId: null,
            SalesmanName: "Ali Khan",
            SaleDate: DateTime.Now,
            SubTotal: 2500m,
            DiscountAmount: 100m,
            TaxPercent: 0m,
            TaxAmount: 0m,
            TotalAmount: 2400m,
            PaidAmount: 3000m,
            ChangeAmount: 600m,
            PaymentMethod: PaymentMethod.Cash,
            OrderType: OrderType.WalkIn,
            Status: SaleStatus.Completed,
            HasReceipt: true,
            Items: new List<SaleItemDto>
            {
                new SaleItemDto(1, 1, "Cricket Bat", 1, 1800m, 0m, 1800m, null, null, ProductVariantId: 10, SelectedSize: "Senior", SelectedColor: "Wood"),
                new SaleItemDto(2, 2, "Cricket Leather Ball", 2, 350m, 0m, 700m, null, null)
            }
        );
    }

    private void UpdateLiveReceiptPreview()
    {
        if (_isLoading) return;
        try
        {
            var config = GetCurrentReceiptConfigFromUI();
            var sampleSale = GetSampleSaleForPreview();
            var bmp = ReceiptPrinter.GeneratePreview(
                sampleSale,
                _txtBusinessName.Text.Trim(),
                _txtBusinessPhone.Text.Trim(),
                _txtBusinessAddress.Text.Trim(),
                _txtCurrency.Text.Trim(),
                config,
                _currentLogoBase64 ?? ""
            );

            var old = _picReceiptPreview.Image;
            _picReceiptPreview.Image = bmp;
            _picReceiptPreview.Size = bmp.Size;
            old?.Dispose();
            CenterReceiptPreview();
        }
        catch { /* Ignore during UI initialization */ }
    }

    public async Task LoadSettingsAsync()
    {
        if (_isLoading) return;
        _isLoading = true;

        try
        {
            var settings = (await _settingService.GetAllAsync()).ToDictionary(s => s.Key, s => (string?)s.Value);

            void Populate()
            {
                _txtBusinessName.Text = settings.GetValueOrDefault("BusinessName", "Walk & Wear Mall");
                _txtBusinessPhone.Text = settings.GetValueOrDefault("BusinessPhone", "");
                _txtBusinessAddress.Text = settings.GetValueOrDefault("BusinessAddress", "");
                _txtCurrency.Text = settings.GetValueOrDefault("Currency", "PKR");
                _txtTaxPercent.Text = settings.GetValueOrDefault("TaxPercent", "0");
                _chkDefaultCustomerMode.Checked = !bool.TryParse(settings.GetValueOrDefault("DefaultCustomerMode", "true"), out bool dcm) || dcm;

                var aiProvider = settings.GetValueOrDefault(POSBilling.Business.Services.AiBillScannerService.KeyProvider, "OpenRouter") ?? "OpenRouter";
                _cmbAiBillProvider.SelectedIndex = aiProvider.Equals("Gemini", StringComparison.OrdinalIgnoreCase)
                    ? 1
                    : (aiProvider.Equals("Offline", StringComparison.OrdinalIgnoreCase) ? 2 : 0);
                _txtAiBillApiKey.Text = settings.GetValueOrDefault(POSBilling.Business.Services.AiBillScannerService.KeyApiKey, "");
                _txtAiBillModel.Text = settings.GetValueOrDefault(POSBilling.Business.Services.AiBillScannerService.KeyModel, "auto");
                if (int.TryParse(settings.GetValueOrDefault(POSBilling.Business.Services.AiBillScannerService.KeyDailyLimit, "50"), out int aiLim))
                    _numAiBillDailyLimit.Value = Math.Clamp(aiLim, 0, 10000);
                if (int.TryParse(settings.GetValueOrDefault(POSBilling.Business.Services.AiBillScannerService.KeyCooldownSeconds, "5"), out int aiCd))
                    _numAiBillCooldown.Value = Math.Clamp(aiCd, 0, 120);
                _txtAutoBackupDir.Text = settings.GetValueOrDefault("AutoBackupDirectory", "");
                _chkAutoBackupScheduled.Checked = settings.GetValueOrDefault("AutoBackupScheduled", "true") != "false";
                var timeStr = settings.GetValueOrDefault("AutoBackupTime", "17:00");
                if (AutoBackupScheduler.TryParseScheduledTime(timeStr, out var ts) && ts.Hours >= 0 && ts.Hours < _cmbAutoBackupTime.Items.Count)
                {
                    _cmbAutoBackupTime.SelectedIndex = ts.Hours;
                }
                else
                {
                    _cmbAutoBackupTime.SelectedIndex = 17; // 05:00 PM default
                }

                _chkAutoBackupOnStartup.Checked = settings.GetValueOrDefault("AutoBackupOnStartup", "true") != "false";
                if (int.TryParse(settings.GetValueOrDefault("AutoBackupRetentionDays", "7"), out int rDays) && rDays >= 1 && rDays <= 365)
                    _numRetentionDays.Value = rDays;
                else
                    _numRetentionDays.Value = 7;

                // Load Receipt Customization Settings
                var receiptConfig = ReceiptCustomizationDto.FromDictionary(settings);
                ApplyReceiptConfigToUI(receiptConfig);

                if (int.TryParse(settings.GetValueOrDefault("PrintMode", "3"), out int modeIndex) && modeIndex >= 1 && modeIndex <= 3)
                {
                    _cmbPrintMode.SelectedIndex = modeIndex - 1;
                }
                else
                {
                    _cmbPrintMode.SelectedIndex = 2;
                }

                var cPrinter = settings.GetValueOrDefault("CashierPrinter", "");
                if (!string.IsNullOrEmpty(cPrinter) && _cmbCashierPrinter.Items.Contains(cPrinter))
                    _cmbCashierPrinter.SelectedItem = cPrinter;

                var kPrinter = settings.GetValueOrDefault("KitchenPrinter", "");
                if (!string.IsNullOrEmpty(kPrinter) && _cmbKitchenPrinter.Items.Contains(kPrinter))
                    _cmbKitchenPrinter.SelectedItem = kPrinter;

                var labelPrinter = settings.GetValueOrDefault("LabelPrinterName", "");
                if (!string.IsNullOrEmpty(labelPrinter) && _cmbLabelPrinter.Items.Contains(labelPrinter))
                    _cmbLabelPrinter.SelectedItem = labelPrinter;

                if (int.TryParse(settings.GetValueOrDefault("LabelWidthMm", "50"), out int lw))
                    _numLabelWidthMm.Value = Math.Clamp(lw, 20, 150);
                if (int.TryParse(settings.GetValueOrDefault("LabelHeightMm", "25"), out int lh))
                    _numLabelHeightMm.Value = Math.Clamp(lh, 15, 120);

                var labelCodeType = settings.GetValueOrDefault("LabelDefaultCodeType", "Barcode128");
                _cmbLabelCodeType.SelectedIndex = string.Equals(labelCodeType, "QrCode", StringComparison.OrdinalIgnoreCase) ? 1 : 0;

                _chkLabelShowStore.Checked = !bool.TryParse(settings.GetValueOrDefault("LabelShowStoreName", "true"), out bool lss) || lss;
                _chkLabelShowPrice.Checked = !bool.TryParse(settings.GetValueOrDefault("LabelShowPrice", "true"), out bool lsp) || lsp;
                _chkLabelShowDiscountPrice.Checked = bool.TryParse(settings.GetValueOrDefault("LabelShowDiscountedPrice", "false"), out bool lsd) && lsd;

                if (int.TryParse(settings.GetValueOrDefault("ReceiptCopies", "1"), out int copiesVal) && copiesVal >= 1 && copiesVal <= 3)
                {
                    _cmbReceiptCopies.SelectedIndex = copiesVal - 1;
                }
                else
                {
                    _cmbReceiptCopies.SelectedIndex = 0;
                }

                if (settings.TryGetValue("AdminRecoveryQ1", out string? q1) && !string.IsNullOrEmpty(q1)) _cmbQ1.SelectedItem = q1;
                if (settings.TryGetValue("AdminRecoveryQ2", out string? q2) && !string.IsNullOrEmpty(q2)) _cmbQ2.SelectedItem = q2;
                if (settings.TryGetValue("AdminRecoveryQ3", out string? q3) && !string.IsNullOrEmpty(q3)) _cmbQ3.SelectedItem = q3;

                if (settings.TryGetValue("BusinessLogo", out string? logoBase64) && !string.IsNullOrEmpty(logoBase64))
                {
                    try
                    {
                        var bytes = Convert.FromBase64String(logoBase64);
                        using var ms = new MemoryStream(bytes);
                        _picLogo.Image = Image.FromStream(ms);
                        _currentLogoBase64 = logoBase64;
                    }
                    catch { }
                }
                else
                {
                    _picLogo.Image = null;
                    _currentLogoBase64 = null;
                }

                RefreshLastBackupTime();
            }

            if (this.InvokeRequired) this.Invoke(new Action(Populate));
            else Populate();
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Failed to load settings: {ex.Message}");
        }
        finally
        {
            _isLoading = false;
            UpdateLiveReceiptPreview();
        }
    }

    private void RefreshLastBackupTime()
    {
        try
        {
            var dir = !string.IsNullOrWhiteSpace(_txtAutoBackupDir.Text) && Directory.Exists(_txtAutoBackupDir.Text)
                ? _txtAutoBackupDir.Text
                : POSBilling.Common.Helpers.AppPathHelper.GetDefaultBackupDirectory();

            if (Directory.Exists(dir))
            {
                var patterns = new[] { "*.posbak", "*.db", "*.zip" };
                var files = patterns.SelectMany(p => Directory.GetFiles(dir, p, SearchOption.AllDirectories))
                    .Select(f => new FileInfo(f))
                    .OrderByDescending(f => f.CreationTime)
                    .ToList();

                if (files.Count > 0)
                {
                    var lastFile = files.First();
                    _lblLastBackup.Text = $"Last Backup Taken: {lastFile.CreationTime:dddd, MMMM dd, yyyy 'at' hh:mm tt} ({lastFile.Name})";
                    return;
                }
            }
            _lblLastBackup.Text = "Last Backup Taken: No backups found.";
        }
        catch
        {
            _lblLastBackup.Text = "Last Backup Taken: Unable to read directory.";
        }
    }

    private void BtnBrowse_Click(object? sender, EventArgs e)
    {
        using var dlg = new OpenFileDialog
        {
            Filter = "Image Files|*.jpg;*.jpeg;*.png;*.bmp",
            Title = "Select Business Logo"
        };

        if (dlg.ShowDialog() == DialogResult.OK)
        {
            try
            {
                var img = Image.FromFile(dlg.FileName);
                if (img.Width > 500 || img.Height > 500)
                {
                    var newWidth = 300;
                    var newHeight = (int)((float)img.Height / img.Width * newWidth);
                    img = new Bitmap(img, new Size(newWidth, newHeight));
                }

                _picLogo.Image = img;

                using var ms = new MemoryStream();
                img.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
                _currentLogoBase64 = Convert.ToBase64String(ms.ToArray());
                UpdateLiveReceiptPreview();
            }
            catch (Exception ex)
            {
                UIHelper.ShowError($"Failed to load image: {ex.Message}");
            }
        }
    }

    private async Task SaveSettingsAsync()
    {
        if (decimal.TryParse(_txtTaxPercent.Text.Trim(), out decimal tax))
        {
            if (tax < 0 || tax > 100)
            {
                UIHelper.ShowError("Sale Tax must be between 0 and 100.");
                return;
            }
        }
        else
        {
            UIHelper.ShowError("Invalid Sale Tax percentage.");
            return;
        }

        try
        {
            await _settingService.SetValueAsync("BusinessName", _txtBusinessName.Text.Trim());
            await _settingService.SetValueAsync("BusinessPhone", _txtBusinessPhone.Text.Trim());
            await _settingService.SetValueAsync("BusinessAddress", _txtBusinessAddress.Text.Trim());
            await _settingService.SetValueAsync("Currency", _txtCurrency.Text.Trim());
            UIHelper.CurrencySymbol = _txtCurrency.Text.Trim();
            await _settingService.SetValueAsync("TaxPercent", _txtTaxPercent.Text.Trim());
            await _settingService.SetValueAsync("DefaultCustomerMode", _chkDefaultCustomerMode.Checked.ToString());
            await POSBilling.Business.Services.AiBillScannerService.SaveSettingsAsync(_settingService, BuildAiBillSettingsFromUi());
            await _settingService.SetValueAsync("BusinessLogo", _currentLogoBase64 ?? "");
            await _settingService.SetValueAsync("AutoBackupDirectory", _txtAutoBackupDir.Text.Trim());
            await _settingService.SetValueAsync("AutoBackupScheduled", _chkAutoBackupScheduled.Checked ? "true" : "false");
            int selectedHour = _cmbAutoBackupTime.SelectedIndex;
            if (selectedHour < 0 || selectedHour > 23) selectedHour = 17;
            await _settingService.SetValueAsync("AutoBackupTime", $"{selectedHour:D2}:00");
            await _settingService.SetValueAsync("AutoBackupOnStartup", _chkAutoBackupOnStartup.Checked ? "true" : "false");
            await _settingService.SetValueAsync("AutoBackupRetentionDays", _numRetentionDays.Value.ToString());

            // Trigger schedule evaluator in case time/settings changed
            _ = AutoBackupScheduler.CheckAndRunScheduledBackupAsync();

            // Save Receipt Customization Settings
            var config = GetCurrentReceiptConfigFromUI();
            await _settingService.SetValueAsync("ReceiptPaperSize", config.PaperSize);
            await _settingService.SetValueAsync("ReceiptFontFamily", config.FontFamily);
            await _settingService.SetValueAsync("ReceiptHeaderFontSize", config.HeaderFontSize.ToString());
            await _settingService.SetValueAsync("ReceiptBodyFontSize", config.BodyFontSize.ToString());
            await _settingService.SetValueAsync("ReceiptTotalFontSize", config.TotalFontSize.ToString());
            await _settingService.SetValueAsync("ReceiptFooterFontSize", config.FooterFontSize.ToString());

            await _settingService.SetValueAsync("ReceiptLeftMargin", config.LeftMargin.ToString());
            await _settingService.SetValueAsync("ReceiptPrintableWidth", config.PrintableWidth.ToString());
            await _settingService.SetValueAsync("ReceiptSectionSpacing", config.SectionSpacing.ToString());

            await _settingService.SetValueAsync("ReceiptShowLogo", config.ShowLogo.ToString());
            await _settingService.SetValueAsync("ReceiptShowStoreName", config.ShowStoreName.ToString());
            await _settingService.SetValueAsync("ReceiptShowAddress", config.ShowAddress.ToString());
            await _settingService.SetValueAsync("ReceiptShowPhone", config.ShowPhone.ToString());
            await _settingService.SetValueAsync("ReceiptShowTaxNo", config.ShowTaxNumber.ToString());
            await _settingService.SetValueAsync("ReceiptShowHeaderNote", config.ShowHeaderNote.ToString());

            await _settingService.SetValueAsync("ReceiptShowInvoiceNo", config.ShowInvoiceNumber.ToString());
            await _settingService.SetValueAsync("ReceiptShowDateTime", config.ShowDateTime.ToString());
            await _settingService.SetValueAsync("ReceiptShowSalesman", config.ShowSalesman.ToString());
            await _settingService.SetValueAsync("ReceiptShowCustomer", config.ShowCustomer.ToString());
            await _settingService.SetValueAsync("ReceiptShowPaymentMethod", config.ShowPaymentMethod.ToString());

            await _settingService.SetValueAsync("ReceiptShowTaxSummary", config.ShowTaxSummary.ToString());
            await _settingService.SetValueAsync("ReceiptShowChangeReturn", config.ShowChangeReturn.ToString());
            await _settingService.SetValueAsync("ReceiptShowProductVariants", config.ShowProductVariants.ToString());
            await _settingService.SetValueAsync("ReceiptShowBarcode", config.ShowBarcode.ToString());
            await _settingService.SetValueAsync("ReceiptShowPolicy", config.ShowReturnPolicy.ToString());
            await _settingService.SetValueAsync("ReceiptShowFooterNote", config.ShowFooterNote.ToString());

            await _settingService.SetValueAsync("ReceiptHeader", config.HeaderNote);
            await _settingService.SetValueAsync("ReceiptFooter", config.FooterNote);
            await _settingService.SetValueAsync("ReceiptReturnPolicy", config.ReturnPolicy);

            await _settingService.SetValueAsync("ReceiptAutoCut", config.AutoCutPaper.ToString());
            await _settingService.SetValueAsync("ReceiptOpenCashDrawer", config.OpenCashDrawer.ToString());

            // Printer Settings
            await _settingService.SetValueAsync("PrintMode", (_cmbPrintMode.SelectedIndex + 1).ToString());
            await _settingService.SetValueAsync("ReceiptCopies", (_cmbReceiptCopies.SelectedIndex + 1).ToString());
            if (_cmbCashierPrinter.SelectedItem != null)
                await _settingService.SetValueAsync("CashierPrinter", _cmbCashierPrinter.SelectedItem.ToString()!);
            if (_cmbKitchenPrinter.SelectedItem != null)
                await _settingService.SetValueAsync("KitchenPrinter", _cmbKitchenPrinter.SelectedItem.ToString()!);

            if (_cmbLabelPrinter.SelectedItem != null)
                await _settingService.SetValueAsync("LabelPrinterName", _cmbLabelPrinter.SelectedItem.ToString()!);
            await _settingService.SetValueAsync("LabelWidthMm", ((int)_numLabelWidthMm.Value).ToString());
            await _settingService.SetValueAsync("LabelHeightMm", ((int)_numLabelHeightMm.Value).ToString());
            await _settingService.SetValueAsync("LabelDefaultCodeType", _cmbLabelCodeType.SelectedIndex == 1 ? "QrCode" : "Barcode128");
            await _settingService.SetValueAsync("LabelShowStoreName", _chkLabelShowStore.Checked.ToString());
            await _settingService.SetValueAsync("LabelShowPrice", _chkLabelShowPrice.Checked.ToString());
            await _settingService.SetValueAsync("LabelShowDiscountedPrice", _chkLabelShowDiscountPrice.Checked.ToString());

            // Save Security Questions
            if (_cmbQ1.SelectedItem != null) await _settingService.SetValueAsync("AdminRecoveryQ1", _cmbQ1.SelectedItem.ToString()!);
            if (_cmbQ2.SelectedItem != null) await _settingService.SetValueAsync("AdminRecoveryQ2", _cmbQ2.SelectedItem.ToString()!);
            if (_cmbQ3.SelectedItem != null) await _settingService.SetValueAsync("AdminRecoveryQ3", _cmbQ3.SelectedItem.ToString()!);

            if (!string.IsNullOrWhiteSpace(_txtA1.Text))
                await _settingService.SetValueAsync("AdminRecoveryA1Hash", POSBilling.Common.Utilities.PasswordHelper.HashPassword(_txtA1.Text.Trim().ToLower()));
            if (!string.IsNullOrWhiteSpace(_txtA2.Text))
                await _settingService.SetValueAsync("AdminRecoveryA2Hash", POSBilling.Common.Utilities.PasswordHelper.HashPassword(_txtA2.Text.Trim().ToLower()));
            if (!string.IsNullOrWhiteSpace(_txtA3.Text))
                await _settingService.SetValueAsync("AdminRecoveryA3Hash", POSBilling.Common.Utilities.PasswordHelper.HashPassword(_txtA3.Text.Trim().ToLower()));

            if (!string.IsNullOrWhiteSpace(_txtMasterKey.Text))
                await _settingService.SetValueAsync("AdminRecoveryMasterKeyHash", POSBilling.Common.Utilities.PasswordHelper.HashPassword(_txtMasterKey.Text.Trim()));

            _txtA1.Text = ""; _txtA2.Text = ""; _txtA3.Text = ""; _txtMasterKey.Text = "";

            UIHelper.ShowSuccess("Settings saved successfully.");
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Failed to save settings: {ex.Message}");
        }
    }

    private void BtnBackup_Click(object? sender, EventArgs e)
    {
        var manualDir = POSBilling.Common.Helpers.AppPathHelper.GetManualBackupDirectory(
            string.IsNullOrWhiteSpace(_txtAutoBackupDir.Text) ? null : _txtAutoBackupDir.Text);

        try
        {
            string targetPath = Path.Combine(manualDir, $"WWM-POS_Manual_{DateTime.Now:yyyyMMdd_HHmmss}.posbak");
            POSBilling.Common.Helpers.AppPathHelper.CreateFullBackup(targetPath);

            var rootBackupDir = !string.IsNullOrWhiteSpace(_txtAutoBackupDir.Text) ? _txtAutoBackupDir.Text : POSBilling.Common.Helpers.AppPathHelper.GetDefaultBackupDirectory();
            POSBilling.Common.Helpers.AppPathHelper.CleanupOldBackups(rootBackupDir, 7);

            UIHelper.ShowSuccess($"Instant All-in-One Backup Complete!\nSaved to Manual Backups:\n{targetPath}");
            RefreshLastBackupTime();
            return;
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Failed to perform instant backup: {ex.Message}\nFalling back to manual save dialog.");
        }

        using var dlg = new SaveFileDialog
        {
            Filter = "POS All-in-One Backup (*.posbak)|*.posbak|SQLite Database (*.db)|*.db",
            Title = "Save POS Backup",
            FileName = $"WWM-POS_Manual_{DateTime.Now:yyyyMMdd_HHmmss}.posbak",
            InitialDirectory = manualDir
        };

        if (dlg.ShowDialog() == DialogResult.OK)
        {
            try
            {
                POSBilling.Common.Helpers.AppPathHelper.CreateFullBackup(dlg.FileName);
                UIHelper.ShowSuccess("System backup successfully saved to:\n" + dlg.FileName);
                RefreshLastBackupTime();
            }
            catch (Exception ex)
            {
                UIHelper.ShowError($"Failed to backup database: {ex.Message}");
            }
        }
    }

    private void BtnRestore_Click(object? sender, EventArgs e)
    {
        var confirm = MessageBox.Show(
            "WARNING: Restoring a backup will OVERWRITE all your current data (sales, users, inventory, product images).\n\n" +
            "The application will restart after the restore. Are you absolutely sure?",
            "Critical Warning", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);

        if (confirm != DialogResult.Yes) return;

        var rootBackupDir = !string.IsNullOrWhiteSpace(_txtAutoBackupDir.Text) && Directory.Exists(_txtAutoBackupDir.Text)
            ? _txtAutoBackupDir.Text
            : POSBilling.Common.Helpers.AppPathHelper.GetDefaultBackupDirectory();

        using var dlg = new OpenFileDialog
        {
            Filter = "POS Backup (*.posbak;*.db)|*.posbak;*.db|POS All-in-One Backup (*.posbak)|*.posbak|SQLite Database (*.db)|*.db",
            Title = "Select POS Backup to Restore",
            InitialDirectory = rootBackupDir
        };

        try
        {
            var patterns = new[] { "*.posbak", "*.db" };
            var latestBackup = patterns.SelectMany(p => Directory.GetFiles(rootBackupDir, p, SearchOption.AllDirectories))
                .Select(f => new FileInfo(f))
                .OrderByDescending(f => f.CreationTime)
                .FirstOrDefault();

            if (latestBackup != null)
            {
                dlg.InitialDirectory = latestBackup.DirectoryName;
                dlg.FileName = latestBackup.Name;
            }
        }
        catch { }

        if (dlg.ShowDialog() == DialogResult.OK)
        {
            try
            {
                Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
                POSBilling.Common.Helpers.AppPathHelper.RestoreFullBackup(dlg.FileName);

                MessageBox.Show("Backup restored successfully (including database & product photos)! The application will now restart.", "Restore Complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
                Application.Restart();
                Environment.Exit(0);
            }
            catch (Exception ex)
            {
                UIHelper.ShowError($"Failed to restore backup: {ex.Message}\nMake sure no other instances of the app are open.");
            }
        }
    }

    private async void BtnFactoryReset_Click(object? sender, EventArgs e)
    {
        if (SessionManager.CurrentRole != POSBilling.Common.Enums.UserRole.Owner)
        {
            UIHelper.ShowWarning("Only the Owner can perform a Factory Reset.");
            return;
        }

        var confirm = MessageBox.Show(
            "⚠️ FACTORY RESET WARNING\n\n" +
            "This will permanently delete ALL products, variants, sales, purchases, supplies, customers, suppliers, salesmen, and expenses, and reset the store to a clean state.\n\n" +
            "An automatic safety backup will be created first.\n\n" +
            "Do you want to continue?",
            "Factory Reset Store",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning,
            MessageBoxDefaultButton.Button2);

        if (confirm != DialogResult.Yes) return;

        try
        {
            var manualDir = POSBilling.Common.Helpers.AppPathHelper.GetManualBackupDirectory(
                string.IsNullOrWhiteSpace(_txtAutoBackupDir.Text) ? null : _txtAutoBackupDir.Text);
            string safetyPath = Path.Combine(manualDir, $"WWM-POS_Before_FactoryReset_{DateTime.Now:yyyyMMdd_HHmmss}.posbak");
            POSBilling.Common.Helpers.AppPathHelper.CreateFullBackup(safetyPath);

            using var scope = _serviceProvider.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<POSBillingDbContext>();

            await db.Database.ExecuteSqlRawAsync(@"
                PRAGMA foreign_keys = OFF;
                DELETE FROM SaleItems;
                DELETE FROM Payments;
                DELETE FROM Exchanges;
                DELETE FROM Sales;
                DELETE FROM PurchaseItems;
                DELETE FROM Purchases;
                DELETE FROM SupplyShipmentItems;
                DELETE FROM SupplyHistoryLogs;
                DELETE FROM SupplyShipments;
                DELETE FROM SupplierHistories;
                DELETE FROM Suppliers;
                DELETE FROM Inventories;
                DELETE FROM ProductAliases;
                DELETE FROM ProductVariants;
                DELETE FROM Products;
                DELETE FROM Customers;
                DELETE FROM Expenses;
                DELETE FROM UserLogs;
                DELETE FROM Brands;
                DELETE FROM Salesmen;
                DELETE FROM Categories;
                DELETE FROM UnitsOfMeasure;
                DELETE FROM sqlite_sequence WHERE name IN (
                    'SaleItems','Payments','Exchanges','Sales','PurchaseItems','Purchases',
                    'SupplyShipmentItems','SupplyHistoryLogs','SupplyShipments','SupplierHistories',
                    'Suppliers','Inventories','ProductAliases','ProductVariants','Products',
                    'Customers','Expenses','UserLogs','Brands','Salesmen','Categories','UnitsOfMeasure'
                );
                PRAGMA foreign_keys = ON;
            ");

            await POSBilling.Data.Seed.DbSeeder.SeedAsync(db);

            MessageBox.Show(
                $"Factory Reset complete!\n\nA safety backup was saved to:\n{safetyPath}\n\nThe application will now restart with a clean database.",
                "Factory Reset Complete",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);

            Application.Restart();
            Environment.Exit(0);
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Factory Reset failed: {ex.Message}");
        }
    }

    private async void BtnResetToday_Click(object? sender, EventArgs e)
    {
        var confirm = MessageBox.Show(
            "Are you sure you want to delete ALL sales and expenses from TODAY?\n\nThis action cannot be undone.",
            "Confirm Sales Reset", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);

        if (confirm == DialogResult.Yes)
        {
            try
            {
                var context = _serviceProvider.GetRequiredService<POSBillingDbContext>();
                var today = DateTime.Today;
                var todaySales = context.Sales.Where(s => s.SaleDate.Date == today).ToList();
                context.Sales.RemoveRange(todaySales);

                await context.SaveChangesAsync();
                UIHelper.ShowSuccess("Today's sales have been reset.");
            }
            catch (Exception ex)
            {
                UIHelper.ShowError($"Failed to reset sales: {ex.Message}");
            }
        }
    }

    private async void BtnResetMonth_Click(object? sender, EventArgs e)
    {
        var confirm = MessageBox.Show(
            "Are you sure you want to delete ALL sales and expenses from THIS MONTH?\n\nThis action cannot be undone.",
            "Confirm Sales Reset", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);

        if (confirm == DialogResult.Yes)
        {
            try
            {
                var context = _serviceProvider.GetRequiredService<POSBillingDbContext>();
                var now = DateTime.Now;
                var monthSales = context.Sales.Where(s => s.SaleDate.Year == now.Year && s.SaleDate.Month == now.Month).ToList();
                context.Sales.RemoveRange(monthSales);

                await context.SaveChangesAsync();
                UIHelper.ShowSuccess("This month's sales have been reset.");
            }
            catch (Exception ex)
            {
                UIHelper.ShowError($"Failed to reset sales: {ex.Message}");
            }
        }
    }

    private POSBilling.Business.Services.AiBillScannerSettingsDto BuildAiBillSettingsFromUi()
    {
        string provider = _cmbAiBillProvider.SelectedIndex switch
        {
            1 => "Gemini",
            2 => "Offline",
            _ => "OpenRouter"
        };

        return new POSBilling.Business.Services.AiBillScannerSettingsDto
        {
            Provider = provider,
            ApiKey = _txtAiBillApiKey.Text.Trim(),
            Model = string.IsNullOrWhiteSpace(_txtAiBillModel.Text) ? "auto" : _txtAiBillModel.Text.Trim(),
            DailyScanLimit = (int)_numAiBillDailyLimit.Value,
            CooldownSeconds = (int)_numAiBillCooldown.Value
        };
    }
}
