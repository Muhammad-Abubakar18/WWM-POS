using Microsoft.Extensions.DependencyInjection;
using POSBilling.Business.Interfaces;
using POSBilling.Common.Helpers;
using POSBilling.Desktop.Forms.Categories;
using POSBilling.Desktop.Forms.Inventory;
using POSBilling.Desktop.Forms.Login;
using POSBilling.Desktop.Forms.Products;
using POSBilling.Desktop.Forms.Reports;
using POSBilling.Desktop.Helpers;

namespace POSBilling.Desktop.Forms.Dashboard;

/// <summary>
/// Main shell form — hosts the top navigation bar and will load module panels.
/// Provides application-level actions: Lock, Change Password, Logout.
/// </summary>
public partial class MainForm : Form
{
    // ── Services ──────────────────────────────────────────────────────────────
    private readonly IServiceProvider _serviceProvider;
    private readonly IAuthService _authService;
    private readonly ISaleService _saleService;

    // ── Controls ──────────────────────────────────────────────────────────────
    private Panel _topBar = null!;
    private Panel _contentArea = null!;
    private Label _lblUserName = null!;
    private Label _lblRole = null!;
    private Button _btnStorageBadge = null!;
    private Button _btnThemeToggle = null!;
    private Panel _sideBar = null!;

    // Sidebar navigation buttons
    private Button _btnDashboard = null!;
    private Button _btnCategories = null!;
    private Button _btnProducts = null!;
    private Button _btnInventory = null!;
    private Button _btnBilling = null!;
    private Button _btnSales = null!;
    private Button _btnReports = null!;
    private Button _btnUsers = null!;
    private Button _btnSettings = null!;
    private Button _btnBrands = null!;
    private Button _btnExchange = null!;
    private Button _btnSalesmen = null!;
    private Button _btnSuppliers = null!;
    private Button _btnExpenses = null!;
    private Button _btnPendingBills = null!;
    private Button _btnPendingBillsHistory = null!;
    private Button _btnMeasurements = null!;
    private Button _btnOutsourceProducts = null!;
    private Button _btnCustomers = null!;
    private Button _btnCustomerLedger = null!;
    private Button _btnVendorLedger = null!;

    // Active state tracker & Form Caching
    private Button? _activeNavButton;
    private Forms.Billing.BillingForm? _billingForm;

    // ── Constructor ───────────────────────────────────────────────────────────
    public MainForm(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
        _authService = serviceProvider.GetRequiredService<IAuthService>();
        _saleService = serviceProvider.GetRequiredService<ISaleService>();

        BuildUI();

        SessionManager.OnRoleChanged += (newRole) =>
        {
            if (!IsDisposed && IsHandleCreated)
            {
                Invoke(() =>
                {
                    _lblRole.Text = newRole.ToString();
                    UpdateNavButtonsVisibility();
                    LayoutTopBarButtons();
                });
            }
        };

        NavigateToFirstPermittedTab();
    }

    // ── UI Construction ───────────────────────────────────────────────────────

    private void BuildUI()
    {
        Text = "Walk & Wear Mall";
        Size = new Size(1280, 760);
        MinimumSize = new Size(1100, 650);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = AppTheme.BackgroundDark;
        ForeColor = AppTheme.TextPrimary;
        Font = AppTheme.FontBody;
        WindowState = FormWindowState.Maximized;
        if (UIHelper.AppIcon != null) Icon = UIHelper.AppIcon;

        BuildTopBar();
        BuildSideBar();
        BuildContentArea();

        Controls.AddRange(new Control[] { _contentArea, _sideBar, _topBar });
    }

    // ── Top Navigation Bar ────────────────────────────────────────────────────

    private void BuildTopBar()
    {
        _topBar = new Panel
        {
            Height = 56,
            Dock = DockStyle.Top,
            BackColor = AppTheme.NavyPrimary
        };
        _topBar.Paint += TopBar_Paint;

        // App logo/name
        var logoPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "logo", "WWM-logo.png");
        if (!File.Exists(logoPath))
        {
            logoPath = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", "..", "..", "assets", "logo", "WWM-logo.png"));
        }

        if (File.Exists(logoPath))
        {
            var picLogo = new PictureBox
            {
                Image = Image.FromFile(logoPath),
                SizeMode = PictureBoxSizeMode.Zoom,
                Size = new Size(36, 36),
                Location = new Point(16, 10),
                BackColor = Color.Transparent
            };
            _topBar.Controls.Add(picLogo);
        }

