using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Threading.Tasks;
using System.Windows.Forms;
using POSBilling.Business.Interfaces;
using POSBilling.Desktop.Helpers;

namespace POSBilling.Desktop.Forms.Sales;

public sealed class CleanupHistoryDialog : Form
{
    private readonly ISaleService _saleService;

    // Controls
    private ComboBox _cmbPeriod = null!;
    private DateTimePicker _dtCutoff = null!;
    private Label _lblCutoffDisplay = null!;
    private Label _lblEligibleCount = null!;
    private Label _lblEligibleRevenue = null!;
    private Label _lblPreservedCount = null!;
    private CheckBox _chkCreateBackup = null!;
    private Button _btnConfirm = null!;
    private Button _btnCancel = null!;

    public bool HasDeleted { get; private set; } = false;

    public CleanupHistoryDialog(ISaleService saleService)
    {
        _saleService = saleService;
        InitializeComponent();
        Shown += async (s, e) => await RefreshPreviewAsync();
    }

    private void InitializeComponent()
    {
        Text = "Cleanup Sales History";
        Size = new Size(680, 660);
        MinimumSize = new Size(640, 620);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = AppTheme.BackgroundDark;
        ForeColor = AppTheme.TextPrimary;
        Font = AppTheme.FontBody;
        DoubleBuffered = true;

        var mainLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 6,
            Padding = new Padding(22, 18, 22, 18),
            BackColor = AppTheme.BackgroundDark
        };
        mainLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 55F));  // 0: Header
        mainLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 105F)); // 1: Period Selection
        mainLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 140F)); // 2: Impact Cards (Delete vs Protected)
        mainLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 55F));  // 3: Stock Integrity Notice
        mainLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 70F));  // 4: Backup Option
        mainLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 55F));  // 5: Action Buttons

        // ═══════════════════════════════════════════════════════════════════
        // 0. HEADER PANEL
        // ═══════════════════════════════════════════════════════════════════
        var pnlHeader = new Panel
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 0, 4)
        };
        var lblTitle = new Label
        {
            Text = "🧹  Cleanup Sales History",
            Font = AppTheme.FontTitle,
            ForeColor = AppTheme.TextPrimary,
            Location = new Point(0, 0),
            AutoSize = true
        };
        var lblSub = new Label
        {
            Text = "Permanently remove old completed sales to free disk space and optimize system speed.",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            Location = new Point(2, 28),
            AutoSize = true
        };
        pnlHeader.Controls.AddRange(new Control[] { lblTitle, lblSub });

        // ═══════════════════════════════════════════════════════════════════
        // 1. RETENTION PERIOD SELECTION PANEL
        // ═══════════════════════════════════════════════════════════════════
        var pnlPeriod = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.BackgroundCard,
            Padding = new Padding(14, 10, 14, 10),
            Margin = new Padding(0, 0, 0, 10)
        };
        pnlPeriod.Paint += (s, e) =>
        {
            using var pen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, pnlPeriod.Width - 1, pnlPeriod.Height - 1);
        };

        var lblSelectPeriod = new Label
        {
            Text = "Select Retention Threshold:",
            Font = AppTheme.FontBodyBold,
            ForeColor = AppTheme.TextPrimary,
            Location = new Point(14, 10),
            AutoSize = true
        };

        var pnlComboRow = new FlowLayoutPanel
        {
            Location = new Point(14, 34),
            Width = 600,
            Height = 36,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Margin = new Padding(0),
            Padding = new Padding(0),
            BackColor = Color.Transparent
        };

        _cmbPeriod = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = AppTheme.FontInput,
            Width = 310,
            Height = 32,
            Margin = new Padding(0, 0, 12, 0)
        };
        _cmbPeriod.Items.AddRange(new string[]
        {
            "Older than 3 Months (Recommended)",
            "Older than 6 Months",
            "Older than 1 Year",
            "Custom Cutoff Date"
        });
        _cmbPeriod.SelectedIndex = 0;

        _dtCutoff = new DateTimePicker
        {
            Format = DateTimePickerFormat.Short,
            Font = AppTheme.FontInput,
            Width = 140,
            Height = 32,
            Visible = false,
            Value = DateTime.Today.AddMonths(-3),
            Margin = new Padding(0)
        };

        pnlComboRow.Controls.Add(_cmbPeriod);
        pnlComboRow.Controls.Add(_dtCutoff);

        _lblCutoffDisplay = new Label
        {
            Text = $"🗓️  Records created before: {DateTime.Today.AddMonths(-3):MMMM dd, yyyy}",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.AccentPrimary,
            Location = new Point(14, 72),
            AutoSize = true
        };

        _cmbPeriod.SelectedIndexChanged += async (s, e) =>
        {
            var today = DateTime.Today;
            switch (_cmbPeriod.SelectedIndex)
            {
                case 0: // 3 Months
                    _dtCutoff.Visible = false;
                    _dtCutoff.Value = today.AddMonths(-3);
                    break;
                case 1: // 6 Months
                    _dtCutoff.Visible = false;
                    _dtCutoff.Value = today.AddMonths(-6);
                    break;
                case 2: // 1 Year
                    _dtCutoff.Visible = false;
                    _dtCutoff.Value = today.AddYears(-1);
                    break;
                case 3: // Custom
                    _dtCutoff.Visible = true;
                    break;
            }
            _lblCutoffDisplay.Text = $"🗓️  Records created before: {_dtCutoff.Value:MMMM dd, yyyy}";
            await RefreshPreviewAsync();
        };

        _dtCutoff.ValueChanged += async (s, e) =>
        {
            _lblCutoffDisplay.Text = $"🗓️  Records created before: {_dtCutoff.Value:MMMM dd, yyyy}";
            await RefreshPreviewAsync();
        };

        pnlPeriod.Controls.AddRange(new Control[] { lblSelectPeriod, pnlComboRow, _lblCutoffDisplay });

        // ═══════════════════════════════════════════════════════════════════
        // 2. LIVE IMPACT CARDS (ELIGIBLE VS PROTECTED)
        // ═══════════════════════════════════════════════════════════════════
        var pnlImpact = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Margin = new Padding(0, 0, 0, 10),
            BackColor = Color.Transparent
        };
        pnlImpact.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        pnlImpact.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        pnlImpact.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        // Card A: Eligible to Delete
        _lblEligibleCount = new Label
        {
            Font = new Font("Segoe UI", 14f, FontStyle.Bold),
            ForeColor = Color.FromArgb(248, 113, 113),
            AutoSize = true,
            Location = new Point(14, 34)
        };
        _lblEligibleRevenue = new Label
        {
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            AutoSize = true,
            Location = new Point(14, 68)
        };
        var lblEligibleSub = new Label
        {
            Text = "Completed, Returned & Cleared sales",
            Font = new Font("Segoe UI", 8.5f),
            ForeColor = AppTheme.TextSecondary,
            AutoSize = true,
            Location = new Point(14, 94)
        };
        var cardDelete = BuildImpactCard("🗑️  Eligible for Deletion", Color.FromArgb(239, 68, 68), new Control[]
        {
            _lblEligibleCount,
            _lblEligibleRevenue,
            lblEligibleSub
        });
        cardDelete.Margin = new Padding(0, 0, 6, 0);

        // Card B: Protected Pending Debt
        _lblPreservedCount = new Label
        {
            Font = new Font("Segoe UI", 14f, FontStyle.Bold),
            ForeColor = AppTheme.AccentSuccess,
            AutoSize = true,
            Location = new Point(14, 34)
        };
        var lblPreservedSub1 = new Label
        {
            Text = "Unpaid customer pending invoices",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            AutoSize = true,
            Location = new Point(14, 68)
        };
        var lblPreservedSub2 = new Label
        {
            Text = "✓ Strictly Protected (0% Debt Risk)",
            Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
            ForeColor = AppTheme.AccentSuccess,
            AutoSize = true,
            Location = new Point(14, 94)
        };
        var cardPreserved = BuildImpactCard("🛡️  Protected (Retained)", AppTheme.AccentSuccess, new Control[]
        {
            _lblPreservedCount,
            lblPreservedSub1,
            lblPreservedSub2
        });
        cardPreserved.Margin = new Padding(6, 0, 0, 0);

        pnlImpact.Controls.Add(cardDelete, 0, 0);
        pnlImpact.Controls.Add(cardPreserved, 1, 0);

        // ═══════════════════════════════════════════════════════════════════
        // 3. INVENTORY INTEGRITY BANNER
        // ═══════════════════════════════════════════════════════════════════
        var pnlStockNotice = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(24, 32, 47),
            Padding = new Padding(12, 8, 12, 8),
            Margin = new Padding(0, 0, 0, 10)
        };
        pnlStockNotice.Paint += (s, e) =>
        {
            using var borderPen = new Pen(Color.FromArgb(51, 65, 85), 1f);
            e.Graphics.DrawRectangle(borderPen, 0, 0, pnlStockNotice.Width - 1, pnlStockNotice.Height - 1);
            using var blueBar = new SolidBrush(Color.FromArgb(56, 189, 248));
            e.Graphics.FillRectangle(blueBar, 0, 0, 4, pnlStockNotice.Height);
        };
        var lblStockText = new Label
        {
            Text = "📦  Inventory Integrity: Current product and variant stock counts will NOT be altered or restocked.",
            Font = new Font("Segoe UI", 9f, FontStyle.Regular),
            ForeColor = Color.FromArgb(226, 232, 240),
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };
        pnlStockNotice.Controls.Add(lblStockText);

        // ═══════════════════════════════════════════════════════════════════
        // 4. BACKUP OPTION PANEL
        // ═══════════════════════════════════════════════════════════════════
        var pnlBackup = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.BackgroundCard,
            Padding = new Padding(14, 10, 14, 10),
            Margin = new Padding(0, 0, 0, 10)
        };
        pnlBackup.Paint += (s, e) =>
        {
            using var pen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, pnlBackup.Width - 1, pnlBackup.Height - 1);
        };

        _chkCreateBackup = new CheckBox
        {
            Text = "Create Automatic Database Backup (.db) before deleting (Recommended)",
            Checked = true,
            Font = AppTheme.FontBodyBold,
            ForeColor = AppTheme.TextPrimary,
            AutoSize = true,
            Location = new Point(14, 10),
            Cursor = Cursors.Hand
        };
        var lblBackupNote = new Label
        {
            Text = "Saves an atomic restore snapshot in your backups directory to ensure complete data safety.",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            Location = new Point(34, 34),
            AutoSize = true
        };
        pnlBackup.Controls.AddRange(new Control[] { _chkCreateBackup, lblBackupNote });

        // ═══════════════════════════════════════════════════════════════════
        // 5. ACTION BUTTONS PANEL
        // ═══════════════════════════════════════════════════════════════════
        var pnlActions = new Panel
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(0)
        };

        _btnConfirm = new Button
        {
            Text = "🗑️  Confirm & Delete History",
            Width = 260,
            Height = 42,
            Location = new Point(0, 4),
            Cursor = Cursors.Hand,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
        };
        AppTheme.StyleDangerButton(_btnConfirm);
        _btnConfirm.Click += async (s, e) => await ExecuteCleanupAsync();

        _btnCancel = new Button
        {
            Text = "Cancel",
            Width = 120,
            Height = 42,
            Location = new Point(275, 4),
            Cursor = Cursors.Hand,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Regular),
            DialogResult = DialogResult.Cancel
        };
        AppTheme.StyleSecondaryButton(_btnCancel);

        pnlActions.Controls.AddRange(new Control[] { _btnConfirm, _btnCancel });

        // Assemble all rows
        mainLayout.Controls.Add(pnlHeader, 0, 0);
        mainLayout.Controls.Add(pnlPeriod, 0, 1);
        mainLayout.Controls.Add(pnlImpact, 0, 2);
        mainLayout.Controls.Add(pnlStockNotice, 0, 3);
        mainLayout.Controls.Add(pnlBackup, 0, 4);
        mainLayout.Controls.Add(pnlActions, 0, 5);

        Controls.Add(mainLayout);
    }

    private Panel BuildImpactCard(string title, Color accent, Control[] controls)
    {
        var panel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.BackgroundCard,
            Padding = new Padding(12)
        };
        panel.Paint += (s, e) =>
        {
            using var borderPen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(borderPen, 0, 0, panel.Width - 1, panel.Height - 1);
            using var barBrush = new SolidBrush(accent);
            e.Graphics.FillRectangle(barBrush, 0, 0, 4, panel.Height);
        };

        var lblTitle = new Label
        {
            Text = title,
            Font = AppTheme.FontBodyBold,
            ForeColor = accent,
            Location = new Point(14, 10),
            AutoSize = true
        };
        panel.Controls.Add(lblTitle);
        panel.Controls.AddRange(controls);

        return panel;
    }

    private async Task RefreshPreviewAsync()
    {
        try
        {
            _btnConfirm.Enabled = false;
            _lblEligibleCount.Text = "Calculating...";
            _lblEligibleRevenue.Text = "—";
            _lblPreservedCount.Text = "Calculating...";

            var cutoff = _dtCutoff.Value.Date;
            var (eligibleCount, preservedCount, eligibleRevenue) = await _saleService.GetCleanupPreviewAsync(cutoff);

            _lblEligibleCount.Text = $"{eligibleCount:N0} Invoices";
            _lblEligibleRevenue.Text = $"Total Value: {UIHelper.FormatCurrency(eligibleRevenue)}";
            _lblPreservedCount.Text = $"{preservedCount:N0} Active Invoices";

            _btnConfirm.Enabled = eligibleCount > 0;
            if (eligibleCount == 0)
            {
                _lblEligibleCount.Text = "0 Invoices (None)";
                _lblEligibleRevenue.Text = "No completed records before cutoff";
            }
        }
        catch (Exception ex)
        {
            _lblEligibleCount.Text = "Error";
            _lblPreservedCount.Text = "Error";
            UIHelper.ShowError($"Preview calculation failed: {ex.Message}");
        }
    }

    private async Task ExecuteCleanupAsync()
    {
        var cutoff = _dtCutoff.Value.Date;
        var confirmMsg = $"Are you sure you want to permanently delete completed sales before {cutoff:MMMM dd, yyyy}?\n\n" +
                         $"• Active unpaid pending debt will remain safe.\n" +
                         $"• Physical stock counts will NOT be modified.\n" +
                         $"• A database backup will be created: {(_chkCreateBackup.Checked ? "YES" : "NO")}\n\n" +
                         $"This action cannot be undone. Proceed?";

        var result = MessageBox.Show(confirmMsg, "Confirm Permanent History Cleanup", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
        if (result != DialogResult.Yes) return;

        try
        {
            _btnConfirm.Enabled = false;
            _btnCancel.Enabled = false;
            Cursor = Cursors.WaitCursor;

            var (deletedCount, preservedCount, backupPath) = await _saleService.CleanupSalesHistoryAsync(cutoff, _chkCreateBackup.Checked);

            HasDeleted = true;
            string msg = $"✓ Successfully cleaned up {deletedCount:N0} sales records older than {cutoff:yyyy-MM-dd}.\n\n" +
                         $"• {preservedCount:N0} active pending debt bills were protected.\n" +
                         $"• Database compacted successfully.";

            if (!string.IsNullOrEmpty(backupPath))
            {
                msg += $"\n\n📁 Database backup created at:\n{backupPath}";
            }

            UIHelper.ShowSuccess(msg, "Cleanup Completed");
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Cleanup failed: {ex.Message}");
            _btnConfirm.Enabled = true;
            _btnCancel.Enabled = true;
        }
        finally
        {
            Cursor = Cursors.Default;
        }
    }
}
