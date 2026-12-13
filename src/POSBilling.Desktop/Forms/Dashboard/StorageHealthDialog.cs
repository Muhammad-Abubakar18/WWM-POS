using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using POSBilling.Business.Interfaces;
using POSBilling.Common.Helpers;
using POSBilling.Desktop.Forms.Sales;
using POSBilling.Desktop.Helpers;

namespace POSBilling.Desktop.Forms.Dashboard;

public sealed class StorageHealthDialog : Form
{
    private readonly ISaleService _saleService;
    private StorageHealthReport _report = null!;

    public StorageHealthDialog(ISaleService saleService)
    {
        _saleService = saleService;
        InitializeComponent();
    }

    private void InitializeComponent()
    {
        _report = StorageHealthHelper.GetStorageReport();

        Text = "SSD Storage Health & Diagnostics";
        Size = new Size(580, 540);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = AppTheme.BackgroundDark;
        ForeColor = AppTheme.TextPrimary;
        Font = AppTheme.FontBody;

        var mainLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 5,
            Padding = new Padding(20, 16, 20, 16),
            BackColor = AppTheme.BackgroundDark
        };
        mainLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 50F));  // Header
        mainLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 130F)); // Storage Gauge Panel
        mainLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 125F)); // App Footprint Breakdown
        mainLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 70F));  // Status Recommendation
        mainLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 55F));  // Action Buttons

        // 0. Header
        var pnlHeader = new Panel { Dock = DockStyle.Fill };
        var lblTitle = new Label
        {
            Text = "💾  SSD Storage Health & Capacity",
            Font = AppTheme.FontTitle,
            ForeColor = AppTheme.TextPrimary,
            Location = new Point(0, 0),
            AutoSize = true
        };
        var lblSub = new Label
        {
            Text = $"Real-time disk space diagnostics for Drive {_report.DriveName}",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            Location = new Point(2, 26),
            AutoSize = true
        };
        pnlHeader.Controls.AddRange(new Control[] { lblTitle, lblSub });

        // 1. Storage Gauge Panel
        var pnlGauge = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.BackgroundCard,
            Padding = new Padding(14),
            Margin = new Padding(0, 0, 0, 8)
        };
        pnlGauge.Paint += (s, e) =>
        {
            using var pen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, pnlGauge.Width - 1, pnlGauge.Height - 1);
        };

        var lblDriveTitle = new Label
        {
            Text = $"Drive {_report.DriveName} — {_report.FormattedTotal} SSD",
            Font = AppTheme.FontBodyBold,
            ForeColor = AppTheme.TextPrimary,
            Location = new Point(14, 12),
            AutoSize = true
        };

        var lblFreeStat = new Label
        {
            Text = $"{_report.FormattedFree} ({_report.FreePercent:F1}% Free)",
            Font = new Font("Segoe UI", 13f, FontStyle.Bold),
            ForeColor = _report.Status == StorageHealthStatus.Critical ? Color.FromArgb(248, 113, 113) :
                        _report.Status == StorageHealthStatus.Warning ? AppTheme.AccentWarning : AppTheme.AccentSuccess,
            Location = new Point(14, 36),
            AutoSize = true
        };

        // Custom drawn disk bar
        var pnlBar = new Panel
        {
            Location = new Point(14, 70),
            Width = 510,
            Height = 18,
            BackColor = Color.FromArgb(30, 41, 59)
        };
        pnlBar.Paint += (s, e) =>
        {
            int usedWidth = (int)((pnlBar.Width * (100.0 - _report.FreePercent)) / 100.0);
            Color barColor = _report.Status == StorageHealthStatus.Critical ? Color.FromArgb(239, 68, 68) :
                             _report.Status == StorageHealthStatus.Warning ? Color.FromArgb(245, 158, 11) : Color.FromArgb(16, 185, 129);
            using var brush = new SolidBrush(barColor);
            e.Graphics.FillRectangle(brush, 0, 0, usedWidth, pnlBar.Height);
            using var borderPen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(borderPen, 0, 0, pnlBar.Width - 1, pnlBar.Height - 1);
        };

        var lblUsedStat = new Label
        {
            Text = $"Used: {_report.UsedSpaceGB:F1} GB  •  Total: {_report.FormattedTotal}",
            Font = new Font("Segoe UI", 8.5f),
            ForeColor = AppTheme.TextSecondary,
            Location = new Point(14, 94),
            AutoSize = true
        };

        pnlGauge.Controls.AddRange(new Control[] { lblDriveTitle, lblFreeStat, pnlBar, lblUsedStat });

        // 2. POS App Footprint Breakdown Panel
        var pnlFootprint = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.BackgroundCard,
            Padding = new Padding(14),
            Margin = new Padding(0, 0, 0, 8)
        };
        pnlFootprint.Paint += (s, e) =>
        {
            using var pen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, pnlFootprint.Width - 1, pnlFootprint.Height - 1);
        };

        var lblFootprintTitle = new Label
        {
            Text = "📁  POS Application Storage Footprint:",
            Font = AppTheme.FontBodyBold,
            ForeColor = AppTheme.TextPrimary,
            Location = new Point(14, 10),
            AutoSize = true
        };

        var lblDb = new Label
        {
            Text = $"• Main SQLite Database:  {_report.FormattedDatabaseSize}",
            Font = AppTheme.FontBody,
            ForeColor = AppTheme.TextPrimary,
            Location = new Point(14, 36),
            AutoSize = true
        };

        var lblBackups = new Label
        {
            Text = $"• Local Database Backups:  {_report.FormattedBackupsSize}",
            Font = AppTheme.FontBody,
            ForeColor = AppTheme.TextPrimary,
            Location = new Point(14, 60),
            AutoSize = true
        };

        var lblLogs = new Label
        {
            Text = $"• Rolling System Logs:  {_report.FormattedLogsSize}",
            Font = AppTheme.FontBody,
            ForeColor = AppTheme.TextPrimary,
            Location = new Point(14, 84),
            AutoSize = true
        };

        pnlFootprint.Controls.AddRange(new Control[] { lblFootprintTitle, lblDb, lblBackups, lblLogs });

        // 3. Status Recommendation Banner
        var pnlRec = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = _report.Status == StorageHealthStatus.Critical ? Color.FromArgb(69, 10, 10) :
                        _report.Status == StorageHealthStatus.Warning ? Color.FromArgb(66, 32, 6) : Color.FromArgb(6, 44, 34),
            Padding = new Padding(12),
            Margin = new Padding(0, 0, 0, 8)
        };
        pnlRec.Paint += (s, e) =>
        {
            Color accentColor = _report.Status == StorageHealthStatus.Critical ? Color.FromArgb(239, 68, 68) :
                                _report.Status == StorageHealthStatus.Warning ? AppTheme.AccentWarning : AppTheme.AccentSuccess;
            using var pen = new Pen(accentColor, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, pnlRec.Width - 1, pnlRec.Height - 1);
            using var brush = new SolidBrush(accentColor);
            e.Graphics.FillRectangle(brush, 0, 0, 4, pnlRec.Height);
        };

        var recMsg = _report.Status switch
        {
            StorageHealthStatus.Critical => "🚨 CRITICAL: Drive storage is below 3 GB. Immediate cleanup recommended to avoid database write errors.",
            StorageHealthStatus.Warning => "⚠️ Storage Warning: Available free space is below 8 GB. Consider cleaning up old history (> 3 months).",
            _ => "🟢 SSD storage is healthy with ample free space for all POS operations."
        };

        var lblRec = new Label
        {
            Text = recMsg,
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            ForeColor = Color.White,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };
        pnlRec.Controls.Add(lblRec);

        // 4. Action Buttons
        var pnlActions = new Panel
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(0)
        };

        var btnCleanup = new Button
        {
            Text = "🧹  Clean Sales History (> 3 Mo)",
            Width = 230,
            Height = 40,
            Location = new Point(0, 4),
            Cursor = Cursors.Hand,
            Font = new Font("Segoe UI", 9f, FontStyle.Bold)
        };
        AppTheme.StyleCustomColorButton(btnCleanup, Color.FromArgb(147, 51, 234));
        btnCleanup.Click += (s, e) =>
        {
            using var dlg = new CleanupHistoryDialog(_saleService);
            if (dlg.ShowDialog(this) == DialogResult.OK)
            {
                Close();
            }
        };

        var btnPurgeOld = new Button
        {
            Text = "🗑️  Purge Expired Backups",
            Width = 190,
            Height = 40,
            Location = new Point(238, 4),
            Cursor = Cursors.Hand,
            Font = new Font("Segoe UI", 9f, FontStyle.Regular)
        };
        AppTheme.StyleSecondaryButton(btnPurgeOld);
        btnPurgeOld.Click += (s, e) =>
        {
            try
            {
                AppPathHelper.CleanupOldBackups(AppPathHelper.GetDefaultBackupDirectory(), daysToKeep: 7);
                UIHelper.ShowSuccess("Cleaned up expired backups older than 7 days.");
                Close();
            }
            catch (Exception ex)
            {
                UIHelper.ShowError($"Failed to clean backups: {ex.Message}");
            }
        };

        var btnClose = new Button
        {
            Text = "Close",
            Width = 90,
            Height = 40,
            Location = new Point(436, 4),
            Cursor = Cursors.Hand,
            Font = new Font("Segoe UI", 9f, FontStyle.Regular),
            DialogResult = DialogResult.OK
        };
        AppTheme.StyleSecondaryButton(btnClose);

        pnlActions.Controls.AddRange(new Control[] { btnCleanup, btnPurgeOld, btnClose });

        mainLayout.Controls.Add(pnlHeader, 0, 0);
        mainLayout.Controls.Add(pnlGauge, 0, 1);
        mainLayout.Controls.Add(pnlFootprint, 0, 2);
        mainLayout.Controls.Add(pnlRec, 0, 3);
        mainLayout.Controls.Add(pnlActions, 0, 4);

        Controls.Add(mainLayout);
    }
}
