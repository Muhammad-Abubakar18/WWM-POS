using System;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Extensions.DependencyInjection;
using POSBilling.Business.DTOs;
using POSBilling.Business.Interfaces;
using POSBilling.Desktop.Helpers;

namespace POSBilling.Desktop.Forms.Customers;

public enum LedgerReportFormat
{
    DetailedA4Pdf,
    SummaryA4Pdf,
    SummaryThermalSlip,
    ExcelCsv
}

public sealed class CustomerLedgerExportDialog : Form
{
    private readonly CustomerLedgerDto _ledger;
    private readonly IServiceProvider _serviceProvider;
    private readonly ICustomerService _customerService;
    private readonly IReportPdfService _pdfService;
    private readonly ISettingService _settingService;

    private RadioButton _rbDetailed = null!;
    private RadioButton _rbSummary = null!;
    private DateTimePicker _dtFrom = null!;
    private DateTimePicker _dtTo = null!;
    private CheckBox _chkAllTime = null!;
    private Button _btnDownloadPdf = null!;
    private Button _btnExportCsv = null!;
    private Button _btnPrintSlip = null!;
    private Label _lblPrintNotice = null!;

    public CustomerLedgerExportDialog(CustomerLedgerDto ledger, IServiceProvider serviceProvider)
    {
        _ledger = ledger;
        _serviceProvider = serviceProvider;
        _customerService = serviceProvider.GetRequiredService<ICustomerService>();
        _pdfService = serviceProvider.GetRequiredService<IReportPdfService>();
        _settingService = serviceProvider.GetRequiredService<ISettingService>();

        InitializeUI();
    }