        var lblApp = new Label
        {
            Text = "Walk & Wear Mall",
            Font = new Font("Segoe UI", 12.5f, FontStyle.Bold),
            ForeColor = AppTheme.SecondaryBackground,
            BackColor = Color.Transparent,
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(60, 15)
        };

        // Right-side user info
        // Right-side user info
        _lblUserName = new Label
        {
            Text = SessionManager.CurrentFullName ?? SessionManager.CurrentUsername ?? "User",
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            ForeColor = AppTheme.SecondaryBackground,
            BackColor = Color.Transparent,
            AutoSize = true,
            Location = new Point(0, 12)
        };

        _lblRole = new Label
        {
            Text = SessionManager.CurrentRole?.ToString() ?? "",
            Font = new Font("Segoe UI", 8f, FontStyle.Regular),
            ForeColor = AppTheme.TextMutedOnNavy,
            BackColor = Color.Transparent,
            AutoSize = true,
            Location = new Point(0, 32)
        };

        // Action buttons — right-aligned
        var btnLogout = CreateTopBarButton("⏻  Sign Out", AppTheme.NavyCard);
        btnLogout.ForeColor = Color.FromArgb(252, 165, 165);
        btnLogout.MouseEnter += (s, e) =>
        {
            btnLogout.BackColor = AppTheme.AccentDanger;
            btnLogout.ForeColor = Color.White;
        };
        btnLogout.MouseLeave += (s, e) =>
        {
            btnLogout.BackColor = AppTheme.NavyCard;
            btnLogout.ForeColor = Color.FromArgb(252, 165, 165);
        };
        btnLogout.Click += BtnLogout_Click;

        var btnChangePass = CreateTopBarButton("🔑  Change Password", AppTheme.NavyCard);
        btnChangePass.Click += BtnChangePass_Click;

        var btnLock = CreateTopBarButton("🔒  Lock", AppTheme.NavyCard);
        btnLock.Click += BtnLock_Click;

        // Storage Health Badge
        _btnStorageBadge = CreateTopBarButton("💾 Storage", AppTheme.NavyCard);
        _btnStorageBadge.Click += (s, e) =>
        {
            using var dlg = new StorageHealthDialog(_saleService);
            dlg.ShowDialog(this);
            UpdateStorageBadge();
        };

        // Dark / Light Mode Toggle
        _btnThemeToggle = CreateTopBarButton(AppTheme.IsDarkMode ? "☀️ Light" : "🌙 Dark", AppTheme.NavyCard);
        _btnThemeToggle.Click += (s, e) => ToggleDarkMode();

        UpdateStorageBadge();

        // Layout buttons right-to-left
        _topBar.SizeChanged += (s, e) => LayoutTopBarButtons();

        _topBar.Controls.AddRange(new Control[]
            { lblApp, _lblUserName, _lblRole, _btnThemeToggle, _btnStorageBadge, btnLock, btnChangePass, btnLogout });

        // Trigger initial layout
        Load += (s, e) => LayoutTopBarButtons();

