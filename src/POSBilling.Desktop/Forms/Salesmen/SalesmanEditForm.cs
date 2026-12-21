using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using POSBilling.Business.DTOs;
using POSBilling.Business.Interfaces;
using POSBilling.Common.Enums;
using POSBilling.Desktop.Helpers;
using Microsoft.Extensions.DependencyInjection;

namespace POSBilling.Desktop.Forms.Salesmen;

public sealed class SalesmanEditForm : Form
{
    private readonly ISalesmanService _salesmanService;
    private readonly int? _salesmanId;

    private TextBox _txtName = null!;
    private TextBox _txtPhone = null!;
    private TextBox _txtEmail = null!;
    private ComboBox _cmbCommissionBasis = null!;
    private Label _lblCommission = null!;
    private TextBox _txtCommission = null!;
    private TextBox _txtMonthlySalary = null!;
    private Button _btnSave = null!;
    private Button _btnCancel = null!;

    public SalesmanEditForm(IServiceProvider serviceProvider, int? salesmanId = null)
    {
        _salesmanService = serviceProvider.GetRequiredService<ISalesmanService>();
        _salesmanId = salesmanId;
        
        InitializeComponent();
        if (_salesmanId.HasValue)
        {
            Load += async (_, __) => await LoadSalesmanAsync();
        }
    }

    private void InitializeComponent()
    {
        Text = _salesmanId.HasValue ? "Walk & Wear Mall — Edit Salesman" : "Walk & Wear Mall — Add Salesman";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        Size = new Size(560, 685);
        BackColor = AppTheme.BackgroundDark;
        ForeColor = AppTheme.TextPrimary;
        Font = AppTheme.FontBody;

        var container = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(28),
            BackColor = AppTheme.BackgroundDark
        };

        var lblTitle = new Label
        {
            Text = _salesmanId.HasValue ? "✏ Edit Salesman" : "＋ Add New Salesman",
            Font = AppTheme.FontTitle,
            ForeColor = AppTheme.TextPrimary,
            AutoSize = true,
            Location = new Point(28, 20)
        };

        var lblSubtitle = new Label
        {
            Text = "Fill in salesman contact info, commission basis, and rate for sales & profit reports.",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(28, 52)
        };

        // Form Fields
        int y = 90;

        var lblName = new Label { Text = "Full Name *", ForeColor = AppTheme.TextPrimary, Font = AppTheme.FontBodyBold, AutoSize = true, Location = new Point(28, y) };
        _txtName = new TextBox { Width = 468, Font = AppTheme.FontBody };
        var pnlName = AppTheme.WrapInputPanel(_txtName, "Enter full name (required)");
        pnlName.Location = new Point(28, y + 22);
        pnlName.Width = 468;

        y += 74;
        var lblPhone = new Label { Text = "Phone Number", ForeColor = AppTheme.TextPrimary, Font = AppTheme.FontBodyBold, AutoSize = true, Location = new Point(28, y) };
        _txtPhone = new TextBox { Width = 468, Font = AppTheme.FontBody };
        var pnlPhone = AppTheme.WrapInputPanel(_txtPhone, "Phone or mobile number (optional)");
        pnlPhone.Location = new Point(28, y + 22);
        pnlPhone.Width = 468;

        y += 74;
        var lblEmail = new Label { Text = "Email Address", ForeColor = AppTheme.TextPrimary, Font = AppTheme.FontBodyBold, AutoSize = true, Location = new Point(28, y) };
        _txtEmail = new TextBox { Width = 468, Font = AppTheme.FontBody };
        var pnlEmail = AppTheme.WrapInputPanel(_txtEmail, "Email address (optional)");
        pnlEmail.Location = new Point(28, y + 22);
        pnlEmail.Width = 468;

        y += 74;
        var lblBasis = new Label { Text = "Commission Type / Basis", ForeColor = AppTheme.TextPrimary, Font = AppTheme.FontBodyBold, AutoSize = true, Location = new Point(28, y), UseMnemonic = false };
        _cmbCommissionBasis = new ComboBox
        {
            Width = 468,
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = AppTheme.FontBody,
            BackColor = AppTheme.BackgroundInput,
            ForeColor = AppTheme.TextPrimary,
            Location = new Point(28, y + 22)
        };
        _cmbCommissionBasis.Items.AddRange(new object[]
        {
            "% of Whole Sale (Net Revenue)",
            "% of Profit (Net Revenue - COGS)",
            "Per Product / Unit Sold (Fixed PKR)"
        });
        _cmbCommissionBasis.SelectedIndex = 0;
        _cmbCommissionBasis.SelectedIndexChanged += (_, __) => UpdateCommissionLabel();

        y += 70;
        _lblCommission = new Label { Text = "Commission Rate (%)", ForeColor = AppTheme.TextPrimary, Font = AppTheme.FontBodyBold, AutoSize = true, Location = new Point(28, y), UseMnemonic = false };
        _txtCommission = new TextBox { Width = 468, Font = AppTheme.FontBody, Text = "0" };
        var pnlComm = AppTheme.WrapInputPanel(_txtCommission, "Commission rate % (e.g. 2.5) or PKR per unit");
        pnlComm.Location = new Point(28, y + 22);
        pnlComm.Width = 468;

