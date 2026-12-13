using System;
using System.Drawing;
using System.Windows.Forms;
using POSBilling.Desktop.Helpers;

namespace POSBilling.Desktop.Forms.Billing;

public enum ReceiptAction
{
    Print,
    Download,
    Skip
}

public class ReceiptActionForm : Form
{
    public ReceiptAction SelectedAction { get; private set; } = ReceiptAction.Skip;
    public int SelectedCopies { get; private set; } = 1;

    public ReceiptActionForm(string invoiceNumber, decimal totalAmount, int defaultCopies = 1, bool isReprint = false)
    {
        SelectedCopies = Math.Clamp(defaultCopies, 1, 3);
        InitializeUI(invoiceNumber, totalAmount, isReprint);
    }

    private void InitializeUI(string invoiceNumber, decimal totalAmount, bool isReprint = false)
    {
        Text = isReprint ? $"Reprint Receipt — {invoiceNumber}" : "Order Completed — Print Receipt";
        Size = new Size(560, 540);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = AppTheme.BackgroundPanel;
        Font = AppTheme.FontBody;

        var mainPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(24),
            ColumnCount = 1,
            RowCount = 5
        };
        mainPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        mainPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        mainPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        mainPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        mainPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        // 1. Success or Reprint Title Header
        var lblSuccess = new Label
        {
            Text = isReprint ? "🖨️  Reprint Receipt" : "✔  Order Completed Successfully!",
            Font = new Font("Segoe UI", 14f, FontStyle.Bold),
            ForeColor = isReprint ? AppTheme.AccentPrimary : AppTheme.AccentSuccess,
            AutoSize = true,
            TextAlign = ContentAlignment.MiddleCenter,
            Dock = DockStyle.Top,
            Margin = new Padding(0, 0, 0, 14)
        };

        // 2. Info Summary Card
        var pnlInfoCard = new Panel
        {
            BackColor = AppTheme.BackgroundDark,
            Dock = DockStyle.Top,
            Height = 85,
            Margin = new Padding(0, 0, 0, 14),
            Padding = new Padding(16, 10, 16, 10)
        };

        pnlInfoCard.Paint += (s, e) =>
        {
            using var pen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, pnlInfoCard.Width - 1, pnlInfoCard.Height - 1);
        };

        var infoTable = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 2,
            Margin = new Padding(0)
        };
        infoTable.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130f));
        infoTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        infoTable.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));
        infoTable.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));

        var lblInvKey = new Label
        {
            Text = "Invoice No:",
            Font = AppTheme.FontBodyBold,
            ForeColor = AppTheme.TextSecondary,
            Anchor = AnchorStyles.Left,
            AutoSize = true
        };

        var lblInvVal = new Label
        {
            Text = invoiceNumber,
            Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
            ForeColor = AppTheme.TextPrimary,
            Anchor = AnchorStyles.Left,
            AutoSize = true
        };

        var lblTotalKey = new Label
        {
            Text = "Total Amount:",
            Font = AppTheme.FontBodyBold,
            ForeColor = AppTheme.TextSecondary,
            Anchor = AnchorStyles.Left,
            AutoSize = true
        };

        var lblTotalVal = new Label
        {
            Text = UIHelper.FormatCurrency(totalAmount),
            Font = new Font("Segoe UI", 12f, FontStyle.Bold),
            ForeColor = AppTheme.AccentPrimary,
            Anchor = AnchorStyles.Left,
            AutoSize = true
        };

        infoTable.Controls.Add(lblInvKey, 0, 0);
        infoTable.Controls.Add(lblInvVal, 1, 0);
        infoTable.Controls.Add(lblTotalKey, 0, 1);
        infoTable.Controls.Add(lblTotalVal, 1, 1);

        pnlInfoCard.Controls.Add(infoTable);

        // 3. Copies Selection Row
        var pnlCopies = new Panel
        {
            Dock = DockStyle.Top,
            Height = 40,
            Margin = new Padding(0, 0, 0, 14)
        };

        var lblCopiesTitle = new Label
        {
            Text = "🖨️ Number of Copies:",
            Font = AppTheme.FontBodyBold,
            ForeColor = AppTheme.TextPrimary,
            Location = new Point(0, 8),
            AutoSize = true
        };

        var cmbCopies = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = new Font("Segoe UI", 10f, FontStyle.Bold),
            Width = 240,
            Location = new Point(170, 4)
        };
        cmbCopies.Items.AddRange(new object[]
        {
            "1 Copy (Customer Only)",
            "2 Copies (Customer + Store)",
            "3 Copies"
        });
        cmbCopies.SelectedIndex = Math.Clamp(SelectedCopies - 1, 0, 2);
        cmbCopies.SelectedIndexChanged += (s, e) =>
        {
            SelectedCopies = cmbCopies.SelectedIndex + 1;
        };

        pnlCopies.Controls.Add(lblCopiesTitle);
        pnlCopies.Controls.Add(cmbCopies);

        // 4. Question Prompt
        var lblQuestion = new Label
        {
            Text = "What would you like to do with the receipt?",
            Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
            ForeColor = AppTheme.TextPrimary,
            AutoSize = true,
            Dock = DockStyle.Top,
            Margin = new Padding(0, 0, 0, 12)
        };

        // 5. Action Buttons Container
        var pnlButtons = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            RowCount = 3,
            ColumnCount = 1,
            Margin = new Padding(0)
        };

        var btnPrint = new Button
        {
            Text = "🖨️   Print Receipt",
            Height = 44,
            Dock = DockStyle.Top,
            Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 0, 0, 10)
        };
        AppTheme.StylePrimaryButton(btnPrint);
        btnPrint.Click += (s, e) =>
        {
            SelectedAction = ReceiptAction.Print;
            DialogResult = DialogResult.OK;
            Close();
        };

        var btnDownload = new Button
        {
            Text = "💾   Download Receipt (Save as Image)",
            Height = 44,
            Dock = DockStyle.Top,
            Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 0, 0, 10)
        };
        AppTheme.StyleCustomColorButton(btnDownload, AppTheme.AccentSuccess);
        btnDownload.Click += (s, e) =>
        {
            SelectedAction = ReceiptAction.Download;
            DialogResult = DialogResult.OK;
            Close();
        };

        var btnSkip = new Button
        {
            Text = isReprint ? "❌   Cancel" : "❌   No / Skip Receipt",
            Height = 44,
            Dock = DockStyle.Top,
            Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
            Cursor = Cursors.Hand,
            Margin = new Padding(0)
        };
        AppTheme.StyleSecondaryButton(btnSkip);
        btnSkip.Click += (s, e) =>
        {
            SelectedAction = ReceiptAction.Skip;
            DialogResult = DialogResult.Cancel;
            Close();
        };

        pnlButtons.Controls.Add(btnPrint, 0, 0);
        pnlButtons.Controls.Add(btnDownload, 0, 1);
        pnlButtons.Controls.Add(btnSkip, 0, 2);

        mainPanel.Controls.Add(lblSuccess, 0, 0);
        mainPanel.Controls.Add(pnlInfoCard, 0, 1);
        mainPanel.Controls.Add(pnlCopies, 0, 2);
        mainPanel.Controls.Add(lblQuestion, 0, 3);
        mainPanel.Controls.Add(pnlButtons, 0, 4);

        Controls.Add(mainPanel);
    }
}
