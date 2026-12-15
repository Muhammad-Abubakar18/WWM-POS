using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Extensions.DependencyInjection;
using POSBilling.Business.DTOs;
using POSBilling.Business.Interfaces;
using POSBilling.Desktop.Helpers;

namespace POSBilling.Desktop.Forms.Customers;

public sealed class CustomerListForm : Form
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ICustomerService _customerService;

    private TextBox _txtSearch = null!;
    private ComboBox _cmbFilter = null!;
    private DataGridView _grid = null!;
    private Label _lblTotalCustomers = null!;
    private Label _lblTotalOrders = null!;
    private Label _lblTotalPurchases = null!;
    private Label _lblWhatsAppReady = null!;
    private List<CustomerDto> _allCustomers = new();
    private bool _isLoading = false;

    public CustomerListForm(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
        _customerService = serviceProvider.GetRequiredService<ICustomerService>();

        InitializeUI();
    }

    private void InitializeUI()
    {
        Text = "Customer Management";
        BackColor = AppTheme.BackgroundDark;
        ForeColor = AppTheme.TextPrimary;
        Font = AppTheme.FontBody;
        Size = new Size(1150, 720);
        MinimumSize = new Size(950, 600);

        var rootTable = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 5,
            BackColor = AppTheme.BackgroundDark,
            Padding = new Padding(16),
            Margin = new Padding(0)
        };
        rootTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 50F)); // Row 0: Title & Subtitle
        rootTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 72F)); // Row 1: KPI Stats Cards
        rootTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 48F)); // Row 2: Search & Filter Toolbar
        rootTable.RowStyles.Add(new RowStyle(SizeType.Percent, 100F)); // Row 3: DataGrid
        rootTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 52F)); // Row 4: Action Buttons

        // ── 1. Header Panel ──────────────────────────────────────────
        var headerPanel = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 4) };
        var lblTitle = new Label
        {
            Text = "👥 Customer Management & WhatsApp Directory",
            Font = AppTheme.FontTitle,
            ForeColor = AppTheme.TextPrimary,
            Location = new Point(0, 0),
            AutoSize = true
        };
        var lblSubtitle = new Label
        {
            Text = "Track registered customers, order history, total purchases, and send WhatsApp messages directly.",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            Location = new Point(0, 28),
            AutoSize = true
        };
        headerPanel.Controls.Add(lblTitle);
        headerPanel.Controls.Add(lblSubtitle);

        // ── 2. KPI Stats Cards (4 Columns Table) ─────────────────────
        var tblKpi = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 1,
            Margin = new Padding(0, 0, 0, 6)
        };
        tblKpi.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
        tblKpi.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
        tblKpi.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
        tblKpi.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));

        _lblTotalCustomers = new Label();
        var cardTotal = BuildStatCard("Total Customers", "👥", AppTheme.AccentPrimary, _lblTotalCustomers);

        _lblTotalOrders = new Label();
        var cardOrders = BuildStatCard("Total Orders", "🛍️", Color.FromArgb(14, 165, 233), _lblTotalOrders);

        _lblTotalPurchases = new Label();
        var cardRevenue = BuildStatCard("Total Spent", "💰", AppTheme.AccentSuccess, _lblTotalPurchases);

        _lblWhatsAppReady = new Label();
        var cardWhatsApp = BuildStatCard("WhatsApp Active", "💬", Color.FromArgb(16, 185, 129), _lblWhatsAppReady);

        tblKpi.Controls.Add(cardTotal, 0, 0);
        tblKpi.Controls.Add(cardOrders, 1, 0);
        tblKpi.Controls.Add(cardRevenue, 2, 0);
        tblKpi.Controls.Add(cardWhatsApp, 3, 0);

        // ── 3. Search & Filter Bar ───────────────────────────────────
        var filterPanel = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 6) };

        _cmbFilter = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = 150,
            Font = AppTheme.FontBody,
            Location = new Point(0, 4)
        };
        _cmbFilter.Items.AddRange(new object[] { "All Customers", "Top Spenders", "With WhatsApp", "Active Only", "Inactive Only" });
        _cmbFilter.SelectedIndex = 0;
        _cmbFilter.SelectedIndexChanged += (s, e) => FilterGrid();

        _txtSearch = new TextBox { Width = 280, Font = AppTheme.FontBody };
        var pnlSearch = AppTheme.WrapInputPanel(_txtSearch, "🔍 Search by name, phone, email, address...");
        pnlSearch.Location = new Point(160, 2);
        pnlSearch.Width = 320;
        _txtSearch.TextChanged += (s, e) => FilterGrid();

        var btnRefresh = new Button
        {
            Text = "🔄 Refresh",
            Width = 100,
            Height = 40,
            Location = new Point(490, 2)
        };
        AppTheme.StyleSecondaryButton(btnRefresh);
        btnRefresh.Click += async (s, e) => await LoadCustomersAsync();

        filterPanel.Controls.Add(_cmbFilter);
        filterPanel.Controls.Add(pnlSearch);
        filterPanel.Controls.Add(btnRefresh);

        // ── 4. DataGridView ──────────────────────────────────────────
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
            RowTemplate = { Height = 42 },
            ColumnHeadersHeight = 42,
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

        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Id", HeaderText = "ID", FillWeight = 40, Visible = false });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Name", HeaderText = "Customer Name", FillWeight = 160 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Phone", HeaderText = "Phone / WhatsApp", FillWeight = 130 });

        var colWhatsApp = new DataGridViewButtonColumn
        {
            Name = "ColWhatsApp",
            HeaderText = "WhatsApp",
            Text = "💬 Chat",
            UseColumnTextForButtonValue = true,
            FillWeight = 80,
            FlatStyle = FlatStyle.Flat
        };
        _grid.Columns.Add(colWhatsApp);

        var colLedger = new DataGridViewButtonColumn
        {
            Name = "ColLedger",
            HeaderText = "Ledger",
            Text = "📒 Ledger",
            UseColumnTextForButtonValue = true,
            FillWeight = 85,
            FlatStyle = FlatStyle.Flat
        };
        _grid.Columns.Add(colLedger);

        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "TotalOrders", HeaderText = "Orders", FillWeight = 65 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "TotalPurchases", HeaderText = "Total Spent", FillWeight = 115 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "LastOrderDate", HeaderText = "Last Order", FillWeight = 90 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Email", HeaderText = "Email", FillWeight = 120 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Address", HeaderText = "Address", FillWeight = 120 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Status", HeaderText = "Status", FillWeight = 70 });

        _grid.CellFormatting += Grid_CellFormatting;
        _grid.CellClick += Grid_CellClick;
        _grid.CellDoubleClick += (s, e) => BtnEdit_Click(s, e);

        // ── 5. Action Buttons Bar ────────────────────────────────────
        var actionPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            Padding = new Padding(0, 6, 0, 0)
        };

        var btnAdd = new Button { Text = "＋ Add Customer", Width = 145, Height = 38 };
        AppTheme.StylePrimaryButton(btnAdd);
        btnAdd.Click += BtnAdd_Click;

        var btnLedger = new Button { Text = "📒 View Ledger", Width = 140, Height = 38 };
        AppTheme.StyleCustomColorButton(btnLedger, Color.FromArgb(79, 70, 229));
        btnLedger.Click += (s, e) =>
        {
            int? customerId = null;
            if (_grid.CurrentRow != null && _grid.CurrentRow.Cells["Id"].Value != null)
            {
                customerId = Convert.ToInt32(_grid.CurrentRow.Cells["Id"].Value);
            }
            using var ledgerForm = new CustomerLedgerForm(_serviceProvider, customerId);
            ledgerForm.ShowDialog(this);
        };

        var btnEdit = new Button { Text = "✏ Edit Details", Width = 130, Height = 38 };
        AppTheme.StyleSecondaryButton(btnEdit);
        btnEdit.Click += BtnEdit_Click;

        var btnWhatsApp = new Button { Text = "💬 WhatsApp", Width = 130, Height = 38 };
        AppTheme.StyleCustomColorButton(btnWhatsApp, Color.FromArgb(16, 185, 129));
        btnWhatsApp.Click += BtnWhatsApp_Click;

        var btnToggleStatus = new Button { Text = "🔄 Toggle Status", Width = 135, Height = 38 };
        AppTheme.StyleSecondaryButton(btnToggleStatus);
        btnToggleStatus.Click += async (s, e) => await BtnToggleStatusAsync();

        var btnPermanentDelete = new Button { Text = "🗑 Permanent Delete", Width = 165, Height = 38 };
        AppTheme.StyleDangerButton(btnPermanentDelete);
        btnPermanentDelete.Click += async (s, e) => await BtnPermanentDeleteAsync();

        actionPanel.Controls.Add(btnAdd);
        actionPanel.Controls.Add(btnLedger);
        actionPanel.Controls.Add(btnEdit);
        actionPanel.Controls.Add(btnWhatsApp);
        actionPanel.Controls.Add(btnToggleStatus);
        actionPanel.Controls.Add(btnPermanentDelete);

        rootTable.Controls.Add(headerPanel, 0, 0);
        rootTable.Controls.Add(tblKpi, 0, 1);
        rootTable.Controls.Add(filterPanel, 0, 2);
        rootTable.Controls.Add(_grid, 0, 3);
        rootTable.Controls.Add(actionPanel, 0, 4);

        Controls.Add(rootTable);

        Shown += async (s, e) => await LoadCustomersAsync();
    }

    private static Panel BuildStatCard(string title, string icon, Color accent, Label valLabel)
    {
        var card = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.BackgroundCard,
            Margin = new Padding(0, 0, 8, 0)
        };

        card.Paint += (s, e) =>
        {
            using var accentBrush = new SolidBrush(accent);
            e.Graphics.FillRectangle(accentBrush, 0, 0, 4, card.Height);

            using var borderPen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(borderPen, 0, 0, card.Width - 1, card.Height - 1);
        };

        valLabel.Text = "0";
        valLabel.Font = new Font("Segoe UI", 12.5f, FontStyle.Bold);
        valLabel.ForeColor = accent;
        valLabel.Location = new Point(12, 8);
        valLabel.AutoSize = true;

        var lblTitle = new Label
        {
            Text = $"{icon}  {title}",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            Location = new Point(12, 34),
            AutoSize = true
        };

        card.Controls.Add(valLabel);
        card.Controls.Add(lblTitle);
        return card;
    }

    private void Grid_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex < 0 || e.RowIndex >= _grid.Rows.Count) return;

        if (e.ColumnIndex == _grid.Columns["TotalPurchases"].Index && e.Value != null)
        {
            e.CellStyle!.Font = AppTheme.FontBodyBold;
            e.CellStyle.ForeColor = AppTheme.AccentSuccess;
        }
        else if (e.ColumnIndex == _grid.Columns["TotalOrders"].Index && e.Value != null)
        {
            e.CellStyle!.Alignment = DataGridViewContentAlignment.MiddleCenter;
        }
        else if (e.ColumnIndex == _grid.Columns["Status"].Index && e.Value != null)
        {
            string status = e.Value.ToString() ?? "";
            e.CellStyle!.Font = AppTheme.FontBodyBold;
            e.CellStyle.ForeColor = status.Equals("Active", StringComparison.OrdinalIgnoreCase)
                ? AppTheme.AccentSuccess
                : AppTheme.AccentDanger;
        }
    }

    private void Grid_CellClick(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0 || e.ColumnIndex < 0) return;

        if (_grid.Columns[e.ColumnIndex].Name == "ColWhatsApp")
        {
            var name = (string)_grid.Rows[e.RowIndex].Cells["Name"].Value;
            var phone = _grid.Rows[e.RowIndex].Cells["Phone"].Value?.ToString();

            if (string.IsNullOrWhiteSpace(phone) || phone == "—")
            {
                UIHelper.ShowWarning($"Customer '{name}' does not have a phone number registered.");
                return;
            }

            using var dlg = new CustomerWhatsAppDialog(name, phone);
            dlg.ShowDialog(this);
        }
        else if (_grid.Columns[e.ColumnIndex].Name == "ColLedger")
        {
            int customerId = Convert.ToInt32(_grid.Rows[e.RowIndex].Cells["Id"].Value);
            using var ledgerForm = new CustomerLedgerForm(_serviceProvider, customerId);
            ledgerForm.ShowDialog(this);
        }
    }

    public async Task LoadCustomersAsync()
    {
        if (_isLoading) return;
        _isLoading = true;

        try
        {
            _allCustomers = (await _customerService.GetAllAsync(includeInactive: true)).ToList();

            if (IsHandleCreated && InvokeRequired)
            {
                Invoke(new Action(FilterGrid));
            }
            else
            {
                FilterGrid();
            }
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Failed to load customers: {ex.Message}");
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void FilterGrid()
    {
        void Populate()
        {
            var term = _txtSearch?.Text?.Trim().ToLower() ?? "";
            var filterType = _cmbFilter?.SelectedIndex ?? 0;

            var filtered = _allCustomers.AsEnumerable();

            if (!string.IsNullOrEmpty(term))
            {
                filtered = filtered.Where(c =>
                    c.Name.ToLower().Contains(term) ||
                    (c.Phone?.ToLower().Contains(term) ?? false) ||
                    (c.Email?.ToLower().Contains(term) ?? false) ||
                    (c.Address?.ToLower().Contains(term) ?? false)
                );
            }

            if (filterType == 1) // Top Spenders
            {
                filtered = filtered.Where(c => c.TotalPurchases >= 5000).OrderByDescending(c => c.TotalPurchases);
            }
            else if (filterType == 2) // With WhatsApp
            {
                filtered = filtered.Where(c => !string.IsNullOrWhiteSpace(c.Phone));
            }
            else if (filterType == 3) // Active Only
            {
                filtered = filtered.Where(c => c.IsActive);
            }
            else if (filterType == 4) // Inactive Only
            {
                filtered = filtered.Where(c => !c.IsActive);
            }

            var list = filtered.ToList();

            _grid.Rows.Clear();
            foreach (var c in list)
            {
                _grid.Rows.Add(
                    c.Id,
                    c.Name,
                    string.IsNullOrWhiteSpace(c.Phone) ? "—" : c.Phone,
                    "💬 Chat",
                    "📒 Ledger",
                    c.TotalOrders.ToString("N0"),
                    c.FormattedTotalPurchases,
                    c.FormattedLastOrder,
                    string.IsNullOrWhiteSpace(c.Email) ? "—" : c.Email,
                    string.IsNullOrWhiteSpace(c.Address) ? "—" : c.Address,
                    c.IsActive ? "Active" : "Inactive"
                );
            }

            _lblTotalCustomers.Text = _allCustomers.Count(c => c.IsActive).ToString("N0");
            _lblTotalOrders.Text = _allCustomers.Where(c => c.IsActive).Sum(c => c.TotalOrders).ToString("N0");
            _lblTotalPurchases.Text = UIHelper.FormatCurrency(_allCustomers.Where(c => c.IsActive).Sum(c => c.TotalPurchases));
            _lblWhatsAppReady.Text = _allCustomers.Count(c => c.IsActive && !string.IsNullOrWhiteSpace(c.Phone)).ToString("N0");
            _grid.Refresh();
        }

        if (InvokeRequired)
        {
            Invoke(new Action(Populate));
        }
        else
        {
            Populate();
        }
    }

    private void BtnAdd_Click(object? sender, EventArgs e)
    {
        using var dlg = new CustomerEditForm(_serviceProvider);
        if (dlg.ShowDialog(this) == DialogResult.OK)
            _ = LoadCustomersAsync();
    }

    private void BtnEdit_Click(object? sender, EventArgs e)
    {
        if (_grid.CurrentRow is null)
        {
            UIHelper.ShowWarning("Please select a customer to edit.");
            return;
        }
        var id = (int)_grid.CurrentRow.Cells["Id"].Value;
        using var dlg = new CustomerEditForm(_serviceProvider, id);
        if (dlg.ShowDialog(this) == DialogResult.OK)
            _ = LoadCustomersAsync();
    }

    private void BtnWhatsApp_Click(object? sender, EventArgs e)
    {
        if (_grid.CurrentRow is null)
        {
            UIHelper.ShowWarning("Please select a customer to contact on WhatsApp.");
            return;
        }

        var name = (string)_grid.CurrentRow.Cells["Name"].Value;
        var phone = _grid.CurrentRow.Cells["Phone"].Value?.ToString();

        if (string.IsNullOrWhiteSpace(phone) || phone == "—")
        {
            UIHelper.ShowWarning($"Customer '{name}' does not have a phone number registered.");
            return;
        }

        using var dlg = new CustomerWhatsAppDialog(name, phone);
        dlg.ShowDialog(this);
    }

    private async Task BtnToggleStatusAsync()
    {
        if (_grid.CurrentRow is null)
        {
            UIHelper.ShowWarning("Please select a customer to change status.");
            return;
        }
        var id = (int)_grid.CurrentRow.Cells["Id"].Value;
        var name = (string)_grid.CurrentRow.Cells["Name"].Value;
        var status = _grid.CurrentRow.Cells["Status"].Value?.ToString() ?? "";
        bool isActive = status.Equals("Active", StringComparison.OrdinalIgnoreCase);

        string actionName = isActive ? "deactivate" : "activate";
        if (!UIHelper.Confirm($"Are you sure you want to {actionName} customer '{name}'?", $"{char.ToUpper(actionName[0]) + actionName.Substring(1)} Customer")) return;

        try
        {
            await _customerService.ToggleStatusAsync(id);
            UIHelper.ShowSuccess($"Customer '{name}' is now {(isActive ? "Inactive" : "Active")}.");
            await LoadCustomersAsync();
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Action failed: {ex.Message}");
        }
    }

    private async Task BtnPermanentDeleteAsync()
    {
        if (_grid.CurrentRow is null)
        {
            UIHelper.ShowWarning("Please select a customer to permanently delete.");
            return;
        }
        var id = (int)_grid.CurrentRow.Cells["Id"].Value;
        var name = (string)_grid.CurrentRow.Cells["Name"].Value;

        if (!UIHelper.Confirm($"⚠️ Are you sure you want to PERMANENTLY DELETE customer '{name}' from the database?\n\nThis action cannot be undone. Sales receipts and history will remain intact.", "Permanent Delete Customer"))
        {
            return;
        }

        try
        {
            await _customerService.PermanentDeleteAsync(id);
            UIHelper.ShowSuccess($"Customer '{name}' was permanently deleted.");
            await LoadCustomersAsync();
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Failed to permanently delete customer: {ex.Message}");
        }
    }
}
