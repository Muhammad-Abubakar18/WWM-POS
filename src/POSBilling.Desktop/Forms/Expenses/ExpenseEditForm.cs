using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using POSBilling.Business.DTOs;
using POSBilling.Business.Interfaces;
using POSBilling.Desktop.Helpers;
using Microsoft.Extensions.DependencyInjection;

namespace POSBilling.Desktop.Forms.Expenses;

public sealed class ExpenseEditForm : Form
{
    private readonly IExpenseService _expenseService;
    private readonly int? _expenseId;

    private TextBox _txtDescription = null!;
    private TextBox _txtAmount = null!;
    private TextBox _txtNotes = null!;
    private ComboBox _cmbCategory = null!;
    private DateTimePicker _dtpDate = null!;
    private Button _btnSave = null!;
    private Button _btnCancel = null!;

    public ExpenseEditForm(IServiceProvider serviceProvider, int? expenseId = null)
    {
        _expenseService = serviceProvider.GetRequiredService<IExpenseService>();
        _expenseId = expenseId;

        InitializeComponent();
        if (_expenseId.HasValue)
        {
            Load += async (_, __) => await LoadExpenseAsync();
        }
    }

    private void InitializeComponent()
    {
        Text = _expenseId.HasValue ? "HS fitness & sports — Edit Expense" : "HS fitness & sports — Add Expense";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        Size = new Size(540, 560);
        BackColor = AppTheme.BackgroundDark;
        ForeColor = AppTheme.TextPrimary;
        Font = AppTheme.FontBody;

        var container = new Panel { Dock = DockStyle.Fill, Padding = new Padding(28), BackColor = AppTheme.BackgroundDark };

        var lblTitle = new Label
        {
            Text = _expenseId.HasValue ? "✏ Edit Expense Record" : "＋ Add Expense Record",
            Font = AppTheme.FontTitle,
            ForeColor = AppTheme.TextPrimary,
            AutoSize = true,
            Location = new Point(28, 16)
        };

        var lblSubtitle = new Label
        {
            Text = "Record store operational overhead costs and assign categories.",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            AutoSize = true,
            Location = new Point(28, 48)
        };

        int y = 84;

        // Description
        var lblDesc = new Label { Text = "Description / Title *", ForeColor = AppTheme.TextPrimary, Font = AppTheme.FontBodyBold, AutoSize = true, Location = new Point(28, y) };
        _txtDescription = new TextBox { Width = 468, Font = AppTheme.FontBody };
        var pnlDesc = AppTheme.WrapInputPanel(_txtDescription, "e.g. Electric bill, shop rent, staff wages");
        pnlDesc.Location = new Point(28, y + 22);
        pnlDesc.Width = 468;

        y += 72;
        // Category + Amount Row
        var lblCat = new Label { Text = "Expense Category *", ForeColor = AppTheme.TextPrimary, Font = AppTheme.FontBodyBold, AutoSize = true, Location = new Point(28, y) };
        _cmbCategory = new ComboBox { Width = 224, DropDownStyle = ComboBoxStyle.DropDownList, Font = AppTheme.FontBody, Location = new Point(28, y + 24) };
        _cmbCategory.Items.AddRange(new object[] { "Rent", "Utility Bills", "Salaries / Wages", "Marketing / Ad", "Sports Gear Purchase", "Local Taxes", "Repairs & Maintenance", "Others" });
        _cmbCategory.SelectedIndex = 0;

        var lblAmt = new Label { Text = "Amount (PKR) *", ForeColor = AppTheme.TextPrimary, Font = AppTheme.FontBodyBold, AutoSize = true, Location = new Point(272, y) };
        _txtAmount = new TextBox { Width = 224, Font = new Font("Segoe UI", 11f, FontStyle.Bold), ForeColor = AppTheme.AccentDanger };
        var pnlAmt = AppTheme.WrapInputPanel(_txtAmount, "0.00");
        pnlAmt.Location = new Point(272, y + 22);
        pnlAmt.Width = 224;

        y += 76;
        // Date
        var lblDate = new Label { Text = "Expense Date *", ForeColor = AppTheme.TextPrimary, Font = AppTheme.FontBodyBold, AutoSize = true, Location = new Point(28, y) };
        _dtpDate = new DateTimePicker { Format = DateTimePickerFormat.Short, Width = 468, Location = new Point(28, y + 24), Font = AppTheme.FontBody };

        y += 72;
        // Notes
        var lblNote = new Label { Text = "Notes / Reference (Optional)", ForeColor = AppTheme.TextPrimary, Font = AppTheme.FontBodyBold, AutoSize = true, Location = new Point(28, y) };
        _txtNotes = new TextBox { Width = 468, Height = 56, Multiline = true, Font = AppTheme.FontBody, PlaceholderText = "Invoice number, recipient, payment receipt reference (optional)" };
        _txtNotes.Location = new Point(28, y + 22);

        y += 94;
        _btnCancel = new Button { Text = "Cancel", Width = 110, Height = 42, Location = new Point(246, y) };
        AppTheme.StyleSecondaryButton(_btnCancel);
        _btnCancel.Click += (_, __) => DialogResult = DialogResult.Cancel;

        _btnSave = new Button { Text = _expenseId.HasValue ? "Save Changes" : "Create Expense", Width = 140, Height = 42, Location = new Point(366, y) };
        AppTheme.StylePrimaryButton(_btnSave);
        _btnSave.Click += async (_, __) => await SaveAsync();

        container.Controls.AddRange(new Control[]
        {
            lblTitle, lblSubtitle,
            lblDesc, pnlDesc,
            lblCat, _cmbCategory,
            lblAmt, pnlAmt,
            lblDate, _dtpDate,
            lblNote, _txtNotes,
            _btnCancel, _btnSave
        });

        Controls.Add(container);
    }

    private async Task LoadExpenseAsync()
    {
        try
        {
            var e = await _expenseService.GetByIdAsync(_expenseId!.Value);
            if (e is not null)
            {
                _txtDescription.Text = e.Description;
                _txtAmount.Text      = e.Amount.ToString("0.##");
                _dtpDate.Value       = e.ExpenseDate;
                _txtNotes.Text       = e.Notes ?? string.Empty;

                var idx = _cmbCategory.Items.IndexOf(e.Category);
                _cmbCategory.SelectedIndex = idx >= 0 ? idx : 0;
            }
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Failed to load expense: {ex.Message}");
        }
    }

    private async Task SaveAsync()
    {
        var desc = _txtDescription.Text.Trim();
        if (string.IsNullOrWhiteSpace(desc))
        {
            UIHelper.ShowWarning("Description is required.");
            _txtDescription.Focus();
            return;
        }

        if (!decimal.TryParse(_txtAmount.Text, out var amount) || amount <= 0)
        {
            UIHelper.ShowWarning("Please enter a valid positive expense amount.");
            _txtAmount.Focus();
            return;
        }

        var category = _cmbCategory.SelectedItem?.ToString() ?? "Others";
        var dto = new CreateExpenseDto(desc, category, amount, _dtpDate.Value.Date, string.IsNullOrWhiteSpace(_txtNotes.Text) ? null : _txtNotes.Text.Trim());

        try
        {
            if (_expenseId.HasValue)
            {
                await _expenseService.UpdateAsync(_expenseId.Value, dto);
                UIHelper.ShowSuccess($"Expense '{desc}' updated successfully.");
            }
            else
            {
                await _expenseService.CreateAsync(dto);
                UIHelper.ShowSuccess($"Expense '{desc}' logged successfully.");
            }

            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Save failed: {ex.Message}");
        }
    }
}