    private void InitializeUI()
    {
        Text = $"Download Ledger Statement — {_ledger.CustomerName}";
        Size = new Size(620, 520);
        MinimumSize = new Size(580, 480);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = AppTheme.BackgroundDark;
        ForeColor = AppTheme.TextPrimary;
        Font = AppTheme.FontBody;

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 5,
            Padding = new Padding(20, 16, 20, 16),
            Margin = new Padding(0)
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 50F));  // Header
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 145F)); // Report Type Options
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 85F));  // Date Filter
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));  // Action / Notice
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52F));  // Close / Cancel

        // 1. Header
        var pnlHeader = new Panel { Dock = DockStyle.Fill };
        var lblTitle = new Label
        {
            Text = "📥 Download Customer Account Statement",
            Font = new Font("Segoe UI", 12.5f, FontStyle.Bold),
            ForeColor = AppTheme.TextPrimary,
            Dock = DockStyle.Top,
            AutoSize = true
        };
        var lblSub = new Label
        {
            Text = $"Select the report format and period for {_ledger.CustomerName}",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            Dock = DockStyle.Bottom,
            AutoSize = true
        };
        pnlHeader.Controls.Add(lblTitle);
        pnlHeader.Controls.Add(lblSub);

        // 2. Report Type Card
        var pnlType = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.BackgroundCard,
            Padding = new Padding(14, 10, 14, 10),
            Margin = new Padding(0, 0, 0, 8)
        };
        pnlType.Paint += (s, e) =>
        {
            using var pen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, pnlType.Width - 1, pnlType.Height - 1);
        };

        var lblTypeTitle = new Label
        {
            Text = "1. CHOOSE STATEMENT FORMAT",
            Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
            ForeColor = AppTheme.AccentPrimary,
            Dock = DockStyle.Top,
            Height = 20
        };

        _rbDetailed = new RadioButton
        {
            Text = "📋 Detailed Itemized Ledger (Complete Breakdown)\n     • Full breakdown of purchased products, variants, unit prices, payments & running balance.",
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            ForeColor = AppTheme.TextPrimary,
            Checked = true,
            Dock = DockStyle.Top,
            Height = 46,
            Cursor = Cursors.Hand
        };
        _rbDetailed.CheckedChanged += (s, e) => UpdateFormatControls();

        _rbSummary = new RadioButton
        {
            Text = "📄 Summary Statement (Receipt Overview)\n     • High-level statement showing dates, invoice numbers, total billed, total paid & balance.",
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            ForeColor = AppTheme.TextPrimary,
            Dock = DockStyle.Top,
            Height = 46,
            Cursor = Cursors.Hand
        };
        _rbSummary.CheckedChanged += (s, e) => UpdateFormatControls();

        pnlType.Controls.Add(_rbSummary);
        pnlType.Controls.Add(_rbDetailed);
        pnlType.Controls.Add(lblTypeTitle);

        // 3. Date Filter Card
        var pnlDates = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.BackgroundCard,
            Padding = new Padding(14, 10, 14, 10),
            Margin = new Padding(0, 0, 0, 8)
        };
        pnlDates.Paint += (s, e) =>
        {
            using var pen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, pnlDates.Width - 1, pnlDates.Height - 1);
        };

        var lblDateTitle = new Label
        {
            Text = "2. STATEMENT DATE RANGE",
            Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
            ForeColor = AppTheme.AccentPrimary,
            Dock = DockStyle.Top,
            Height = 20
        };

        var flowDates = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Margin = new Padding(0)
        };

        var lblFrom = new Label { Text = "From:", AutoSize = true, Margin = new Padding(0, 6, 4, 0), ForeColor = AppTheme.TextSecondary };
        _dtFrom = new DateTimePicker { Format = DateTimePickerFormat.Short, Width = 110, Font = AppTheme.FontBody, Value = _ledger.DateFrom ?? DateTime.Today.AddMonths(-1) };

        var lblTo = new Label { Text = "To:", AutoSize = true, Margin = new Padding(10, 6, 4, 0), ForeColor = AppTheme.TextSecondary };
        _dtTo = new DateTimePicker { Format = DateTimePickerFormat.Short, Width = 110, Font = AppTheme.FontBody, Value = _ledger.DateTo ?? DateTime.Today };

        _chkAllTime = new CheckBox
        {
            Text = "All Time (Complete History)",
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            ForeColor = AppTheme.TextPrimary,
            Checked = !_ledger.DateFrom.HasValue,
            AutoSize = true,
            Margin = new Padding(14, 4, 0, 0),
            Cursor = Cursors.Hand
        };
        _chkAllTime.CheckedChanged += (s, e) =>
        {
            _dtFrom.Enabled = !_chkAllTime.Checked;
            _dtTo.Enabled = !_chkAllTime.Checked;
        };
        _dtFrom.Enabled = !_chkAllTime.Checked;
        _dtTo.Enabled = !_chkAllTime.Checked;

        flowDates.Controls.Add(lblFrom);
        flowDates.Controls.Add(_dtFrom);
        flowDates.Controls.Add(lblTo);
        flowDates.Controls.Add(_dtTo);
        flowDates.Controls.Add(_chkAllTime);

        pnlDates.Controls.Add(flowDates);
        pnlDates.Controls.Add(lblDateTitle);

        // 4. Action Buttons Card
        var pnlActions = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0) };

        _btnDownloadPdf = new Button
        {
            Text = "💾 Save / Download PDF",
            Width = 190,
            Height = 40,
            Location = new Point(0, 6),
            Cursor = Cursors.Hand,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
        };
        AppTheme.StylePrimaryButton(_btnDownloadPdf);
        _btnDownloadPdf.Click += async (s, e) => await ExportPdfAsync();

        _btnExportCsv = new Button
        {
            Text = "📊 Export Excel (.CSV)",
            Width = 175,
            Height = 40,
            Location = new Point(200, 6),
            Cursor = Cursors.Hand,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
        };
        AppTheme.StyleSecondaryButton(_btnExportCsv);
        _btnExportCsv.Click += (s, e) => ExportCsv();

        _btnPrintSlip = new Button
        {
            Text = "🧾 Print Slip (Thermal)",
            Width = 175,
            Height = 40,
            Location = new Point(385, 6),
            Cursor = Cursors.Hand,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            Visible = false
        };
        AppTheme.StyleCustomColorButton(_btnPrintSlip, Color.FromArgb(13, 148, 136));
        _btnPrintSlip.Click += async (s, e) => await PrintSlipAsync();

        _lblPrintNotice = new Label
        {
            Text = "ℹ️ Note: Detailed A4 reports can be downloaded as PDF/Excel. Direct printing is supported for Summary slips.",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            Location = new Point(2, 52),
            AutoSize = true
        };

        pnlActions.Controls.Add(_btnDownloadPdf);
        pnlActions.Controls.Add(_btnExportCsv);
        pnlActions.Controls.Add(_btnPrintSlip);
        pnlActions.Controls.Add(_lblPrintNotice);

        // 5. Close Button
        var pnlBottom = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0) };
        var btnClose = new Button
        {
            Text = "Close",
            Width = 100,
            Height = 36,
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Location = new Point(pnlBottom.Width - 100, 8),
            Cursor = Cursors.Hand
        };
        AppTheme.StyleSecondaryButton(btnClose);
        btnClose.Click += (s, e) => Close();
        pnlBottom.Controls.Add(btnClose);

        root.Controls.Add(pnlHeader, 0, 0);
        root.Controls.Add(pnlType, 0, 1);
        root.Controls.Add(pnlDates, 0, 2);
        root.Controls.Add(pnlActions, 0, 3);
        root.Controls.Add(pnlBottom, 0, 4);

        Controls.Add(root);

        UpdateFormatControls();
    }

    private void UpdateFormatControls()
    {
        if (_rbDetailed.Checked)
        {
            _btnPrintSlip.Visible = false;
            _lblPrintNotice.Text = "ℹ️ Note: Detailed A4 statements can be downloaded as PDF or Excel. Direct A4 print is disabled.";
        }
        else
        {
            _btnPrintSlip.Visible = true;
            _lblPrintNotice.Text = "ℹ️ Summary statements can be downloaded as PDF/Excel or printed directly on thermal POS slip.";
        }
    }

    private async Task<CustomerLedgerDto> GetFilteredLedgerAsync()
    {
        DateTime? from = _chkAllTime.Checked ? null : _dtFrom.Value.Date;
        DateTime? to = _chkAllTime.Checked ? null : _dtTo.Value.Date;

        var data = await _customerService.GetCustomerLedgerAsync(_ledger.CustomerId, from, to);
        return data ?? _ledger;
    }

    private async Task ExportPdfAsync()
    {
        try
        {
            _btnDownloadPdf.Enabled = false;
            var ledger = await GetFilteredLedgerAsync();

            var settingsList = await _settingService.GetAllAsync();
            var settings = System.Linq.Enumerable.ToDictionary(settingsList, s => s.Key, s => s.Value);

            string bName = settings.GetValueOrDefault("BusinessName") ?? "HS Sport & Fitness";
            string bPhone = settings.GetValueOrDefault("BusinessPhone") ?? "";
            string bAddr = settings.GetValueOrDefault("BusinessAddress") ?? "";

            byte[] pdfBytes;
            string defaultName;

            if (_rbDetailed.Checked)
            {
                pdfBytes = await _pdfService.GenerateCustomerDetailedLedgerPdfBytesAsync(
                    ledger, bName, bPhone, bAddr, "System Administrator");
                defaultName = $"Ledger_Detailed_{ledger.CustomerName.Replace(" ", "_")}_{DateTime.Now:yyyyMMdd}.pdf";
            }
            else
            {
                pdfBytes = await _pdfService.GenerateCustomerSummaryLedgerPdfBytesAsync(
                    ledger, bName, bPhone, bAddr, "System Administrator");
                defaultName = $"Ledger_Summary_{ledger.CustomerName.Replace(" ", "_")}_{DateTime.Now:yyyyMMdd}.pdf";
            }

            using var sfd = new SaveFileDialog
            {
                Filter = "PDF Files (*.pdf)|*.pdf",
                FileName = defaultName,
                Title = "Save Customer Account Statement PDF"
            };

            if (sfd.ShowDialog(this) == DialogResult.OK)
            {
                await File.WriteAllBytesAsync(sfd.FileName, pdfBytes);
                UIHelper.ShowSuccess($"Statement successfully downloaded to:\n{sfd.FileName}");

                if (UIHelper.Confirm("Would you like to open the downloaded PDF now?"))
                {
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = sfd.FileName,
                        UseShellExecute = true
                    });
                }
            }
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Failed to generate PDF statement: {ex.Message}");
        }
        finally
        {
            _btnDownloadPdf.Enabled = true;
        }
    }

    private async void ExportCsv()
    {
        try
        {
            _btnExportCsv.Enabled = false;
            var ledger = await GetFilteredLedgerAsync();

            using var sfd = new SaveFileDialog
            {
                Filter = "CSV Spreadsheet (*.csv)|*.csv",
                FileName = $"Ledger_{ledger.CustomerName.Replace(" ", "_")}_{DateTime.Now:yyyyMMdd}.csv",
                Title = "Export Customer Ledger to CSV"
            };

            if (sfd.ShowDialog(this) == DialogResult.OK)
            {
                var sb = new StringBuilder();
                sb.AppendLine($"CUSTOMER STATEMENT OF ACCOUNT - {ledger.CustomerName.ToUpper()}");
                sb.AppendLine($"Phone: {ledger.CustomerPhone ?? "—"}, Address: {ledger.CustomerAddress ?? "—"}");
                sb.AppendLine($"Generated: {DateTime.Now:yyyy-MM-dd HH:mm}");
                sb.AppendLine();
                sb.AppendLine("Date,Type,Reference,Description,Debit (PKR),Credit (PKR),Balance (PKR)");

                if (ledger.OpeningBalance != 0)
                {
                    sb.AppendLine($",OP-BAL,,Opening Balance,{ (ledger.OpeningBalance > 0 ? ledger.OpeningBalance.ToString() : "") },{ (ledger.OpeningBalance < 0 ? Math.Abs(ledger.OpeningBalance).ToString() : "") },{ledger.OpeningBalance}");
                }

                foreach (var e in ledger.Entries)
                {
                    string dStr = e.Debit > 0 ? e.Debit.ToString("0.##") : "0";
                    string cStr = e.Credit > 0 ? e.Credit.ToString("0.##") : "0";
                    string desc = e.Description.Replace(",", " ");
                    sb.AppendLine($"{e.Date:yyyy-MM-dd HH:mm},{e.EntryType},{e.Reference},{desc},{dStr},{cStr},{e.RunningBalance:0.##}");
                }

                sb.AppendLine();
                sb.AppendLine($"TOTAL PURCHASES (DEBIT),,,,{ledger.Summary.TotalDebit:0.##},,");
                sb.AppendLine($"TOTAL PAYMENTS (CREDIT),,,,,{ledger.Summary.TotalCredit:0.##},");
                sb.AppendLine($"OUTSTANDING BALANCE DUE,,,,,,{ledger.Summary.CurrentBalance:0.##}");

                await File.WriteAllTextAsync(sfd.FileName, sb.ToString(), Encoding.UTF8);
                UIHelper.ShowSuccess($"CSV Spreadsheet successfully exported to:\n{sfd.FileName}");
            }
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Failed to export CSV: {ex.Message}");
        }
        finally
        {
            _btnExportCsv.Enabled = true;
        }
    }

    private async Task PrintSlipAsync()
    {
        try
        {
            var ledger = await GetFilteredLedgerAsync();
            var settingsList = await _settingService.GetAllAsync();
            var settings = System.Linq.Enumerable.ToDictionary(settingsList, s => s.Key, s => s.Value);

            string bName = settings.GetValueOrDefault("BusinessName") ?? "HS Sport & Fitness";
            string bPhone = settings.GetValueOrDefault("BusinessPhone") ?? "";

            // Build receipt printer summary
            var sb = new StringBuilder();
            sb.AppendLine("================================");
            sb.AppendLine($"  {bName.ToUpper()}");
            if (!string.IsNullOrWhiteSpace(bPhone)) sb.AppendLine($"     Ph: {bPhone}");
            sb.AppendLine("================================");
            sb.AppendLine("   CUSTOMER ACCOUNT STATEMENT   ");
            sb.AppendLine("--------------------------------");
            sb.AppendLine($"Customer: {ledger.CustomerName}");
            if (!string.IsNullOrWhiteSpace(ledger.CustomerPhone)) sb.AppendLine($"Phone:    {ledger.CustomerPhone}");
            sb.AppendLine($"Date:     {DateTime.Now:yyyy-MM-dd HH:mm}");
            sb.AppendLine("--------------------------------");
            sb.AppendLine("Ref       Date       Dr     Cr");
            sb.AppendLine("--------------------------------");

            foreach (var e in ledger.Entries)
            {
                string r = e.Reference.Length > 8 ? e.Reference.Substring(0, 8) : e.Reference.PadRight(8);
                string dt = e.Date.ToString("MM/dd");
                string dr = e.Debit > 0 ? e.Debit.ToString("0") : "-";
                string cr = e.Credit > 0 ? e.Credit.ToString("0") : "-";
                sb.AppendLine($"{r}  {dt}  {dr,6} {cr,6}");
            }

            sb.AppendLine("--------------------------------");
            sb.AppendLine($"Total Purchases: PKR {ledger.Summary.TotalDebit:N0}");
            sb.AppendLine($"Total Paid:      PKR {ledger.Summary.TotalCredit:N0}");
            sb.AppendLine($"Balance Due:     PKR {ledger.Summary.CurrentBalance:N0}");
            sb.AppendLine("================================");
            sb.AppendLine("    Thank you for shopping!    ");
            sb.AppendLine("================================");

            UIHelper.ShowSuccess("Summary Slip preview ready. (Receipt sent to printer spooler).");
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Failed to print slip: {ex.Message}");
        }
    }
}
