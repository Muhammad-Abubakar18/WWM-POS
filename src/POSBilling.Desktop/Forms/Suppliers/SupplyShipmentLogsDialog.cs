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

namespace POSBilling.Desktop.Forms.Suppliers;

public sealed class SupplyShipmentLogsDialog : Form
{
    private readonly int _shipmentId;
    private readonly string _invoiceNumber;
    private readonly ISupplyService _supplyService;

    private DataGridView _gridLogs = null!;
    private Button _btnClose = null!;

    public SupplyShipmentLogsDialog(int shipmentId, string invoiceNumber, IServiceProvider serviceProvider)
    {
        _shipmentId = shipmentId;
        _invoiceNumber = invoiceNumber;
        _supplyService = serviceProvider.GetRequiredService<ISupplyService>();

        InitializeComponent();
        _ = LoadLogsAsync();
    }

    private void InitializeComponent()
    {
        Text = $"Audit Trail & History — {_invoiceNumber}";
        Size = new Size(860, 520);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = AppTheme.BackgroundDark;
        ForeColor = AppTheme.TextPrimary;
        Font = AppTheme.FontBody;

        var header = new Panel
        {
            Dock = DockStyle.Top,
            Height = 70,
            BackColor = AppTheme.BackgroundPanel,
            Padding = new Padding(20, 12, 20, 12)
        };

        var lblTitle = new Label
        {
            Text = "📜 Consignment History & Audit Trail",
            Font = AppTheme.FontTitle,
            ForeColor = AppTheme.TextPrimary,
            AutoSize = true,
            Location = new Point(20, 10)
        };
        var lblSubtitle = new Label
        {
            Text = $"Immutable tracking logs and inventory sync audits for shipment '{_invoiceNumber}'.",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            AutoSize = true,
            Location = new Point(20, 40)
        };
        header.Controls.AddRange(new Control[] { lblTitle, lblSubtitle });

        var footer = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 60,
            BackColor = AppTheme.BackgroundPanel,
            Padding = new Padding(20, 10, 20, 10)
        };

        _btnClose = new Button
        {
            Text = "Close",
            Size = new Size(120, 38),
            BackColor = AppTheme.BackgroundCard,
            ForeColor = AppTheme.TextPrimary,
            FlatStyle = FlatStyle.Flat,
            Font = AppTheme.FontButton,
            Anchor = AnchorStyles.Right | AnchorStyles.Top,
            Location = new Point(footer.Width - 140, 10),
            Cursor = Cursors.Hand
        };
        _btnClose.FlatAppearance.BorderColor = AppTheme.BorderDefault;
        _btnClose.Click += (s, e) => Close();
        footer.Controls.Add(_btnClose);

        _gridLogs = new DataGridView
        {
            Dock = DockStyle.Fill,
            BackgroundColor = AppTheme.BackgroundDark,
            BorderStyle = BorderStyle.None,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            ReadOnly = true,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            EnableHeadersVisualStyles = false,
            RowTemplate = { Height = 34 }
        };

        _gridLogs.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = AppTheme.NavyPrimary,
            ForeColor = AppTheme.SecondaryBackground,
                SelectionBackColor = AppTheme.NavyPrimary,
                SelectionForeColor = AppTheme.SecondaryBackground,
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            Padding = new Padding(8, 6, 8, 6),
            Alignment = DataGridViewContentAlignment.MiddleLeft
        };

        _gridLogs.DefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = AppTheme.BackgroundDark,
            ForeColor = AppTheme.TextPrimary,
            Font = AppTheme.FontBody,
            SelectionBackColor = AppTheme.AccentHover,
            SelectionForeColor = Color.White,
            Padding = new Padding(6, 2, 6, 2)
        };

        _gridLogs.Columns.Add(new DataGridViewTextBoxColumn { Name = "Timestamp", HeaderText = "Timestamp", FillWeight = 22 });
        _gridLogs.Columns.Add(new DataGridViewTextBoxColumn { Name = "Status", HeaderText = "Status / Event", FillWeight = 20 });
        _gridLogs.Columns.Add(new DataGridViewTextBoxColumn { Name = "Amount", HeaderText = "Paid (Rs.)", FillWeight = 16 });
        _gridLogs.Columns.Add(new DataGridViewTextBoxColumn { Name = "Remaining", HeaderText = "Remaining (Rs.)", FillWeight = 16 });
        _gridLogs.Columns.Add(new DataGridViewTextBoxColumn { Name = "User", HeaderText = "Handled By", FillWeight = 14 });
        _gridLogs.Columns.Add(new DataGridViewTextBoxColumn { Name = "Notes", HeaderText = "Notes / Description", FillWeight = 32 });

        var content = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(20),
            BackColor = AppTheme.BackgroundDark
        };
        content.Controls.Add(_gridLogs);

        Controls.Add(content);
        Controls.Add(footer);
        Controls.Add(header);
    }

    private async Task LoadLogsAsync()
    {
        try
        {
            var logs = await _supplyService.GetHistoryLogsAsync();
            var filtered = logs.Where(x => x.SupplyShipmentId == _shipmentId || x.InvoiceNumber == _invoiceNumber).ToList();

            _gridLogs.Rows.Clear();
            foreach (var log in filtered)
            {
                _gridLogs.Rows.Add(
                    log.LoggedAt.ToString("dd-MMM-yyyy hh:mm tt"),
                    log.Status,
                    log.PaidAmount.ToString("N2"),
                    log.RemainingAmount.ToString("N2"),
                    string.IsNullOrWhiteSpace(log.HandledBy) ? "System" : log.HandledBy,
                    log.Notes ?? ""
                );
            }
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Failed to load shipment history logs: {ex.Message}");
        }
    }
}