        y += 74;
        var lblSalary = new Label { Text = "Base Monthly Salary (PKR)", ForeColor = AppTheme.TextPrimary, Font = AppTheme.FontBodyBold, AutoSize = true, Location = new Point(28, y), UseMnemonic = false };
        _txtMonthlySalary = new TextBox { Width = 468, Font = AppTheme.FontBody, Text = "0" };
        var pnlSalary = AppTheme.WrapInputPanel(_txtMonthlySalary, "Base monthly salary in PKR (e.g. 25000, or 0 if commission-only)");
        pnlSalary.Location = new Point(28, y + 22);
        pnlSalary.Width = 468;

        // Bottom Actions
        y += 84;
        _btnCancel = new Button { Text = "Cancel", Width = 110, Height = 42, Location = new Point(246, y) };
        AppTheme.StyleSecondaryButton(_btnCancel);
        _btnCancel.Click += (_, __) => DialogResult = DialogResult.Cancel;

        _btnSave = new Button { Text = _salesmanId.HasValue ? "Save Changes" : "Create Salesman", Width = 150, Height = 42, Location = new Point(366, y) };
        AppTheme.StylePrimaryButton(_btnSave);
        _btnSave.Click += async (_, __) => await SaveAsync();

        container.Controls.AddRange(new Control[]
        {
            lblTitle, lblSubtitle,
            lblName, pnlName,
            lblPhone, pnlPhone,
            lblEmail, pnlEmail,
            lblBasis, _cmbCommissionBasis,
            _lblCommission, pnlComm,
            lblSalary, pnlSalary,
            _btnCancel, _btnSave
        });

        Controls.Add(container);
    }

    private void UpdateCommissionLabel()
    {
        if (_lblCommission == null || _cmbCommissionBasis == null) return;
        _lblCommission.Text = _cmbCommissionBasis.SelectedIndex switch
        {
            1 => "Profit Commission Rate (%)",
            2 => "Commission Amount per Product / Unit (PKR)",
            _ => "Whole Sale Commission Rate (%)"
        };
    }

    private CommissionBasis GetSelectedBasis() => _cmbCommissionBasis.SelectedIndex switch
    {
        1 => CommissionBasis.PercentOfProfit,
        2 => CommissionBasis.PerUnit,
        _ => CommissionBasis.PercentOfSale
    };

    private async Task LoadSalesmanAsync()
    {
        try
        {
            var s = await _salesmanService.GetByIdAsync(_salesmanId!.Value);
            if (s is not null)
            {
                _txtName.Text       = s.Name;
                _txtPhone.Text      = s.Phone ?? string.Empty;
                _txtEmail.Text      = s.Email ?? string.Empty;
                _cmbCommissionBasis.SelectedIndex = s.CommissionBasis switch
                {
                    CommissionBasis.PercentOfProfit => 1,
                    CommissionBasis.PerUnit => 2,
                    _ => 0
                };
                UpdateCommissionLabel();
                _txtCommission.Text = s.CommissionRate.ToString("0.##");
                _txtMonthlySalary.Text = s.MonthlySalary.ToString("0.##");
            }
        }
        catch (Exception ex) 
        { 
            UIHelper.ShowError($"Failed to load salesman: {ex.Message}"); 
        }
    }

    private async Task SaveAsync()
    {
        var name = _txtName.Text.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            UIHelper.ShowWarning("Salesman full name is required.");
            _txtName.Focus();
            return;
        }

        var basis = GetSelectedBasis();
        if (!decimal.TryParse(_txtCommission.Text, out var commRate) || commRate < 0 ||
            (basis != CommissionBasis.PerUnit && commRate > 100))
        {
            UIHelper.ShowWarning(basis == CommissionBasis.PerUnit
                ? "Please enter a valid non-negative amount per product (PKR)."
                : "Please enter a valid commission rate percentage (0 - 100%).");
            _txtCommission.Focus();
            return;
        }

        if (!decimal.TryParse(_txtMonthlySalary.Text, out var monthlySalary) || monthlySalary < 0)
        {
            UIHelper.ShowWarning("Please enter a valid non-negative Base Monthly Salary (0 or more).");
            _txtMonthlySalary.Focus();
            return;
        }

        var dto = new CreateSalesmanDto(name, _txtPhone.Text.Trim(), _txtEmail.Text.Trim(), commRate, basis, monthlySalary);
        try
        {
            if (_salesmanId.HasValue)
            {
                await _salesmanService.UpdateAsync(_salesmanId.Value, dto);
                UIHelper.ShowSuccess($"Salesman '{name}' updated successfully.");
            }
            else
            {
                await _salesmanService.CreateAsync(dto);
                UIHelper.ShowSuccess($"Salesman '{name}' created successfully.");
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
