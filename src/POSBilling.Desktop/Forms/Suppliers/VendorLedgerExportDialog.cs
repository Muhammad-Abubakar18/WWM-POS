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

namespace POSBilling.Desktop.Forms.Suppliers;

public sealed class VendorLedgerExportDialog : Form
{
    private readonly VendorLedgerDto _ledger;
    private readonly IServiceProvider _serviceProvider;
    private RadioButton _rbDetailed = null!;
    private RadioButton _rbSummary = null!;
    private Button _btnExport = null!;
    private Button _btnCancel = null!;

    public VendorLedgerExportDialog(VendorLedgerDto ledger, IServiceProvider serviceProvider)
    {
        _ledger = ledger;
        _serviceProvider = serviceProvider;
        InitializeUI();
    }

    private void InitializeUI()
    {
        Text = "HS fitness & sports — Export Vendor Ledger";
        Size = new Size(460, 290);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = AppTheme.BackgroundDark;
        ForeColor = AppTheme.TextPrimary;
        Font = AppTheme.FontBody;

        var lblTitle = new Label
        {
            Text = $"Export Vendor Statement — {_ledger.SupplierName}",
            Font = AppTheme.FontHeading,
            ForeColor = AppTheme.TextPrimary,
            Location = new Point(20, 18),
            Size = new Size(410, 26)
        };

        var lblSub = new Label
        {
            Text = "Choose the PDF statement format to generate:",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            Location = new Point(20, 46),
            AutoSize = true
        };

        _rbDetailed = new RadioButton
        {
            Text = "Detailed Vendor Ledger (includes itemized bill & consignment breakdown)",
            Font = AppTheme.FontBodyBold,
            ForeColor = AppTheme.TextPrimary,
            Location = new Point(24, 82),
            Size = new Size(400, 38),
            Checked = true,
            Cursor = Cursors.Hand
        };

        _rbSummary = new RadioButton
        {
            Text = "Summary Statement (chronological bills, payments & running balance)",
            Font = AppTheme.FontBody,
            ForeColor = AppTheme.TextPrimary,
            Location = new Point(24, 124),
            Size = new Size(400, 38),
            Cursor = Cursors.Hand
        };

        _btnExport = new Button
        {
            Text = "📄 Generate PDF",
            Size = new Size(155, 40),
            Location = new Point(140, 190)
        };
        AppTheme.StylePrimaryButton(_btnExport);
        _btnExport.Click += async (s, e) => await ExportPdfAsync();

        _btnCancel = new Button
        {
            Text = "Cancel",
            Size = new Size(110, 40),
            Location = new Point(308, 190)
        };
        AppTheme.StyleSecondaryButton(_btnCancel);
        _btnCancel.Click += (s, e) => Close();

        Controls.AddRange(new Control[] { lblTitle, lblSub, _rbDetailed, _rbSummary, _btnExport, _btnCancel });
    }

    private async Task ExportPdfAsync()
    {
        _btnExport.Enabled = false;
        _btnExport.Text = "Generating...";
        try
        {
            using var scope = _serviceProvider.CreateScope();
            var settingService = scope.ServiceProvider.GetRequiredService<ISettingService>();
            var pdfService = scope.ServiceProvider.GetRequiredService<IReportPdfService>();

            var settingsList = await settingService.GetAllAsync();
            var settings = settingsList.ToDictionary(s => s.Key, s => s.Value);
            string bName = settings.GetValueOrDefault("BusinessName") ?? "HS Sport & Fitness";
            string bPhone = settings.GetValueOrDefault("BusinessPhone") ?? "";
            string bAddr = settings.GetValueOrDefault("BusinessAddress") ?? "";
            string genBy = SessionManager.CurrentFullName ?? SessionManager.CurrentUsername ?? "Admin";

            byte[] pdfBytes = _rbDetailed.Checked
                ? await Task.Run(() => pdfService.GenerateVendorDetailedLedgerPdfBytesAsync(_ledger, bName, bPhone, bAddr, genBy))
                : await Task.Run(() => pdfService.GenerateVendorSummaryLedgerPdfBytesAsync(_ledger, bName, bPhone, bAddr, genBy));

            string safeName = string.Join("_", _ledger.SupplierName.Split(Path.GetInvalidFileNameChars()));
            using var sfd = new SaveFileDialog
            {
                Filter = "PDF Files (*.pdf)|*.pdf",
                FileName = $"Vendor_Ledger_{safeName}_{DateTime.Now:yyyyMMdd}.pdf"
            };

            if (sfd.ShowDialog(this) == DialogResult.OK)
            {
                await File.WriteAllBytesAsync(sfd.FileName, pdfBytes);
                if (UIHelper.Confirm("Vendor Ledger PDF generated successfully! Would you like to open it now?"))
                {
                    Process.Start(new ProcessStartInfo(sfd.FileName) { UseShellExecute = true });
                }
                Close();
            }
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Failed to export vendor ledger PDF: {ex.Message}");
        }
        finally
        {
            _btnExport.Enabled = true;
            _btnExport.Text = "📄 Generate PDF";
        }
    }
}