        // Check critical storage alert on launch
        Shown += (s, e) =>
        {
            var report = StorageHealthHelper.GetStorageReport();
            if (report.Status == StorageHealthStatus.Critical)
            {
                UIHelper.ShowWarning(
                    $"🚨 CRITICAL STORAGE ALERT:\n\nYour PC drive ({report.DriveName}) only has {report.FormattedFree} left!\n\n" +
                    "Running out of disk space can cause database write failures and crash POS operations.\n\n" +
                    "Please clean up sales history (> 3 months) or free up disk space immediately.",
                    "Low Disk Space Alert"
                );
            }
        };
    }

    private void NavigateToFirstPermittedTab()
    {
        if (SessionManager.CanAccessTab("Billing")) { SetActiveNavButton(_btnBilling); OpenBillingModule(); }
        else if (SessionManager.CanAccessTab("Dashboard")) { SetActiveNavButton(_btnDashboard); LoadDashboard(); }
        else if (SessionManager.CanAccessTab("Products")) { SetActiveNavButton(_btnProducts); OpenProductsModule(); }
        else if (SessionManager.CanAccessTab("Categories")) { SetActiveNavButton(_btnCategories); OpenCategoriesModule(); }
        else if (SessionManager.CanAccessTab("Brands")) { SetActiveNavButton(_btnBrands); OpenBrandsModule(); }
        else if (SessionManager.CanAccessTab("Inventory")) { SetActiveNavButton(_btnInventory); OpenInventoryModule(); }
        else if (SessionManager.CanAccessTab("Sales")) { SetActiveNavButton(_btnSales); OpenSalesModule(); }
        else if (SessionManager.CanAccessTab("Reports")) { SetActiveNavButton(_btnReports); OpenReportsModule(); }
        else if (SessionManager.CanAccessTab("Users")) { SetActiveNavButton(_btnUsers); OpenUsersModule(); }
        else if (SessionManager.CanAccessTab("Settings")) { SetActiveNavButton(_btnSettings); OpenSettingsModule(); }
        else if (SessionManager.CanAccessTab("Exchange")) { SetActiveNavButton(_btnExchange); OpenExchangeModule(); }
        else if (SessionManager.CanAccessTab("Salesmen")) { SetActiveNavButton(_btnSalesmen); OpenSalesmenModule(); }
        else if (SessionManager.CanAccessTab("Suppliers")) { SetActiveNavButton(_btnSuppliers); OpenSuppliersModule(); }
        else if (SessionManager.CanAccessTab("VendorLedger")) { SetActiveNavButton(_btnVendorLedger); OpenVendorLedgerModule(); }
        else if (SessionManager.CanAccessTab("Expenses")) { SetActiveNavButton(_btnExpenses); OpenExpensesModule(); }
        else if (SessionManager.CanAccessTab("PendingBills")) { SetActiveNavButton(_btnPendingBills); OpenPendingBillsModule(); }
        else if (SessionManager.CanAccessTab("PendingBillsHistory")) { SetActiveNavButton(_btnPendingBillsHistory); OpenPendingBillsHistoryModule(); }
        else if (SessionManager.CanAccessTab("Measurements")) { SetActiveNavButton(_btnMeasurements); OpenMeasurementsModule(); }
        else if (SessionManager.CanAccessTab("OutsourceProducts")) { SetActiveNavButton(_btnOutsourceProducts); OpenOutsourceProductsModule(); }
        else if (SessionManager.CanAccessTab("Customers")) { SetActiveNavButton(_btnCustomers); OpenCustomersModule(); }
        else if (SessionManager.CanAccessTab("CustomerLedger")) { SetActiveNavButton(_btnCustomerLedger); OpenCustomerLedgerModule(); }
    }

    private void UpdateStorageBadge()
    {
        var report = StorageHealthHelper.GetStorageReport();
        _btnStorageBadge.Text = $"💾 {report.FormattedFree}";
        _btnStorageBadge.Width = TextRenderer.MeasureText(_btnStorageBadge.Text, new Font("Segoe UI", 9f, FontStyle.Bold)).Width + 26;

        if (report.Status == StorageHealthStatus.Critical)
        {
            _btnStorageBadge.ForeColor = Color.FromArgb(248, 113, 113);
            _btnStorageBadge.BackColor = Color.FromArgb(69, 10, 10);
        }
        else if (report.Status == StorageHealthStatus.Warning)
        {
            _btnStorageBadge.ForeColor = AppTheme.AccentWarning;
            _btnStorageBadge.BackColor = Color.FromArgb(66, 32, 6);
        }
        else
        {
            _btnStorageBadge.ForeColor = AppTheme.SecondaryBackground;
            _btnStorageBadge.BackColor = AppTheme.NavyCard;
        }

        LayoutTopBarButtons();
    }

    private void LayoutTopBarButtons()
    {
        if (_topBar == null) return;
        int right = _topBar.Width - 16;
        int margin = 8;

        var btnLogout = _topBar.Controls.OfType<Button>().FirstOrDefault(b => b.Text.Contains("Sign Out"));
        var btnChangePass = _topBar.Controls.OfType<Button>().FirstOrDefault(b => b.Text.Contains("Change Password"));
        var btnLock = _topBar.Controls.OfType<Button>().FirstOrDefault(b => b.Text.Contains("Lock"));

        if (btnLogout != null)
        {
            btnLogout.Left = right - btnLogout.Width;
            right = btnLogout.Left - margin;
        }

        if (btnChangePass != null)
        {
            btnChangePass.Left = right - btnChangePass.Width;
            right = btnChangePass.Left - margin;
        }

        if (btnLock != null)
        {
            btnLock.Left = right - btnLock.Width;
            right = btnLock.Left - margin;
        }

        if (_btnStorageBadge != null)
        {
            _btnStorageBadge.Left = right - _btnStorageBadge.Width;
            right = _btnStorageBadge.Left - margin;
        }

        if (_btnThemeToggle != null)
        {
            _btnThemeToggle.Left = right - _btnThemeToggle.Width;
            right = _btnThemeToggle.Left - margin;
        }

        // User info left of theme toggle
        int userRight = right - 12;
        if (_lblUserName != null) _lblUserName.Left = Math.Max(200, userRight - _lblUserName.Width);
        if (_lblRole != null) _lblRole.Left = Math.Max(200, userRight - _lblRole.Width);
    }

    private static Button CreateTopBarButton(string text, Color bg)
    {
        var btn = new Button
        {
            Text = text,
            AutoSize = false,
            Size = new Size(0, 34),
            Width = TextRenderer.MeasureText(text, new Font("Segoe UI", 9f, FontStyle.Bold)).Width + 28,
            Height = 34,
            Location = new Point(0, 11),
            FlatStyle = FlatStyle.Flat,
            BackColor = bg,
            ForeColor = AppTheme.SecondaryBackground,
            Cursor = Cursors.Hand,
            Font = new Font("Segoe UI", 9f, FontStyle.Bold)
        };
        btn.FlatAppearance.BorderColor = AppTheme.NavyBorder;
        btn.FlatAppearance.BorderSize = 1;
        btn.MouseEnter += (s, e) => btn.ForeColor = AppTheme.SecondaryBackground;
        btn.MouseLeave += (s, e) => btn.ForeColor = AppTheme.TextMutedOnNavy;
        return btn;
    }

    private void ToggleDarkMode()
    {
        AppTheme.SetDarkMode(!AppTheme.IsDarkMode);

        this.SuspendLayout();
        try
        {
            BackColor = AppTheme.BackgroundDark;
            ForeColor = AppTheme.TextPrimary;
            _topBar.BackColor = AppTheme.NavyPrimary;
            _sideBar.BackColor = AppTheme.NavyPrimary;
            _contentArea.BackColor = AppTheme.BackgroundDark;

            _btnThemeToggle.Text = AppTheme.IsDarkMode ? "☀️ Light" : "🌙 Dark";
            _btnThemeToggle.Width = TextRenderer.MeasureText(_btnThemeToggle.Text, _btnThemeToggle.Font).Width + 28;

            foreach (var btn in _topBar.Controls.OfType<Button>())
            {
                btn.BackColor = AppTheme.NavyCard;
                btn.FlatAppearance.BorderColor = AppTheme.NavyBorder;
                if (!btn.Text.Contains("Sign Out"))
                {
                    btn.ForeColor = AppTheme.SecondaryBackground;
                }
            }
            UpdateStorageBadge();
            LayoutTopBarButtons();

            SetActiveNavButton(_activeNavButton);
            _topBar.Invalidate(true);
            _sideBar.Invalidate(true);

            // Reset cached BillingForm so it picks up the new theme on next open
            if (_billingForm != null && !_billingForm.IsDisposed)
            {
                if (_contentArea.Controls.Contains(_billingForm))
                {
                    _contentArea.Controls.Remove(_billingForm);
                }
                _billingForm.Dispose();
                _billingForm = null;
            }

            // Re-trigger active nav button to reload the middle screen in the new theme
            var currentNav = _activeNavButton;
            if (currentNav != null)
            {
                currentNav.PerformClick();
            }
        }
        finally
        {
            this.ResumeLayout(true);
        }
    }

    private void TopBar_Paint(object? sender, PaintEventArgs e)
    {
        var g = e.Graphics;
        using var pen = new Pen(AppTheme.NavyBorder, 1f);
        g.DrawLine(pen, 0, _topBar.Height - 1, _topBar.Width, _topBar.Height - 1);
    }

    // ── Sidebar ───────────────────────────────────────────────────────────────
    private void BuildSideBar()
    {
        _sideBar = new Panel
        {
            Width = 242,
            Dock = DockStyle.Left,
            BackColor = AppTheme.NavyPrimary,
            Padding = new Padding(0, 14, 0, 12),
            AutoScroll = true
        };
        _sideBar.HorizontalScroll.Maximum = 0;
        _sideBar.HorizontalScroll.Enabled = false;
        _sideBar.HorizontalScroll.Visible = false;
        _sideBar.AutoScrollMinSize = new Size(0, 0);
        _sideBar.Layout += (s, e) =>
        {
            _sideBar.HorizontalScroll.Enabled = false;
            _sideBar.HorizontalScroll.Visible = false;
        };
        _sideBar.Paint += (s, e) =>
        {
            using var pen = new Pen(AppTheme.NavyBorder, 1f);
            e.Graphics.DrawLine(pen, _sideBar.Width - 1, 0, _sideBar.Width - 1, _sideBar.Height);
        };

        _btnDashboard = CreateSidebarButton("📊  Dashboard");
        _btnDashboard.Click += (s, e) => { SetActiveNavButton(_btnDashboard); LoadDashboard(); };

        _btnCategories = CreateSidebarButton("🏷️  Categories");
        _btnCategories.Click += (s, e) => { SetActiveNavButton(_btnCategories); OpenCategoriesModule(); };

        _btnProducts = CreateSidebarButton("📦  Products");
        _btnProducts.Click += (s, e) => { SetActiveNavButton(_btnProducts); OpenProductsModule(); };

        _btnInventory = CreateSidebarButton("📦  Inventory");
        _btnInventory.Click += (s, e) => { SetActiveNavButton(_btnInventory); OpenInventoryModule(); };

        _btnBilling = CreateSidebarButton("🛒  Billing");
        _btnBilling.Click += (s, e) => { SetActiveNavButton(_btnBilling); OpenBillingModule(); };

        _btnSales = CreateSidebarButton("🧾  Sales History");
        _btnSales.Click += (s, e) => { SetActiveNavButton(_btnSales); OpenSalesModule(); };

        _btnReports = CreateSidebarButton("📈  Reports");
        _btnReports.Click += (s, e) => { SetActiveNavButton(_btnReports); OpenReportsModule(); };

        _btnUsers = CreateSidebarButton("🧑‍💼  Users");
        _btnUsers.Click += (s, e) => { SetActiveNavButton(_btnUsers); OpenUsersModule(); };

        _btnSettings = CreateSidebarButton("⚙️  Settings");
        _btnSettings.Click += (s, e) => { SetActiveNavButton(_btnSettings); OpenSettingsModule(); };

        _btnBrands = CreateSidebarButton("🏷️  Brands");
        _btnBrands.Click += (s, e) => { SetActiveNavButton(_btnBrands); OpenBrandsModule(); };

        _btnExchange = CreateSidebarButton("🔄  Exchange / Swap");
        _btnExchange.Click += (s, e) => { SetActiveNavButton(_btnExchange); OpenExchangeModule(); };

        _btnSalesmen = CreateSidebarButton("🧑‍💼  Salesmen");
        _btnSalesmen.Click += (s, e) => { SetActiveNavButton(_btnSalesmen); OpenSalesmenModule(); };

        _btnSuppliers = CreateSidebarButton("🚚  Suppliers");
        _btnSuppliers.Click += (s, e) => { SetActiveNavButton(_btnSuppliers); OpenSuppliersModule(); };

        _btnVendorLedger = CreateSidebarButton("📒  Vendor Ledger");
        _btnVendorLedger.Click += (s, e) => { SetActiveNavButton(_btnVendorLedger); OpenVendorLedgerModule(); };

        _btnExpenses = CreateSidebarButton("💸  Total Expenses");
        _btnExpenses.Click += (s, e) => { SetActiveNavButton(_btnExpenses); OpenExpensesModule(); };

        _btnPendingBills = CreateSidebarButton("📋  Pending Bills");
        _btnPendingBills.Click += (s, e) => { SetActiveNavButton(_btnPendingBills); OpenPendingBillsModule(); };

        _btnPendingBillsHistory = CreateSidebarButton("📜  Pending History");
        _btnPendingBillsHistory.Click += (s, e) => { SetActiveNavButton(_btnPendingBillsHistory); OpenPendingBillsHistoryModule(); };

        _btnMeasurements = CreateSidebarButton("📏  Measurements");
        _btnMeasurements.Click += (s, e) => { SetActiveNavButton(_btnMeasurements); OpenMeasurementsModule(); };

        _btnOutsourceProducts = CreateSidebarButton("🤝  Outsource Bills");
        _btnOutsourceProducts.Click += (s, e) => { SetActiveNavButton(_btnOutsourceProducts); OpenOutsourceProductsModule(); };

        _btnCustomers = CreateSidebarButton("👥  Customers");
        _btnCustomers.Click += (s, e) => { SetActiveNavButton(_btnCustomers); OpenCustomersModule(); };

        _btnCustomerLedger = CreateSidebarButton("📒  Customer Ledger");
        _btnCustomerLedger.Click += (s, e) => { SetActiveNavButton(_btnCustomerLedger); OpenCustomerLedgerModule(); };

        UpdateNavButtonsVisibility();

        // Note: Controls are added to the panel in reverse visual order because DockStyle.Top stacks them.
        _sideBar.Controls.AddRange(new Control[] { _btnSettings, _btnUsers, _btnReports, _btnExpenses, _btnExchange, _btnVendorLedger, _btnSuppliers, _btnSalesmen, _btnCustomerLedger, _btnCustomers, _btnInventory, _btnMeasurements, _btnBrands, _btnCategories, _btnProducts, _btnPendingBillsHistory, _btnPendingBills, _btnOutsourceProducts, _btnSales, _btnBilling, _btnDashboard });
    }

    public void UpdateNavButtonsVisibility()
    {
        _btnDashboard.Visible = SessionManager.CanAccessTab("Dashboard");
        _btnCategories.Visible = SessionManager.CanAccessTab("Categories");
        _btnProducts.Visible = SessionManager.CanAccessTab("Products");
        _btnInventory.Visible = SessionManager.CanAccessTab("Inventory");
        _btnBilling.Visible = SessionManager.CanAccessTab("Billing");
        _btnSales.Visible = SessionManager.CanAccessTab("Sales");
        _btnReports.Visible = SessionManager.CanAccessTab("Reports");
        _btnUsers.Visible = SessionManager.CanAccessTab("Users");
        _btnSettings.Visible = SessionManager.CanAccessTab("Settings");
        _btnBrands.Visible = SessionManager.CanAccessTab("Brands");
        _btnExchange.Visible = SessionManager.CanAccessTab("Exchange");
        _btnSalesmen.Visible = SessionManager.CanAccessTab("Salesmen");
        _btnSuppliers.Visible = SessionManager.CanAccessTab("Suppliers");
        _btnVendorLedger.Visible = SessionManager.CanAccessTab("VendorLedger") || SessionManager.CanAccessTab("Suppliers");
        _btnExpenses.Visible = SessionManager.CanAccessTab("Expenses");
        _btnPendingBills.Visible = SessionManager.CanAccessTab("PendingBills");
        _btnPendingBillsHistory.Visible = SessionManager.CanAccessTab("PendingBillsHistory");
        _btnMeasurements.Visible = SessionManager.CanAccessTab("Measurements");
        _btnOutsourceProducts.Visible = SessionManager.CanAccessTab("OutsourceProducts");
        _btnCustomers.Visible = SessionManager.CanAccessTab("Customers");
        _btnCustomerLedger.Visible = SessionManager.CanAccessTab("CustomerLedger") || SessionManager.CanAccessTab("Customers");
    }

    private Button CreateSidebarButton(string text)
    {
        var btn = new Button
        {
            Text = text,
            Dock = DockStyle.Top,
            Height = 45,
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.Transparent,
            ForeColor = AppTheme.TextMutedOnNavy,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(14, 0, 5, 0),
            Font = new Font("Segoe UI", 10f, FontStyle.Regular),
            Cursor = Cursors.Hand
        };
        btn.FlatAppearance.BorderSize = 0;
        btn.MouseEnter += (s, e) =>
        {
            if (btn != _activeNavButton)
            {
                btn.BackColor = AppTheme.NavyCard;
                btn.ForeColor = AppTheme.SecondaryBackground;
            }
        };
        btn.MouseLeave += (s, e) =>
        {
            if (btn != _activeNavButton)
            {
                btn.BackColor = Color.Transparent;
                btn.ForeColor = AppTheme.TextMutedOnNavy;
            }
        };
        return btn;
    }

    private void SetActiveNavButton(Button? btn)
    {
        if (_activeNavButton != null)
        {
            _activeNavButton.BackColor = Color.Transparent;
            _activeNavButton.ForeColor = AppTheme.TextMutedOnNavy;
            _activeNavButton.Font = new Font("Segoe UI", 10f, FontStyle.Regular);
        }

        _activeNavButton = btn;

        if (_activeNavButton != null)
        {
            _activeNavButton.BackColor = AppTheme.SecondaryBackground;
            _activeNavButton.ForeColor = AppTheme.NavyPrimary;
            _activeNavButton.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
        }

        // Paint the active tab highlight immediately before the target module loads
        _sideBar.Update();
    }

    // ── Content Area ──────────────────────────────────────────────────────────

    private void BuildContentArea()
    {
        _contentArea = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.BackgroundDark
        };
    }

    private void LoadContent(Control content)
    {
        _contentArea.SuspendLayout();
        try
        {
            var oldControls = _contentArea.Controls.Cast<Control>().Where(c => c != content).ToList();
            _contentArea.Controls.Clear();

            foreach (var c in oldControls)
            {
                if (c is Forms.Billing.BillingForm)
                {
                    c.Visible = false;
                }
                else
                {
                    c.Dispose();
                }
            }

            content.Dock = DockStyle.Fill;
            content.Visible = true;
            AppTheme.ApplyDarkInputsRecursive(content);
            _contentArea.Controls.Add(content);

            if (content is Form f)
            {
                f.Show();
            }
        }
        finally
        {
            _contentArea.ResumeLayout(true);
        }
    }

    private async void OpenUsersModule()
    {
        try
        {
            var usersForm = new POSBilling.Desktop.Forms.Users.UsersForm(_serviceProvider)
            {
                TopLevel = false,
                FormBorderStyle = FormBorderStyle.None
            };
            LoadContent(usersForm);
            await usersForm.LoadDataAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to open Users module: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async void OpenSettingsModule()
    {
        try
        {
            var settingsForm = new POSBilling.Desktop.Forms.Settings.SettingsForm(_serviceProvider)
            {
                TopLevel = false,
                FormBorderStyle = FormBorderStyle.None
            };
            LoadContent(settingsForm);
            await settingsForm.LoadSettingsAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to open Settings module: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async void OpenSalesModule()
    {
        try
        {
            var salesForm = new POSBilling.Desktop.Forms.Sales.SalesHistoryForm(_serviceProvider)
            {
                TopLevel = false,
                FormBorderStyle = FormBorderStyle.None
            };
            LoadContent(salesForm);
            await salesForm.LoadDataAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to open Sales History: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void OpenOutsourceProductsModule()
    {
        try
        {
            var outsourceForm = new POSBilling.Desktop.Forms.Sales.OutsourceProductsForm(_serviceProvider)
            {
                TopLevel = false,
                FormBorderStyle = FormBorderStyle.None
            };
            LoadContent(outsourceForm);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to open Outsource Bills module: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async void OpenPendingBillsModule()
    {
        try
        {
            var pendingForm = new POSBilling.Desktop.Forms.Billing.PendingBillsForm(_serviceProvider)
            {
                TopLevel = false,
                FormBorderStyle = FormBorderStyle.None
            };
            LoadContent(pendingForm);
            await pendingForm.LoadDataAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to open Pending Bills: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async void OpenPendingBillsHistoryModule()
    {
        try
        {
            var historyForm = new POSBilling.Desktop.Forms.Billing.PendingBillsHistoryForm(_serviceProvider)
            {
                TopLevel = false,
                FormBorderStyle = FormBorderStyle.None
            };
            LoadContent(historyForm);
            await historyForm.LoadDataAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to open Pending Bills History: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async void LoadDashboard()
    {
        var dashCtrl = new DashboardControl(_saleService);
        LoadContent(dashCtrl);
        await dashCtrl.LoadDataAsync();
    }

    private async void OpenReportsModule()
    {
        try
        {
            var reportsForm = new ReportsForm(_serviceProvider)
            {
                TopLevel = false,
                FormBorderStyle = FormBorderStyle.None
            };
            LoadContent(reportsForm);
            await reportsForm.LoadReportsAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to open Reports module: {ex.Message}\n\n{ex.StackTrace}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async void OpenBillingModule()
    {
        try
        {
            if (_billingForm == null || _billingForm.IsDisposed)
            {
                _billingForm = new Forms.Billing.BillingForm(_serviceProvider)
                {
                    TopLevel = false,
                    FormBorderStyle = FormBorderStyle.None
                };
                LoadContent(_billingForm);
                await _billingForm.LoadDataAsync();
            }
            else
            {
                LoadContent(_billingForm);
                _ = _billingForm.LoadDataAsync();
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to open Billing module: {ex.Message}\n\n{ex.StackTrace}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async void OpenProductsModule()
    {
        try
        {
            var productForm = new ProductListForm(_serviceProvider)
            {
                TopLevel = false,
                FormBorderStyle = FormBorderStyle.None
            };
            LoadContent(productForm);
            await productForm.LoadProductsAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to open Products module: {ex.Message}\n\n{ex.StackTrace}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async void OpenInventoryModule()
    {
        try
        {
            var inventoryForm = new InventoryForm(_serviceProvider)
            {
                TopLevel = false,
                FormBorderStyle = FormBorderStyle.None
            };
            LoadContent(inventoryForm);
            await inventoryForm.LoadDataAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to open Inventory module: {ex.Message}\n\n{ex.StackTrace}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async void OpenCategoriesModule()
    {
        try
        {
            var categoryForm = new CategoryListForm(_serviceProvider)
            {
                TopLevel = false,
                FormBorderStyle = FormBorderStyle.None
            };
            LoadContent(categoryForm);
            await categoryForm.LoadCategoriesAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to open Categories module: {ex.Message}\n\n{ex.StackTrace}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async void OpenBrandsModule()
    {
        try
        {
            var brandsForm = new Forms.Brands.BrandListForm(_serviceProvider)
            {
                TopLevel = false,
                FormBorderStyle = FormBorderStyle.None
            };
            LoadContent(brandsForm);
            await brandsForm.LoadAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to open Brands module: {ex.Message}\n\n{ex.StackTrace}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async void OpenMeasurementsModule()
    {
        try
        {
            var measurementsForm = new Forms.Measurements.MeasurementListForm(_serviceProvider)
            {
                TopLevel = false,
                FormBorderStyle = FormBorderStyle.None
            };
            LoadContent(measurementsForm);
            await measurementsForm.LoadAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to open Measurements module: {ex.Message}\n\n{ex.StackTrace}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async void OpenExchangeModule()
    {
        try
        {
            var exchangeForm = new Forms.Exchange.ExchangeForm(_serviceProvider)
            {
                TopLevel = false,
                FormBorderStyle = FormBorderStyle.None
            };
            LoadContent(exchangeForm);
            await exchangeForm.LoadProductsAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to open Exchange module: {ex.Message}\n\n{ex.StackTrace}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async void OpenSalesmenModule()
    {
        try
        {
            var salesmenForm = new Forms.Salesmen.SalesmanListForm(_serviceProvider)
            {
                TopLevel = false,
                FormBorderStyle = FormBorderStyle.None
            };
            LoadContent(salesmenForm);
            await salesmenForm.LoadAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to open Salesmen module: {ex.Message}\n\n{ex.StackTrace}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async void OpenSuppliersModule()
    {
        try
        {
            var suppliersForm = new Suppliers.SuppliesMainForm(_serviceProvider, initialTabIndex: 0)
            {
                TopLevel = false,
                FormBorderStyle = FormBorderStyle.None
            };
            LoadContent(suppliersForm);
            await suppliersForm.RefreshAllDataAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to open Suppliers module: {ex.Message}\n\n{ex.StackTrace}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }



    private async void OpenExpensesModule()
    {
        try
        {
            var expensesForm = new Expenses.ExpenseListForm(_serviceProvider)
            {
                TopLevel = false,
                FormBorderStyle = FormBorderStyle.None
            };
            LoadContent(expensesForm);
            await expensesForm.LoadAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to open Expenses module: {ex.Message}\n\n{ex.StackTrace}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async void OpenCustomersModule()
    {
        try
        {
            var customersForm = new Forms.Customers.CustomerListForm(_serviceProvider)
            {
                TopLevel = false,
                FormBorderStyle = FormBorderStyle.None
            };
            LoadContent(customersForm);
            await customersForm.LoadCustomersAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to open Customers module: {ex.Message}\n\n{ex.StackTrace}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void OpenVendorLedgerModule()
    {
        try
        {
            var vendorLedgerForm = new Forms.Suppliers.VendorLedgerForm(_serviceProvider)
            {
                TopLevel = false,
                FormBorderStyle = FormBorderStyle.None
            };
            LoadContent(vendorLedgerForm);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to open Vendor Ledger module: {ex.Message}\n\n{ex.StackTrace}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void OpenCustomerLedgerModule()
    {
        try
        {
            var ledgerForm = new Forms.Customers.CustomerLedgerForm(_serviceProvider)
            {
                TopLevel = false,
                FormBorderStyle = FormBorderStyle.None
            };
            LoadContent(ledgerForm);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to open Customer Ledger module: {ex.Message}\n\n{ex.StackTrace}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    // ── Toolbar Actions ───────────────────────────────────────────────────────

    private void BtnLock_Click(object? sender, EventArgs e)
    {
        SessionManager.Lock();
        var lockForm = new LockForm(_serviceProvider);
        lockForm.FormClosed += (_, __) =>
        {
            if (!SessionManager.IsLocked)
                this.Show();
        };
        this.Hide();
        lockForm.ShowDialog();

        if (!SessionManager.IsLocked && SessionManager.IsLoggedIn)
            this.Show();
    }

    private void BtnChangePass_Click(object? sender, EventArgs e)
    {
        using var dlg = new ChangePasswordForm(_serviceProvider);
        dlg.ShowDialog(this);
    }

    private async void BtnLogout_Click(object? sender, EventArgs e)
    {
        if (!UIHelper.Confirm("Are you sure you want to sign out?", "Sign Out"))
            return;

        try
        {
            if (SessionManager.CurrentUserId.HasValue)
                await _authService.LogoutAsync(SessionManager.CurrentUserId.Value);
        }
        catch { /* Non-critical log failure */ }

        SessionManager.Clear();

        this.Close();
    }
}
