using Microsoft.Extensions.DependencyInjection;
using POSBilling.Common.Enums;
using POSBilling.Data.Context;
using POSBilling.Desktop.Helpers;

namespace POSBilling.Desktop.Forms.Users;

/// <summary>
/// Dialog allowing users (or accidentally demoted admins) to switch/restore their active role.
/// </summary>
public sealed class RoleSwitchDialog : Form
{
    private readonly IServiceProvider _serviceProvider;
    private ComboBox _cmbRole = null!;
    private Button _btnConfirm = null!;
    private Button _btnCancel = null!;

    public RoleSwitchDialog(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
        InitializeComponent();
    }

    private void InitializeComponent()
    {
        Text = "Switch / Restore User Role";
        Size = new Size(480, 320);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = AppTheme.BackgroundDark;
        ForeColor = AppTheme.TextPrimary;
        Font = AppTheme.FontBody;

        var panel = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(24),
            BackColor = AppTheme.BackgroundCard
        };

        var lblTitle = new Label
        {
            Text = "👑 Switch Active Role",
            Font = new Font("Segoe UI", 13f, FontStyle.Bold),
            ForeColor = AppTheme.AccentPrimary,
            AutoSize = true,
            Location = new Point(24, 20)
        };

        var lblDesc = new Label
        {
            Text = $"Select the role for {SessionManager.CurrentUsername ?? "Current User"} ({SessionManager.CurrentFullName ?? "User"}).\n" +
                   "Switch to 'System Administrator (Owner)' to unlock all sidebar tabs and modules.",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            Location = new Point(24, 52),
            Size = new Size(415, 38)
        };

        var lblRolePrompt = new Label
        {
            Text = "Target Role:",
            Font = AppTheme.FontBodyBold,
            ForeColor = AppTheme.TextPrimary,
            Location = new Point(24, 105),
            AutoSize = true
        };

        _cmbRole = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
            Location = new Point(24, 130),
            Width = 415,
            Height = 36
        };

        _cmbRole.Items.Add("👑 System Administrator (Owner) — Full Access to All Tabs");
        _cmbRole.Items.Add("🛡️ Sub-Admin — Products, Inventory, Sales & Reports");
        _cmbRole.Items.Add("💼 Cashier — Billing & POS Only");

        // Default to Owner if currently Cashier or SubAdmin so user can easily restore full admin
        if (SessionManager.CurrentRole == UserRole.Cashier)
        {
            _cmbRole.SelectedIndex = 0; // Default to Owner for easy recovery
        }
        else if (SessionManager.CurrentRole == UserRole.SubAdmin)
        {
            _cmbRole.SelectedIndex = 0;
        }
        else
        {
            _cmbRole.SelectedIndex = 0;
        }

        var btnPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 55,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(0, 8, 10, 8),
            BackColor = Color.Transparent
        };

        _btnConfirm = new Button
        {
            Text = "✓ Apply Role & Unlock Tabs",
            Width = 220,
            Height = 38,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        AppTheme.StylePrimaryButton(_btnConfirm);
        _btnConfirm.Click += async (s, e) => await ApplyRoleChangeAsync();

        _btnCancel = new Button
        {
            Text = "Cancel",
            Width = 90,
            Height = 38,
            Font = new Font("Segoe UI", 9.5f),
            Cursor = Cursors.Hand
        };
        AppTheme.StyleSecondaryButton(_btnCancel);
        _btnCancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };

        btnPanel.Controls.Add(_btnConfirm);
        btnPanel.Controls.Add(_btnCancel);

        panel.Controls.Add(lblTitle);
        panel.Controls.Add(lblDesc);
        panel.Controls.Add(lblRolePrompt);
        panel.Controls.Add(_cmbRole);
        panel.Controls.Add(btnPanel);

        Controls.Add(panel);
    }

    private async Task ApplyRoleChangeAsync()
    {
        UserRole selectedRole = _cmbRole.SelectedIndex switch
        {
            0 => UserRole.Owner,
            1 => UserRole.SubAdmin,
            _ => UserRole.Cashier
        };

        try
        {
            _btnConfirm.Enabled = false;

            using (var scope = _serviceProvider.CreateScope())
            {
                var dbContext = scope.ServiceProvider.GetRequiredService<POSBillingDbContext>();
                var currentId = SessionManager.CurrentUserId;
                var currentUsername = SessionManager.CurrentUsername;

                var user = dbContext.Users.FirstOrDefault(u => 
                    (currentId.HasValue && u.Id == currentId.Value) || 
                    (!string.IsNullOrEmpty(currentUsername) && u.Username == currentUsername) ||
                    u.Username == "admin");

                if (user != null)
                {
                    user.Role = selectedRole;
                    await dbContext.SaveChangesAsync();
                }
            }

            SessionManager.UpdateCurrentRole(selectedRole);

            UIHelper.ShowSuccess(
                $"Role successfully switched to {(selectedRole == UserRole.Owner ? "System Administrator (Owner)" : selectedRole.ToString())}!\n\n" +
                "All navigation tabs and permissions have been updated immediately.",
                "Role Updated"
            );

            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Failed to update role: {ex.Message}");
            _btnConfirm.Enabled = true;
        }
    }
}
