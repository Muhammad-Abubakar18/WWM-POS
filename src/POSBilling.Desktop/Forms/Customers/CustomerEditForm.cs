using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Extensions.DependencyInjection;
using POSBilling.Business.DTOs;
using POSBilling.Business.Interfaces;
using POSBilling.Desktop.Helpers;

namespace POSBilling.Desktop.Forms.Customers;

public sealed class CustomerEditForm : Form
{
    private readonly ICustomerService _customerService;
    private readonly int? _customerId;
    private CustomerDto? _customer;

    private TextBox _txtName = null!;
    private TextBox _txtPhone = null!;
    private TextBox _txtEmail = null!;
    private TextBox _txtAddress = null!;
    private CheckBox _chkActive = null!;
    private Button _btnSave = null!;
    private Button _btnCancel = null!;

    public CustomerEditForm(IServiceProvider serviceProvider, int? customerId = null)
    {
        _customerService = serviceProvider.GetRequiredService<ICustomerService>();
        _customerId = customerId;

        InitializeUI();
    }

    private void InitializeUI()
    {
        bool isEdit = _customerId.HasValue;
        Text = isEdit ? "Edit Customer Details" : "Add New Customer";
        AutoScaleMode = AutoScaleMode.None;
        ClientSize = new Size(540, 520);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = AppTheme.BackgroundDark;
        ForeColor = AppTheme.TextPrimary;
        Font = AppTheme.FontBody;

        // Header Panel
        var headerPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 70,
            BackColor = AppTheme.BackgroundPanel,
            Padding = new Padding(22, 10, 22, 10)
        };
        headerPanel.Paint += (s, e) =>
        {
            using var pen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawLine(pen, 0, headerPanel.Height - 1, headerPanel.Width, headerPanel.Height - 1);
        };

        var lblTitle = new Label
        {
            Text = isEdit ? "✏️ Edit Customer Profile" : "➕ Add New Customer",
            Font = new Font("Segoe UI", 12.5f, FontStyle.Bold),
            ForeColor = AppTheme.TextPrimary,
            Location = new Point(20, 10),
            AutoSize = true
        };

        var lblSubtitle = new Label
        {
            Text = "Customer contact information is used for WhatsApp messaging and sales history.",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            Location = new Point(22, 40),
            AutoSize = true
        };

        headerPanel.Controls.Add(lblTitle);
        headerPanel.Controls.Add(lblSubtitle);

