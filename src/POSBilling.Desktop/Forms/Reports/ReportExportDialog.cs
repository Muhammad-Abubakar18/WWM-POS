using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Extensions.DependencyInjection;
using POSBilling.Business.DTOs;
using POSBilling.Business.Interfaces;
using POSBilling.Desktop.Helpers;

namespace POSBilling.Desktop.Forms.Reports;

public sealed class ReportExportDialog : Form
{
    private readonly IServiceProvider _serviceProvider;
    private readonly IReportPdfService _pdfService;

    private DateTimePicker _dtpStart = null!;
    private DateTimePicker _dtpEnd = null!;
    private Button _btnPresetToday = null!;
    private Button _btnPresetYesterday = null!;
    private Button _btnPresetThisWeek = null!;
    private Button _btnPresetThisMonth = null!;
    private Button _btnPresetCustom = null!;

    private CheckBox _chkFinancials = null!;
    private CheckBox _chkCharts = null!;
    private CheckBox _chkSalesmen = null!;
    private CheckBox _chkInvoices = null!;
    private CheckBox _chkExpenses = null!;
    private CheckBox _chkLowStock = null!;

    private Button _btnDownload = null!;
    private Button _btnPreview = null!;
    private Button _btnCancel = null!;
    private ProgressBar _progressBar = null!;
    private Label _lblStatus = null!;

    private readonly Color _colorActivePreset = Color.FromArgb(10, 130, 140);
    private readonly Color _colorInactivePresetBg = Color.FromArgb(241, 245, 249);
    private readonly Color _colorInactivePresetText = Color.FromArgb(71, 85, 105);
    private readonly Color _colorInactivePresetBorder = Color.FromArgb(226, 232, 240);

    public ReportExportDialog(IServiceProvider serviceProvider, DateTime? initialStart = null, DateTime? initialEnd = null)
    {
        _serviceProvider = serviceProvider;
        _pdfService = serviceProvider.GetRequiredService<IReportPdfService>();

        InitializeUI(initialStart ?? DateTime.Today, initialEnd ?? DateTime.Today);
    }

    private void InitializeUI(DateTime start, DateTime end)
    {
        Text = "Download Executive Business Report (PDF)";
        Size = new Size(680, 560);
        MinimumSize = new Size(660, 540);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = Color.White;
        Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);

