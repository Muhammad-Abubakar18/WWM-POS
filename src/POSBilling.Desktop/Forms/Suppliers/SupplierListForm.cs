using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using POSBilling.Business.DTOs;
using POSBilling.Business.Interfaces;
using POSBilling.Desktop.Helpers;
using Microsoft.Extensions.DependencyInjection;

namespace POSBilling.Desktop.Forms.Suppliers;

public sealed class SupplierListForm : Form
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ISupplierService _supplierService;

    private TextBox _txtSearch = null!;
    private DataGridView _gridSuppliers = null!;
    private Label _lblTotalCount = null!;
    private Label _lblTotalAmount = null!;
    private Label _lblTotalPaid = null!;
    private Label _lblTotalPending = null!;
    private Label _lblAlertsCount = null!;
    private List<SupplierDto> _allSuppliers = new();
    private bool _isLoading = false;

    public SupplierListForm(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
        _supplierService = serviceProvider.GetRequiredService<ISupplierService>();

        InitializeComponent();
    }

    private void InitializeComponent()
    {
        Text = "Walk & Wear Mall — Supplier & Procurement Management";
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(1220, 740);
        MinimumSize = new Size(1024, 640);
        BackColor = AppTheme.BackgroundDark;
        ForeColor = AppTheme.TextPrimary;
        Font = AppTheme.FontBody;

        var rootTable = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            BackColor = AppTheme.BackgroundDark,
            Padding = new Padding(16),
            Margin = new Padding(0)
        };
        rootTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 55F)); // Row 0: Header
        rootTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 74F)); // Row 1: KPI Stats & Filters
        rootTable.RowStyles.Add(new RowStyle(SizeType.Percent, 100F)); // Row 2: DataGrid
        rootTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 52F)); // Row 3: Action Buttons

        // ── 1. Header Panel ──────────────────────────────────────────
        var header = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 6) };
        var lblTitle = new Label
        {
            Text = "🚚 Supplier & Accounts Payable Management",
            Font = AppTheme.FontTitle,
            ForeColor = AppTheme.TextPrimary,
            Location = new Point(0, 0),
            AutoSize = true
        };
        var lblSubtitle = new Label
        {
            Text = "Manage supplier details, total business amount, paid cash, remaining balances, and payment due dates.",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            Location = new Point(0, 32),
            AutoSize = true
        };
        header.Controls.Add(lblTitle);
        header.Controls.Add(lblSubtitle);

        // ── 2. KPI Stats & Filter Toolbar ────────────────────────────
        var toolContainer = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 8) };

        _lblTotalCount = new Label();
        var cardTotal = BuildStatCard("Suppliers", "🚚", AppTheme.AccentPrimary, _lblTotalCount);
        cardTotal.Location = new Point(0, 0);
        cardTotal.Size = new Size(120, 66);

        _lblTotalAmount = new Label();
        var cardTotalAmount = BuildStatCard("Total Amount", "📦", AppTheme.AccentPrimary, _lblTotalAmount);
        cardTotalAmount.Location = new Point(130, 0);
        cardTotalAmount.Size = new Size(155, 66);

        _lblTotalPaid = new Label();
        var cardPaid = BuildStatCard("Total Paid", "💳", AppTheme.AccentSuccess, _lblTotalPaid);
        cardPaid.Location = new Point(295, 0);
        cardPaid.Size = new Size(155, 66);

        _lblTotalPending = new Label();
        var cardPending = BuildStatCard("Remaining Amount", "⏳", AppTheme.AccentDanger, _lblTotalPending);
        cardPending.Location = new Point(460, 0);
        cardPending.Size = new Size(160, 66);

        _lblAlertsCount = new Label();
        var cardAlerts = BuildStatCard("Due Soon / Overdue", "⚠️", AppTheme.AccentWarning, _lblAlertsCount);
        cardAlerts.Location = new Point(630, 0);
        cardAlerts.Size = new Size(150, 66);

        // Search & Refresh (Right)
        var pnlRight = new FlowLayoutPanel
        {
            Location = new Point(790, 8),
            Height = 56,
            FlowDirection = FlowDirection.LeftToRight,
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            AutoSize = true
        };

        _txtSearch = new TextBox { Width = 230, Font = AppTheme.FontBody };
        var pnlSearch = AppTheme.WrapInputPanel(_txtSearch, "🔍 Search supplier, phone...");
        pnlSearch.Width = 230;
        _txtSearch.TextChanged += (s, e) => FilterSuppliers();

        var btnRefresh = new Button { Text = "🔄 Refresh", Width = 95, Height = 40 };
        AppTheme.StyleSecondaryButton(btnRefresh);
        btnRefresh.Click += async (s, e) => await LoadSuppliersAsync();

        pnlRight.Controls.Add(pnlSearch);
        pnlRight.Controls.Add(btnRefresh);

        toolContainer.Controls.Add(cardTotal);
        toolContainer.Controls.Add(cardTotalAmount);
        toolContainer.Controls.Add(cardPaid);
        toolContainer.Controls.Add(cardPending);
        toolContainer.Controls.Add(cardAlerts);
        toolContainer.Controls.Add(pnlRight);

        // ── 3. DataGridView ──────────────────────────────────────────
        _gridSuppliers = new DataGridView
        {
            Dock = DockStyle.Fill,
            BackgroundColor = AppTheme.BackgroundCard,
            BorderStyle = BorderStyle.None,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            AutoGenerateColumns = false,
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

        SetupGridColumns();
        _gridSuppliers.CellFormatting += GridSuppliers_CellFormatting;
        _gridSuppliers.CellContentClick += GridSuppliers_CellContentClick;
        _gridSuppliers.CellDoubleClick += async (_, __) => await EditSelectedAsync();

        // ── 4. Action Buttons Bar ────────────────────────────────────
        var actionBar = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            Padding = new Padding(0, 6, 0, 0)
        };

        var btnAdd = new Button { Text = "＋ Add Supplier", Width = 145, Height = 38 };
        AppTheme.StylePrimaryButton(btnAdd);
        btnAdd.Click += async (_, __) => await OpenEditorAsync();

        var btnEdit = new Button { Text = "✏ Edit Supplier", Width = 135, Height = 38 };
        AppTheme.StyleSecondaryButton(btnEdit);
        btnEdit.Click += async (_, __) => await EditSelectedAsync();

        var btnToggleStatus = new Button { Text = "Toggle Status", Width = 130, Height = 38 };
        AppTheme.StyleSecondaryButton(btnToggleStatus);
        btnToggleStatus.Click += async (_, __) => await ToggleSelectedStatusAsync();

        var btnLedger = new Button { Text = "📒 Vendor Ledger", Width = 148, Height = 38 };
        AppTheme.StylePrimaryButton(btnLedger);
        btnLedger.Click += (_, __) => OpenSelectedVendorLedger();

        var btnDelete = new Button { Text = "🗑 Delete Supplier", Width = 140, Height = 38 };
        AppTheme.StyleDangerButton(btnDelete);
        btnDelete.Click += async (_, __) => await DeleteSelectedAsync();

        actionBar.Controls.Add(btnAdd);
        actionBar.Controls.Add(btnEdit);
        actionBar.Controls.Add(btnLedger);
        actionBar.Controls.Add(btnToggleStatus);
        actionBar.Controls.Add(btnDelete);

        rootTable.Controls.Add(header, 0, 0);
        rootTable.Controls.Add(toolContainer, 0, 1);
        rootTable.Controls.Add(_gridSuppliers, 0, 2);
        rootTable.Controls.Add(actionBar, 0, 3);

        Controls.Add(rootTable);
    }

    private static Panel BuildStatCard(string title, string icon, Color accent, Label valLabel)
    {
        var card = new Panel
        {
            BackColor = AppTheme.BackgroundCard,
            Margin = new Padding(0, 0, 10, 0)
        };

        card.Paint += (s, e) =>
        {
            using var accentBrush = new SolidBrush(accent);
            e.Graphics.FillRectangle(accentBrush, 0, 0, 4, card.Height);

            using var borderPen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(borderPen, 0, 0, card.Width - 1, card.Height - 1);
        };

        valLabel.Text = "0";
        valLabel.Font = new Font("Segoe UI", 12f, FontStyle.Bold);
        valLabel.ForeColor = accent;
        valLabel.Location = new Point(12, 10);
        valLabel.AutoSize = true;

        var lblTitle = new Label
        {
            Text = $"{icon}  {title}",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            Location = new Point(12, 38),
            AutoSize = true
        };

        card.Controls.Add(valLabel);
        card.Controls.Add(lblTitle);
        return card;
    }

    private void SetupGridColumns()
    {
        _gridSuppliers.Columns.Clear();

        _gridSuppliers.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "Name",
            HeaderText = "Supplier Name",
            DataPropertyName = "Name",
            FillWeight = 135
        });

        _gridSuppliers.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "SupplierOf",
            HeaderText = "Supplier Of",
            DataPropertyName = "SupplierOfDisplay",
            FillWeight = 120
        });

        _gridSuppliers.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "Phone",
            HeaderText = "Phone / Contact",
            DataPropertyName = "PhoneDisplay",
            FillWeight = 100
        });

        _gridSuppliers.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "TotalAmount",
            HeaderText = "Total Amount",
            DataPropertyName = "TotalAmountFormatted",
            FillWeight = 110
        });

        _gridSuppliers.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "TotalPaid",
            HeaderText = "Total Paid",
            DataPropertyName = "TotalPaidAmountFormatted",
            FillWeight = 110
        });

        _gridSuppliers.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "TotalPending",
            HeaderText = "Remaining Amount",
            DataPropertyName = "TotalPendingAmountFormatted",
            FillWeight = 115
        });

        _gridSuppliers.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "DueDate",
            HeaderText = "Due Date",
            DataPropertyName = "DueDateFormatted",
            FillWeight = 95
        });

        _gridSuppliers.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "AlertStatus",
            HeaderText = "Payment Due Alert",
            DataPropertyName = "AlertStatusText",
            FillWeight = 115
        });

        var colClear = new DataGridViewButtonColumn
        {
            Name = "ColClear",
            HeaderText = "Action",
            Text = "💳 Clear / Pay",
            UseColumnTextForButtonValue = true,
            AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
            Width = 125
        };
        _gridSuppliers.Columns.Add(colClear);

        var colEdit = new DataGridViewButtonColumn
        {
            Name = "ColEdit",
            HeaderText = "Edit",
            Text = "✏️ Edit",
            UseColumnTextForButtonValue = true,
            AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
            Width = 80
        };
        _gridSuppliers.Columns.Add(colEdit);

        var colDelete = new DataGridViewButtonColumn
        {
            Name = "ColDelete",
            HeaderText = "Delete",
            Text = "❌ Delete",
            UseColumnTextForButtonValue = true,
            AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
            Width = 85
        };
        _gridSuppliers.Columns.Add(colDelete);
    }

    private void GridSuppliers_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex < 0 || e.RowIndex >= _gridSuppliers.Rows.Count) return;

        var row = _gridSuppliers.Rows[e.RowIndex];
        if (row.DataBoundItem == null) return;

        dynamic item = row.DataBoundItem;
        bool isAlert = item.IsPaymentAlertTriggered;

        if (e.ColumnIndex == _gridSuppliers.Columns["TotalAmount"].Index)
        {
            e.CellStyle!.Font = AppTheme.FontBodyBold;
            e.CellStyle.ForeColor = AppTheme.AccentPrimary;
        }
        else if (e.ColumnIndex == _gridSuppliers.Columns["TotalPending"].Index)
        {
            e.CellStyle!.Font = AppTheme.FontBodyBold;
            e.CellStyle.ForeColor = AppTheme.AccentDanger;
        }
        else if (e.ColumnIndex == _gridSuppliers.Columns["TotalPaid"].Index)
        {
            e.CellStyle!.Font = AppTheme.FontBodyBold;
            e.CellStyle.ForeColor = AppTheme.AccentSuccess;
        }
        else if (e.ColumnIndex == _gridSuppliers.Columns["AlertStatus"].Index && isAlert)
        {
            e.CellStyle!.Font = AppTheme.FontBodyBold;
            e.CellStyle.ForeColor = AppTheme.AccentDanger;
        }
    }

    public async Task LoadSuppliersAsync()
    {
        if (_isLoading) return;
        _isLoading = true;

        try
        {
            using var scope = _serviceProvider.CreateScope();
            var supplierService = scope.ServiceProvider.GetRequiredService<ISupplierService>();
            _allSuppliers = (await supplierService.GetAllAsync()).ToList();

            if (IsHandleCreated && InvokeRequired)
            {
                Invoke(new Action(FilterSuppliers));
            }
            else
            {
                FilterSuppliers();
            }
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Error loading suppliers: {ex.Message}");
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void FilterSuppliers()
    {
        void Populate()
        {
            var searchText = _txtSearch?.Text?.Trim().ToLower() ?? "";

            var filtered = string.IsNullOrEmpty(searchText)
                ? _allSuppliers
                : _allSuppliers.Where(s =>
                    s.Name.ToLower().Contains(searchText) ||
                    (s.SupplierOf?.ToLower().Contains(searchText) ?? false) ||
                    (s.Phone?.ToLower().Contains(searchText) ?? false) ||
                    (s.Address?.ToLower().Contains(searchText) ?? false)
                ).ToList();

            var list = filtered.Select(s => new
            {
                s.Id,
                s.Name,
                SupplierOfDisplay = string.IsNullOrWhiteSpace(s.SupplierOf) ? "—" : s.SupplierOf,
                PhoneDisplay = string.IsNullOrWhiteSpace(s.Phone) ? "—" : s.Phone,
                s.TotalAmountFormatted,
                s.TotalPaidAmountFormatted,
                s.TotalPendingAmountFormatted,
                s.DueDateFormatted,
                s.AlertStatusText,
                s.IsPaymentAlertTriggered,
                OriginalSupplier = s
            }).ToList();

            _gridSuppliers.DataSource = list;

            decimal totalAmount = _allSuppliers.Sum(s => s.TotalAmount);
            decimal totalPaid = _allSuppliers.Sum(s => s.TotalPaidAmount);
            decimal totalPending = _allSuppliers.Sum(s => s.TotalPendingAmount);
            int alertCount = _allSuppliers.Count(s => s.IsPaymentAlertTriggered);

            _lblTotalCount.Text = _allSuppliers.Count.ToString("N0");
            _lblTotalAmount.Text = UIHelper.FormatCurrency(totalAmount);
            _lblTotalPaid.Text = UIHelper.FormatCurrency(totalPaid);
            _lblTotalPending.Text = UIHelper.FormatCurrency(totalPending);
            _lblAlertsCount.Text = alertCount.ToString("N0");
            _gridSuppliers.Refresh();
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

    private async Task OpenEditorAsync(SupplierDto? existingSupplier = null)
    {
        using var editor = new SupplierEditForm(existingSupplier);
        if (editor.ShowDialog(this) == DialogResult.OK)
        {
            try
            {
                using var scope = _serviceProvider.CreateScope();
                var supplierService = scope.ServiceProvider.GetRequiredService<ISupplierService>();

                if (existingSupplier == null)
                {
                    await supplierService.CreateAsync(editor.SupplierDto);
                    UIHelper.ShowSuccess($"Supplier '{editor.SupplierDto.Name}' created successfully!");
                }
                else
                {
                    await supplierService.UpdateAsync(editor.SupplierDto);
                    UIHelper.ShowSuccess($"Supplier '{editor.SupplierDto.Name}' updated successfully!");
                }
                await LoadSuppliersAsync();
            }
            catch (Exception ex)
            {
                UIHelper.ShowWarning(ex.Message);
            }
        }
    }

    private async Task EditSelectedAsync()
    {
        if (_gridSuppliers.SelectedRows.Count == 0)
        {
            UIHelper.ShowWarning("Please select a supplier to edit.");
            return;
        }

        dynamic item = _gridSuppliers.SelectedRows[0].DataBoundItem;
        SupplierDto supplier = item.OriginalSupplier;
        await OpenEditorAsync(supplier);
    }

    private void OpenSelectedVendorLedger()
    {
        int? supplierId = null;
        if (_gridSuppliers.SelectedRows.Count > 0 && _gridSuppliers.SelectedRows[0].DataBoundItem != null)
        {
            dynamic item = _gridSuppliers.SelectedRows[0].DataBoundItem;
            SupplierDto? supplier = item?.OriginalSupplier as SupplierDto;
            supplierId = supplier?.Id;
        }

        using var ledgerForm = new VendorLedgerForm(_serviceProvider, supplierId);
        ledgerForm.ShowDialog(this);
        _ = LoadSuppliersAsync();
    }

    private async Task ToggleSelectedStatusAsync()
    {
        if (_gridSuppliers.SelectedRows.Count == 0)
        {
            UIHelper.ShowWarning("Please select a supplier.");
            return;
        }

        dynamic item = _gridSuppliers.SelectedRows[0].DataBoundItem;
        SupplierDto supplier = item.OriginalSupplier;

        using var scope = _serviceProvider.CreateScope();
        var supplierService = scope.ServiceProvider.GetRequiredService<ISupplierService>();
        await supplierService.ToggleStatusAsync(supplier.Id);
        await LoadSuppliersAsync();
    }

    private async Task DeleteSelectedAsync()
    {
        if (_gridSuppliers.SelectedRows.Count == 0)
        {
            UIHelper.ShowWarning("Please select a supplier to delete.");
            return;
        }

        dynamic item = _gridSuppliers.SelectedRows[0].DataBoundItem;
        SupplierDto supplier = item.OriginalSupplier;
        await DeleteSupplierDirectAsync(supplier);
    }

    private async void GridSuppliers_CellContentClick(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0 || e.ColumnIndex < 0) return;

        var row = _gridSuppliers.Rows[e.RowIndex];
        if (row?.DataBoundItem == null) return;

        string colName = _gridSuppliers.Columns[e.ColumnIndex].Name;
        dynamic item = row.DataBoundItem;
        SupplierDto? supplier = item?.OriginalSupplier as SupplierDto;
        if (supplier == null) return;

        if (colName == "ColClear")
        {
            await ClearSupplierBalanceAsync(supplier);
        }
        else if (colName == "ColEdit")
        {
            await OpenEditorAsync(supplier);
        }
        else if (colName == "ColDelete")
        {
            await DeleteSupplierDirectAsync(supplier);
        }
    }

    private async Task ClearSupplierBalanceAsync(SupplierDto supplier)
    {
        if (supplier.TotalPendingAmount <= 0)
        {
            UIHelper.ShowWarning($"Supplier '{supplier.Name}' already has 0 pending balance.");
            return;
        }

        using var dlg = new SupplierPaymentDialog(supplier.Name, supplier.TotalAmount, supplier.TotalPaidAmount, supplier.TotalPendingAmount);
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            decimal paidAmount = dlg.AmountToPay;
            decimal remainingAmount = Math.Max(0, supplier.TotalPendingAmount - paidAmount);

            supplier.TotalPaidAmount += paidAmount;
            supplier.TotalPendingAmount = remainingAmount;
            
            if (remainingAmount == 0)
            {
                supplier.DueDate = null;
            }

            string status = remainingAmount == 0 
                ? "Fully Cleared" 
                : "Partially Cleared";

            using var scope = _serviceProvider.CreateScope();
            var supplierService = scope.ServiceProvider.GetRequiredService<ISupplierService>();

            // 1. Update Supplier
            await supplierService.UpdateAsync(supplier);

            // 2. Record History Entry with TotalAmount, ClearedAmount, RemainingAmount, TotalPaidAmount, ReceivedBy
            await supplierService.RecordClearHistoryAsync(new SupplierHistoryDto
            {
                SupplierId = supplier.Id,
                SupplierName = supplier.Name,
                SupplierOf = supplier.SupplierOf,
                Phone = supplier.Phone,
                TotalAmount = supplier.TotalAmount,
                ClearedAmount = paidAmount,
                RemainingAmount = remainingAmount,
                TotalPaidAmount = supplier.TotalPaidAmount,
                ReceivedBy = dlg.ReceivedBy,
                ClearedAt = DateTime.Now,
                Status = status
            });

            UIHelper.ShowSuccess($"Payment of PKR {paidAmount:N0} received by '{dlg.ReceivedBy}' for supplier '{supplier.Name}' recorded successfully! Remaining balance: PKR {remainingAmount:N0}.");
            await LoadSuppliersAsync();
        }
    }

    private async Task DeleteSupplierDirectAsync(SupplierDto supplier)
    {
        // Business Rule: If supplier is partially paid / has pending balance, they can't be deleted. Only fully cleared can be deleted.
        if (supplier.TotalPendingAmount > 0)
        {
            UIHelper.ShowWarning($"Cannot delete supplier '{supplier.Name}'.\n\nThere is an outstanding pending balance of {UIHelper.FormatCurrency(supplier.TotalPendingAmount)}.\n\nOnly fully cleared suppliers (0 pending balance) can be deleted from the system.");
            return;
        }

        if (UIHelper.Confirm($"Are you sure you want to delete supplier '{supplier.Name}'? This action cannot be undone."))
        {
            try
            {
                using var scope = _serviceProvider.CreateScope();
                var supplierService = scope.ServiceProvider.GetRequiredService<ISupplierService>();
                await supplierService.DeleteAsync(supplier.Id);
                UIHelper.ShowSuccess($"Supplier '{supplier.Name}' deleted successfully.");
                await LoadSuppliersAsync();
            }
            catch (Exception ex)
            {
                UIHelper.ShowError($"Delete failed: {ex.Message}");
            }
        }
    }
}