        // Content Area
        var contentPanel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.BackgroundDark,
            Padding = new Padding(22, 14, 22, 14)
        };

        int y = 84;

        // Customer Name
        var lblNameTag = new Label
        {
            Text = "Customer Full Name *",
            Font = AppTheme.FontBodyBold,
            ForeColor = AppTheme.TextPrimary,
            Location = new Point(22, y),
            AutoSize = true
        };
        _txtName = new TextBox { Width = 496, Font = AppTheme.FontBody };
        var pnlName = AppTheme.WrapInputPanel(_txtName, "e.g. Asad Ullah Khan");
        pnlName.Location = new Point(22, y + 20);
        pnlName.Width = 496;

        y += 70;

        // Phone / WhatsApp
        var lblPhoneTag = new Label
        {
            Text = "Phone / WhatsApp Number",
            Font = AppTheme.FontBodyBold,
            ForeColor = AppTheme.TextPrimary,
            Location = new Point(22, y),
            AutoSize = true
        };
        _txtPhone = new TextBox { Width = 496, Font = AppTheme.FontBody };
        var pnlPhone = AppTheme.WrapInputPanel(_txtPhone, "e.g. 0300-1234567");
        pnlPhone.Location = new Point(22, y + 20);
        pnlPhone.Width = 496;

        y += 70;

        // Email
        var lblEmailTag = new Label
        {
            Text = "Email Address (Optional)",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            Location = new Point(22, y),
            AutoSize = true
        };
        _txtEmail = new TextBox { Width = 496, Font = AppTheme.FontBody };
        var pnlEmail = AppTheme.WrapInputPanel(_txtEmail, "e.g. asad@gmail.com");
        pnlEmail.Location = new Point(22, y + 18);
        pnlEmail.Width = 496;

        y += 66;

        // Address
        var lblAddressTag = new Label
        {
            Text = "Address / City (Optional)",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            Location = new Point(22, y),
            AutoSize = true
        };
        _txtAddress = new TextBox { Width = 496, Font = AppTheme.FontBody };
        var pnlAddress = AppTheme.WrapInputPanel(_txtAddress, "e.g. Saddar Road, Peshawar");
        pnlAddress.Location = new Point(22, y + 18);
        pnlAddress.Width = 496;

        y += 66;

        // Active Checkbox
        _chkActive = new CheckBox
        {
            Text = "Customer is Active & Enabled",
            Font = AppTheme.FontBodyBold,
            ForeColor = AppTheme.AccentSuccess,
            Location = new Point(22, y),
            AutoSize = true,
            Checked = true
        };

        contentPanel.Controls.AddRange(new Control[]
        {
            lblNameTag, pnlName,
            lblPhoneTag, pnlPhone,
            lblEmailTag, pnlEmail,
            lblAddressTag, pnlAddress,
            _chkActive
        });

        // Bottom Action Bar
        var bottomPanel = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 65,
            BackColor = AppTheme.BackgroundPanel,
            Padding = new Padding(22, 12, 22, 12)
        };
        bottomPanel.Paint += (s, e) =>
        {
            using var pen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawLine(pen, 0, 0, bottomPanel.Width, 0);
        };

        _btnCancel = new Button
        {
            Text = "Cancel",
            Size = new Size(100, 40),
            Location = new Point(246, 12),
            Cursor = Cursors.Hand
        };
        AppTheme.StyleSecondaryButton(_btnCancel);
        _btnCancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };

        _btnSave = new Button
        {
            Text = isEdit ? "✓ Save Changes" : "✓ Add Customer",
            Size = new Size(160, 40),
            Location = new Point(358, 12),
            Cursor = Cursors.Hand
        };
        AppTheme.StylePrimaryButton(_btnSave);
        _btnSave.Click += async (s, e) => await SaveAsync();

        bottomPanel.Controls.Add(_btnCancel);
        bottomPanel.Controls.Add(_btnSave);

        AcceptButton = _btnSave;
        CancelButton = _btnCancel;

        Controls.Add(contentPanel);
        Controls.Add(bottomPanel);
        Controls.Add(headerPanel);

        if (isEdit)
        {
            Shown += async (s, e) => await LoadCustomerDataAsync();
        }
        else
        {
            Shown += (s, e) => _txtName.Focus();
        }
    }

    private async Task LoadCustomerDataAsync()
    {
        if (!_customerId.HasValue) return;

        try
        {
            _customer = await _customerService.GetByIdAsync(_customerId.Value);
            if (_customer != null)
            {
                _txtName.Text = _customer.Name;
                _txtPhone.Text = _customer.Phone ?? "";
                _txtEmail.Text = _customer.Email ?? "";
                _txtAddress.Text = _customer.Address ?? "";
                _chkActive.Checked = _customer.IsActive;
            }
            _txtName.Focus();
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Failed to load customer: {ex.Message}");
        }
    }

    private async Task SaveAsync()
    {
        var name = _txtName.Text.Trim();
        var phone = _txtPhone.Text.Trim();
        var email = _txtEmail.Text.Trim();
        var address = _txtAddress.Text.Trim();

        if (string.IsNullOrWhiteSpace(name))
        {
            UIHelper.ShowWarning("Please enter customer name.");
            _txtName.Focus();
            return;
        }

        try
        {
            _btnSave.Enabled = false;

            if (_customerId.HasValue)
            {
                var updateDto = new UpdateCustomerDto(
                    _customerId.Value,
                    name,
                    string.IsNullOrWhiteSpace(phone) ? null : phone,
                    string.IsNullOrWhiteSpace(email) ? null : email,
                    string.IsNullOrWhiteSpace(address) ? null : address,
                    _chkActive.Checked
                );
                await _customerService.UpdateAsync(updateDto);
                UIHelper.ShowSuccess($"Customer '{name}' updated successfully.");
            }
            else
            {
                var createDto = new CreateCustomerDto(
                    name,
                    string.IsNullOrWhiteSpace(phone) ? null : phone,
                    string.IsNullOrWhiteSpace(email) ? null : email,
                    string.IsNullOrWhiteSpace(address) ? null : address
                );
                await _customerService.CreateAsync(createDto);
                UIHelper.ShowSuccess($"Customer '{name}' added successfully.");
            }

            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            _btnSave.Enabled = true;
            UIHelper.ShowError($"Failed to save customer: {ex.Message}");
        }
    }
}