        var rootContainer = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(22, 16, 22, 16),
            BackColor = Color.White
        };

        // ── Top Header ───────────────────────────────────────────
        var pnlHeader = new Panel
        {
            Dock = DockStyle.Top,
            Height = 52,
            Margin = new Padding(0)
        };

        var lblTitle = new Label
        {
            Text = "📊 Export Executive PDF Report",
            Font = new Font("Segoe UI", 13f, FontStyle.Bold),
            ForeColor = Color.FromArgb(15, 23, 42),
            Location = new Point(0, 0),
            AutoSize = true
        };

        var lblSubtitle = new Label
        {
            Text = "Select your reporting period and include desired analytics sections.",
            Font = new Font("Segoe UI", 8.75f, FontStyle.Regular),
            ForeColor = Color.FromArgb(100, 116, 139),
            Location = new Point(0, 26),
            AutoSize = true
        };

        pnlHeader.Controls.Add(lblTitle);
        pnlHeader.Controls.Add(lblSubtitle);

        // ── Bottom Action Buttons Footer ──────────────────────────
        var pnlFooter = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 46,
            Margin = new Padding(0),
            Padding = new Padding(0, 8, 0, 0)
        };

        var pnlActionButtons = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            FlowDirection = FlowDirection.LeftToRight,
            AutoSize = true,
            WrapContents = false,
            Margin = new Padding(0)
        };

        _btnCancel = new Button
        {
            Text = "Cancel",
            Size = new Size(85, 36),
            Cursor = Cursors.Hand,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            BackColor = Color.FromArgb(241, 245, 249),
            ForeColor = Color.FromArgb(71, 85, 105),
            Margin = new Padding(0, 0, 8, 0)
        };
        _btnCancel.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
        _btnCancel.FlatAppearance.BorderSize = 1;
        _btnCancel.Click += (s, e) => Close();

        _btnPreview = new Button
        {
            Text = "👁️ Preview PDF",
            Size = new Size(130, 36),
            Cursor = Cursors.Hand,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            BackColor = Color.FromArgb(240, 249, 255),
            ForeColor = Color.FromArgb(2, 132, 199),
            Margin = new Padding(0, 0, 8, 0)
        };
        _btnPreview.FlatAppearance.BorderColor = Color.FromArgb(186, 230, 253);
        _btnPreview.FlatAppearance.BorderSize = 1;
        _btnPreview.MouseEnter += (s, e) => _btnPreview.BackColor = Color.FromArgb(224, 242, 254);
        _btnPreview.MouseLeave += (s, e) => _btnPreview.BackColor = Color.FromArgb(240, 249, 255);
        _btnPreview.Click += async (s, e) => await GenerateAndHandleReportAsync(previewMode: true);

        _btnDownload = new Button
        {
            Text = "💾 Download PDF",
            Size = new Size(145, 36),
            Cursor = Cursors.Hand,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            BackColor = Color.FromArgb(16, 185, 129),
            ForeColor = Color.White,
            Margin = new Padding(0)
        };
        _btnDownload.FlatAppearance.BorderSize = 0;
        _btnDownload.MouseEnter += (s, e) => _btnDownload.BackColor = Color.FromArgb(5, 150, 105);
        _btnDownload.MouseLeave += (s, e) => _btnDownload.BackColor = Color.FromArgb(16, 185, 129);
        _btnDownload.Click += async (s, e) => await GenerateAndHandleReportAsync(previewMode: false);

        pnlActionButtons.Controls.Add(_btnCancel);
        pnlActionButtons.Controls.Add(_btnPreview);
        pnlActionButtons.Controls.Add(_btnDownload);
        pnlFooter.Controls.Add(pnlActionButtons);

        // ── Progress & Status Bar ─────────────────────────────────
        var pnlStatus = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 30,
            Margin = new Padding(0)
        };

        _progressBar = new ProgressBar
        {
            Dock = DockStyle.Top,
            Height = 5,
            Style = ProgressBarStyle.Marquee,
            Visible = false
        };

        _lblStatus = new Label
        {
            Dock = DockStyle.Bottom,
            Text = "Ready to generate executive report.",
            Font = new Font("Segoe UI", 8.5f, FontStyle.Regular),
            ForeColor = Color.FromArgb(100, 116, 139),
            TextAlign = ContentAlignment.MiddleLeft,
            Height = 22
        };

        pnlStatus.Controls.Add(_progressBar);
        pnlStatus.Controls.Add(_lblStatus);

        // ── Main Content Area ─────────────────────────────────────
        var pnlBody = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(0, 4, 0, 6)
        };

        // 1. Preset Chips (5-Column Segmented Bar)
        var pnlPresets = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 36,
            ColumnCount = 5,
            RowCount = 1,
            Margin = new Padding(0, 0, 0, 8),
            BackColor = Color.Transparent
        };
        pnlPresets.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20F));
        pnlPresets.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20F));
        pnlPresets.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20F));
        pnlPresets.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20F));
        pnlPresets.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20F));
        pnlPresets.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        _btnPresetToday = CreatePresetButton("⚡ Today", () => SetDates(DateTime.Today, DateTime.Today));
        _btnPresetYesterday = CreatePresetButton("📅 Yesterday", () => SetDates(DateTime.Today.AddDays(-1), DateTime.Today.AddDays(-1)));
        _btnPresetThisWeek = CreatePresetButton("📆 This Week", () => SetDates(DateTime.Today.AddDays(-(int)DateTime.Today.DayOfWeek), DateTime.Today));
        _btnPresetThisMonth = CreatePresetButton("🗓️ This Month", () => SetDates(new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1), DateTime.Today));
        _btnPresetCustom = CreatePresetButton("📊 Custom", () => { });

        pnlPresets.Controls.Add(_btnPresetToday, 0, 0);
        pnlPresets.Controls.Add(_btnPresetYesterday, 1, 0);
        pnlPresets.Controls.Add(_btnPresetThisWeek, 2, 0);
        pnlPresets.Controls.Add(_btnPresetThisMonth, 3, 0);
        pnlPresets.Controls.Add(_btnPresetCustom, 4, 0);

        // 2. Date Range Card
        var pnlDates = new Panel
        {
            Dock = DockStyle.Top,
            Height = 68,
            BackColor = Color.FromArgb(248, 250, 252),
            Padding = new Padding(14, 10, 14, 10),
            Margin = new Padding(0, 0, 0, 10)
        };
        pnlDates.Paint += (s, e) =>
        {
            using var pen = new Pen(Color.FromArgb(226, 232, 240), 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, pnlDates.Width - 1, pnlDates.Height - 1);
        };

        var tblDates = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Color.Transparent
        };
        tblDates.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        tblDates.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        tblDates.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        var pnlStart = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 8, 0) };
        var lblFrom = new Label { Text = "From (Start Date):", Font = new Font("Segoe UI", 8.5f, FontStyle.Bold), ForeColor = Color.FromArgb(71, 85, 105), Dock = DockStyle.Top, Height = 18 };
        _dtpStart = new DateTimePicker { Format = DateTimePickerFormat.Short, Font = new Font("Segoe UI", 10f), Dock = DockStyle.Bottom, Value = start, Height = 26 };
        _dtpStart.ValueChanged += (s, e) => SetActivePreset(_btnPresetCustom);
        pnlStart.Controls.Add(lblFrom);
        pnlStart.Controls.Add(_dtpStart);

        var pnlEnd = new Panel { Dock = DockStyle.Fill, Margin = new Padding(8, 0, 0, 0) };
        var lblTo = new Label { Text = "To (End Date):", Font = new Font("Segoe UI", 8.5f, FontStyle.Bold), ForeColor = Color.FromArgb(71, 85, 105), Dock = DockStyle.Top, Height = 18 };
        _dtpEnd = new DateTimePicker { Format = DateTimePickerFormat.Short, Font = new Font("Segoe UI", 10f), Dock = DockStyle.Bottom, Value = end, Height = 26 };
        _dtpEnd.ValueChanged += (s, e) => SetActivePreset(_btnPresetCustom);
        pnlEnd.Controls.Add(lblTo);
        pnlEnd.Controls.Add(_dtpEnd);

        tblDates.Controls.Add(pnlStart, 0, 0);
        tblDates.Controls.Add(pnlEnd, 1, 0);
        pnlDates.Controls.Add(tblDates);

        // 3. Sections Checkbox Card
        var pnlSectionsWrapper = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(248, 250, 252),
            Padding = new Padding(14, 10, 14, 10),
            Margin = new Padding(0, 8, 0, 0)
        };
        pnlSectionsWrapper.Paint += (s, e) =>
        {
            using var pen = new Pen(Color.FromArgb(226, 232, 240), 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, pnlSectionsWrapper.Width - 1, pnlSectionsWrapper.Height - 1);
        };

        var lblSecTitle = new Label
        {
            Text = "Include Sections in Report:",
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            ForeColor = Color.FromArgb(15, 23, 42),
            Dock = DockStyle.Top,
            Height = 22
        };

        var chkTable = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 3,
            Margin = new Padding(0, 2, 0, 0)
        };
        chkTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        chkTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        chkTable.RowStyles.Add(new RowStyle(SizeType.Percent, 33.33F));
        chkTable.RowStyles.Add(new RowStyle(SizeType.Percent, 33.33F));
        chkTable.RowStyles.Add(new RowStyle(SizeType.Percent, 33.33F));

        _chkFinancials = CreateCheckBox("Financial Summary & Profit", true);
        _chkCharts = CreateCheckBox("Embedded Visual Charts", true);
        _chkSalesmen = CreateCheckBox("Salesmen Performance", true);
        _chkInvoices = CreateCheckBox("Sales Invoices History", true);
        _chkExpenses = CreateCheckBox("Expense & Payments Log", true);
        _chkLowStock = CreateCheckBox("Low Stock Inventory Alert", true);

        chkTable.Controls.Add(_chkFinancials, 0, 0);
        chkTable.Controls.Add(_chkCharts, 1, 0);
        chkTable.Controls.Add(_chkSalesmen, 0, 1);
        chkTable.Controls.Add(_chkInvoices, 1, 1);
        chkTable.Controls.Add(_chkExpenses, 0, 2);
        chkTable.Controls.Add(_chkLowStock, 1, 2);

        pnlSectionsWrapper.Controls.Add(chkTable);
        pnlSectionsWrapper.Controls.Add(lblSecTitle);

        // Assemble Body (Order: Presets, Dates, Sections)
        pnlBody.Controls.Add(pnlSectionsWrapper);
        pnlBody.Controls.Add(pnlDates);
        pnlBody.Controls.Add(pnlPresets);

        // Assemble Root Container
        rootContainer.Controls.Add(pnlBody);
        rootContainer.Controls.Add(pnlStatus);
        rootContainer.Controls.Add(pnlFooter);
        rootContainer.Controls.Add(pnlHeader);

        Controls.Add(rootContainer);

        // Default Highlight Preset
        SetActivePreset(_btnPresetToday);
    }

    private Button CreatePresetButton(string text, Action onClick)
    {
        var btn = new Button
        {
            Text = text,
            Dock = DockStyle.Fill,
            Height = 32,
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            Cursor = Cursors.Hand,
            FlatStyle = FlatStyle.Flat,
            Margin = new Padding(3, 0, 3, 0),
            TextAlign = ContentAlignment.MiddleCenter
        };
        btn.FlatAppearance.BorderSize = 1;
        btn.FlatAppearance.BorderColor = _colorInactivePresetBorder;
        btn.BackColor = _colorInactivePresetBg;
        btn.ForeColor = _colorInactivePresetText;

        btn.Click += (s, e) =>
        {
            onClick();
            SetActivePreset(btn);
        };
        return btn;
    }

    private void SetActivePreset(Button active)
    {
        if (active.Parent == null) return;
        foreach (Control c in active.Parent.Controls)
        {
            if (c is Button b)
            {
                if (b == active)
                {
                    b.BackColor = _colorActivePreset;
                    b.ForeColor = Color.White;
                    b.FlatAppearance.BorderColor = _colorActivePreset;
                    b.FlatAppearance.BorderSize = 0;
                }
                else
                {
                    b.BackColor = _colorInactivePresetBg;
                    b.ForeColor = _colorInactivePresetText;
                    b.FlatAppearance.BorderColor = _colorInactivePresetBorder;
                    b.FlatAppearance.BorderSize = 1;
                }
            }
        }
    }

    private void SetDates(DateTime s, DateTime e)
    {
        _dtpStart.Value = s;
        _dtpEnd.Value = e;
    }

    private CheckBox CreateCheckBox(string text, bool isChecked)
    {
        return new CheckBox
        {
            Text = text,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Regular),
            ForeColor = Color.FromArgb(30, 41, 59),
            Checked = isChecked,
            Dock = DockStyle.Fill,
            Cursor = Cursors.Hand,
            UseMnemonic = false,
            Margin = new Padding(2, 2, 2, 2)
        };
    }

    private async Task GenerateAndHandleReportAsync(bool previewMode)
    {
        if (_dtpStart.Value.Date > _dtpEnd.Value.Date)
        {
            UIHelper.ShowWarning("Start date cannot be after End date.");
            return;
        }

        var options = new ReportExportOptions
        {
            IncludeFinancialSummary = _chkFinancials.Checked,
            IncludeCharts = _chkCharts.Checked,
            IncludeSalesmenPerformance = _chkSalesmen.Checked,
            IncludeSalesHistory = _chkInvoices.Checked,
            IncludeExpenses = _chkExpenses.Checked,
            IncludeLowStock = _chkLowStock.Checked
        };

        string generatedBy = SessionManager.CurrentFullName ?? SessionManager.CurrentUsername ?? "System Administrator";

        try
        {
            SetLoadingState(true, "Compiling data & generating charts...");

            var pdfBytes = await Task.Run(() => _pdfService.GenerateReportPdfBytesAsync(_dtpStart.Value, _dtpEnd.Value, generatedBy, options));

            if (previewMode)
            {
                string tempPath = Path.Combine(Path.GetTempPath(), $"Walk_Wear_Mall_Report_{DateTime.Now:yyyyMMdd_HHmmss}.pdf");
                await File.WriteAllBytesAsync(tempPath, pdfBytes);

                Process.Start(new ProcessStartInfo(tempPath) { UseShellExecute = true });
                SetLoadingState(false, "Report preview opened in your default PDF viewer.");
            }
            else
            {
                using var saveDialog = new SaveFileDialog
                {
                    Filter = "PDF Document (*.pdf)|*.pdf",
                    Title = "Save Walk & Wear Mall Business Report",
                    FileName = $"Walk_Wear_Mall_Report_{_dtpStart.Value:yyyyMMdd}_to_{_dtpEnd.Value:yyyyMMdd}.pdf",
                    InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
                };

                if (saveDialog.ShowDialog(this) == DialogResult.OK)
                {
                    await File.WriteAllBytesAsync(saveDialog.FileName, pdfBytes);
                    SetLoadingState(false, "Report downloaded successfully!");

                    var result = MessageBox.Show(
                        "Report exported successfully!\n\nWould you like to open the PDF report now?",
                        "Export Successful",
                        MessageBoxButtons.YesNo,
                        MessageBoxIcon.Information);

                    if (result == DialogResult.Yes)
                    {
                        Process.Start(new ProcessStartInfo(saveDialog.FileName) { UseShellExecute = true });
                    }

                    Close();
                }
                else
                {
                    SetLoadingState(false, "Export cancelled.");
                }
            }
        }
        catch (Exception ex)
        {
            SetLoadingState(false, "Failed to generate report.");
            UIHelper.ShowError($"Failed to export report: {ex.Message}");
        }
    }

    private void SetLoadingState(bool loading, string message)
    {
        _progressBar.Visible = loading;
        _lblStatus.Text = message;
        _btnDownload.Enabled = !loading;
        _btnPreview.Enabled = !loading;
        _btnCancel.Enabled = !loading;
    }
}
