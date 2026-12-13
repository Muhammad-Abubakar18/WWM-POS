using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using POSBilling.Business.DTOs;
using POSBilling.Business.Interfaces;
using POSBilling.Common.Enums;
using POSBilling.Desktop.Helpers;

namespace POSBilling.Desktop.Forms.Users;

public sealed class UserEditForm : Form
{
    private readonly IUserService _userService;
    private UserDto? _user;

    private TextBox _txtUsername = null!;
    private TextBox _txtFullName = null!;
    private TextBox _txtPassword = null!;
    private ComboBox _cmbRole = null!;
    private Label _lblRoleHint = null!;
    private CheckBox _chkActive = null!;
    private Button _btnSave = null!;
    private Button _btnCancel = null!;

    // Tab Permission Checkboxes
    private readonly Dictionary<string, CheckBox> _tabCheckBoxes = new(StringComparer.OrdinalIgnoreCase);
    private Panel _pnlTabsContainer = null!;
    private Label _lblOwnerNotice = null!;
    private Button _btnSelectAll = null!;
    private Button _btnClearAll = null!;
    private Button _btnPresetCashier = null!;
    private Button _btnPresetManager = null!;

    // Complete list of 18 system tabs
    private static readonly (string Key, string Label)[] AllTabs = new[]
    {
        ("Dashboard", "📊 Dashboard"),
        ("Billing", "🛒 Billing"),
        ("Products", "📦 Products"),
        ("Categories", "🏷️ Categories"),
        ("Brands", "🏷️ Brands"),
        ("Inventory", "📦 Inventory"),
        ("Sales", "🧾 Sales History"),
        ("Reports", "📈 Reports"),
        ("Users", "🧑‍💼 Users"),
        ("Settings", "⚙️ Settings"),
        ("Exchange", "🔄 Exchange / Swap"),
        ("Salesmen", "🧑‍💼 Salesmen"),
        ("Suppliers", "🚚 Suppliers"),
        ("Expenses", "💸 Total Expenses"),
        ("PendingBills", "📋 Pending Bills"),
        ("PendingBillsHistory", "📜 Pending History"),
        ("Measurements", "📏 Measurements"),
        ("OutsourceProducts", "🤝 Outsource Bills"),
        ("Customers", "👥 Customers"),
        ("CustomerLedger", "📒 Customer Ledger")
    };

    public UserEditForm(IUserService userService)
    {
        _userService = userService;

        Text = "HS fitness & sports — Operator Account & Permissions";
        Size = new Size(650, 780);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = AppTheme.BackgroundDark;
        ForeColor = AppTheme.TextPrimary;
        Font = AppTheme.FontBody;

        InitializeUI();
    }

    private void InitializeUI()
    {
        var scrollContainer = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            BackColor = AppTheme.BackgroundDark,
            Padding = new Padding(24, 16, 24, 20)
        };

        var lblTitle = new Label
        {
            Text = "🧑‍💼 Operator Account & Permissions",
            Font = AppTheme.FontTitle,
            ForeColor = AppTheme.TextPrimary,
            AutoSize = true,
            Location = new Point(24, 12)
        };

        var lblSubtitle = new Label
        {
            Text = "Configure operator login credentials and specify which sidebar tabs they can access.",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            AutoSize = true,
            Location = new Point(24, 42)
        };

        int y = 74;

        // Username
        var lblUser = new Label { Text = "Login Username *", ForeColor = AppTheme.TextPrimary, Font = AppTheme.FontBodyBold, AutoSize = true, Location = new Point(24, y) };
        _txtUsername = new TextBox { Width = 560, Font = AppTheme.FontBody };
        var pnlUser = AppTheme.WrapInputPanel(_txtUsername, "e.g. cashier1, manager");
        pnlUser.Location = new Point(24, y + 20);
        pnlUser.Width = 560;

        y += 68;
        // Full Name
        var lblName = new Label { Text = "Full Name *", ForeColor = AppTheme.TextPrimary, Font = AppTheme.FontBodyBold, AutoSize = true, Location = new Point(24, y) };
        _txtFullName = new TextBox { Width = 560, Font = AppTheme.FontBody };
        var pnlName = AppTheme.WrapInputPanel(_txtFullName, "e.g. Muhammad Ali");
        pnlName.Location = new Point(24, y + 20);
        pnlName.Width = 560;

        y += 68;
        // Role Selection
        var lblRole = new Label { Text = "System Access Role *", ForeColor = AppTheme.TextPrimary, Font = AppTheme.FontBodyBold, AutoSize = true, Location = new Point(24, y) };
        _cmbRole = new ComboBox { Width = 560, DropDownStyle = ComboBoxStyle.DropDownList, Font = AppTheme.FontBody, Location = new Point(24, y + 22) };
        _cmbRole.Items.AddRange(new object[] { UserRole.Owner, UserRole.SubAdmin, UserRole.Cashier });
        _cmbRole.SelectedIndex = 2; // Default to Cashier
        _cmbRole.SelectedIndexChanged += OnRoleSelectionChanged;

        _lblRoleHint = new Label
        {
            Text = "🔒 Super Admin (Owner) role cannot be changed to Cashier or Sub Admin.",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.AccentWarning,
            AutoSize = true,
            Location = new Point(24, y + 50),
            Visible = false
        };

        y += 74;
        // Password
        var lblPwd = new Label { Text = "Password * (min 4 characters)", ForeColor = AppTheme.TextPrimary, Font = AppTheme.FontBodyBold, AutoSize = true, Location = new Point(24, y) };
        _txtPassword = new TextBox { Width = 560, UseSystemPasswordChar = true, Font = AppTheme.FontBody };
        var pnlPwd = AppTheme.WrapInputPanel(_txtPassword, "Password for account");
        pnlPwd.Location = new Point(24, y + 20);
        pnlPwd.Width = 560;

        y += 68;
        // Is Active Checkbox
        _chkActive = new CheckBox
        {
            Text = "Account is Active & Enabled for Login",
            Font = AppTheme.FontBodyBold,
            ForeColor = AppTheme.AccentSuccess,
            Location = new Point(24, y),
            AutoSize = true,
            Checked = true
        };

        y += 36;
        // ── Permissions Card ──────────────────────────────────────────────────
        _pnlTabsContainer = new Panel
        {
            Location = new Point(24, y),
            Width = 560,
            Height = 240,
            BackColor = AppTheme.BackgroundCard,
            Padding = new Padding(12)
        };
        _pnlTabsContainer.Paint += (s, e) =>
        {
            using var pen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, _pnlTabsContainer.Width - 1, _pnlTabsContainer.Height - 1);
        };

        var lblTabsTitle = new Label
        {
            Text = "🔐 Tab & Feature Access Permissions",
            Font = AppTheme.FontBodyBold,
            ForeColor = AppTheme.TextPrimary,
            AutoSize = true,
            Location = new Point(12, 10)
        };

        _lblOwnerNotice = new Label
        {
            Text = "⭐ Super Admin (Owner) automatically has full access to all system tabs.",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.AccentPrimary,
            AutoSize = true,
            Location = new Point(12, 32),
            Visible = false
        };

        // Quick Preset Buttons
        var pnlPresets = new FlowLayoutPanel
        {
            Location = new Point(12, 30),
            Width = 536,
            Height = 28,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false
        };

        _btnSelectAll = CreateMiniButton("Select All", () => SetAllTabsChecked(true));
        _btnClearAll = CreateMiniButton("Clear All", () => SetAllTabsChecked(false));
        _btnPresetCashier = CreateMiniButton("Cashier Preset", () => ApplyPreset(new[] { "Billing", "Users" }));
        _btnPresetManager = CreateMiniButton("Manager Preset", () => ApplyPreset(AllTabs.Select(t => t.Key).Where(k => k != "Reports" && k != "Settings")));

        pnlPresets.Controls.AddRange(new Control[] { _btnSelectAll, _btnClearAll, _btnPresetCashier, _btnPresetManager });

        // Checkboxes Grid (3 columns, 7 rows)
        var gridTabs = new TableLayoutPanel
        {
            Location = new Point(12, 62),
            Width = 536,
            Height = 168,
            ColumnCount = 3,
            RowCount = 7,
            AutoScroll = true,
            BackColor = Color.Transparent
        };
        gridTabs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
        gridTabs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
        gridTabs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.34f));

        for (int i = 0; i < 7; i++)
        {
            gridTabs.RowStyles.Add(new RowStyle(SizeType.Absolute, 27f));
        }

        _tabCheckBoxes.Clear();
        for (int i = 0; i < AllTabs.Length; i++)
        {
            var (tabKey, tabLabel) = AllTabs[i];
            var chk = new CheckBox
            {
                Text = tabLabel,
                Tag = tabKey,
                ForeColor = AppTheme.TextPrimary,
                Font = new Font("Segoe UI", 8.5f),
                AutoSize = true,
                Margin = new Padding(2, 2, 2, 2),
                Cursor = Cursors.Hand
            };
            _tabCheckBoxes[tabKey] = chk;

            int col = i % 3;
            int row = i / 3;
            gridTabs.Controls.Add(chk, col, row);
        }

        _pnlTabsContainer.Controls.AddRange(new Control[]
        {
            lblTabsTitle,
            _lblOwnerNotice,
            pnlPresets,
            gridTabs
        });

        y += 254;

        // Bottom Action Buttons
        _btnCancel = new Button { Text = "Cancel", Width = 110, Height = 42, Location = new Point(310, y) };
        AppTheme.StyleSecondaryButton(_btnCancel);
        _btnCancel.Click += (_, __) => DialogResult = DialogResult.Cancel;

        _btnSave = new Button { Text = "Save Account", Width = 150, Height = 42, Location = new Point(434, y) };
        AppTheme.StylePrimaryButton(_btnSave);
        _btnSave.Click += async (_, __) => await SaveAsync();

        scrollContainer.Controls.AddRange(new Control[]
        {
            lblTitle, lblSubtitle,
            lblUser, pnlUser,
            lblName, pnlName,
            lblRole, _cmbRole, _lblRoleHint,
            lblPwd, pnlPwd,
            _chkActive,
            _pnlTabsContainer,
            _btnCancel, _btnSave
        });

        Controls.Add(scrollContainer);
    }

    private Button CreateMiniButton(string text, Action onClick)
    {
        var btn = new Button
        {
            Text = text,
            Height = 26,
            AutoSize = true,
            Font = new Font("Segoe UI", 8f, FontStyle.Regular),
            FlatStyle = FlatStyle.Flat,
            BackColor = AppTheme.BackgroundPanel,
            ForeColor = AppTheme.TextPrimary,
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 0, 6, 0)
        };
        btn.FlatAppearance.BorderColor = AppTheme.BorderDefault;
        btn.FlatAppearance.BorderSize = 1;
        btn.Click += (s, e) => onClick();
        return btn;
    }

    private void SetAllTabsChecked(bool isChecked)
    {
        foreach (var chk in _tabCheckBoxes.Values)
        {
            chk.Checked = isChecked;
        }
    }

    private void ApplyPreset(IEnumerable<string> allowedTabs)
    {
        var set = new HashSet<string>(allowedTabs, StringComparer.OrdinalIgnoreCase);
        foreach (var (key, chk) in _tabCheckBoxes)
        {
            chk.Checked = set.Contains(key);
        }
    }

    private void OnRoleSelectionChanged(object? sender, EventArgs e)
    {
        if (_cmbRole.SelectedItem is not UserRole selectedRole) return;

        if (selectedRole == UserRole.Owner)
        {
            SetAllTabsChecked(true);
            SetTabControlsEnabled(false);
            _lblOwnerNotice.Visible = true;
        }
        else
        {
            SetTabControlsEnabled(true);
            _lblOwnerNotice.Visible = false;

            // If creating a new user or user hasn't customized tabs yet, set preset
            if (_user == null || string.IsNullOrWhiteSpace(_user.AllowedTabs))
            {
                if (selectedRole == UserRole.Cashier)
                {
                    ApplyPreset(new[] { "Billing", "Users" });
                }
                else if (selectedRole == UserRole.SubAdmin)
                {
                    ApplyPreset(AllTabs.Select(t => t.Key).Where(k => k != "Reports" && k != "Settings"));
                }
            }
        }
    }

    private void SetTabControlsEnabled(bool enabled)
    {
        _btnSelectAll.Enabled = enabled;
        _btnClearAll.Enabled = enabled;
        _btnPresetCashier.Enabled = enabled;
        _btnPresetManager.Enabled = enabled;

        foreach (var chk in _tabCheckBoxes.Values)
        {
            chk.Enabled = enabled;
        }
    }

    public void SetUser(UserDto? user)
    {
        _user = user;
        if (_user != null)
        {
            _txtUsername.Text = _user.Username;
            _txtFullName.Text = _user.FullName;
            _cmbRole.SelectedItem = _user.Role;
            _chkActive.Checked = _user.IsActive;
            _txtPassword.Enabled = false;
            _txtPassword.PlaceholderText = "(Password managed via Reset Password)";

            if (_user.Role == UserRole.Owner)
            {
                _cmbRole.Enabled = false;
                _lblRoleHint.Visible = true;
                _chkActive.Enabled = false;
                SetAllTabsChecked(true);
                SetTabControlsEnabled(false);
                _lblOwnerNotice.Visible = true;
            }
            else
            {
                _cmbRole.Enabled = true;
                _lblRoleHint.Visible = false;
                _chkActive.Enabled = true;
                SetTabControlsEnabled(true);
                _lblOwnerNotice.Visible = false;

                if (!string.IsNullOrWhiteSpace(_user.AllowedTabs))
                {
                    var tabs = _user.AllowedTabs.Split(new[] { ',', ';', '|' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                    var set = new HashSet<string>(tabs, StringComparer.OrdinalIgnoreCase);
                    foreach (var (key, chk) in _tabCheckBoxes)
                    {
                        chk.Checked = set.Contains(key);
                    }
                }
                else
                {
                    if (_user.Role == UserRole.Cashier)
                    {
                        ApplyPreset(new[] { "Billing", "Users" });
                    }
                    else
                    {
                        ApplyPreset(AllTabs.Select(t => t.Key).Where(k => k != "Reports" && k != "Settings"));
                    }
                }
            }
        }
        else
        {
            _cmbRole.SelectedItem = UserRole.Cashier;
            _cmbRole.Enabled = true;
            _lblRoleHint.Visible = false;
            _chkActive.Enabled = true;
            SetTabControlsEnabled(true);
            _lblOwnerNotice.Visible = false;
            ApplyPreset(new[] { "Billing", "Users" });
        }
    }

    private async Task SaveAsync()
    {
        var username = _txtUsername.Text.Trim();
        var fullName = _txtFullName.Text.Trim();

        if (string.IsNullOrWhiteSpace(username))
        {
            UIHelper.ShowWarning("Username is required.");
            _txtUsername.Focus();
            return;
        }

        if (string.IsNullOrWhiteSpace(fullName))
        {
            UIHelper.ShowWarning("Full name is required.");
            _txtFullName.Focus();
            return;
        }

        if (_cmbRole.SelectedItem == null)
        {
            UIHelper.ShowWarning("Please select a valid user role.");
            return;
        }

        var role = (UserRole)_cmbRole.SelectedItem;

        string? allowedTabs = null;
        if (role == UserRole.Owner)
        {
            allowedTabs = null; // Owner has full access to everything
        }
        else
        {
            var selectedKeys = _tabCheckBoxes
                .Where(kvp => kvp.Value.Checked)
                .Select(kvp => kvp.Key)
                .ToList();

            if (selectedKeys.Count == 0)
            {
                UIHelper.ShowWarning("Please select at least one tab permission for this user account.");
                return;
            }

            allowedTabs = string.Join(",", selectedKeys);
        }

        try
        {
            _btnSave.Enabled = false;

            if (_user != null && _user.Role == UserRole.Owner && role != UserRole.Owner)
            {
                UIHelper.ShowWarning("Super Admin (Owner) account role cannot be changed to Cashier or Sub Admin.");
                _btnSave.Enabled = true;
                return;
            }

            if (_user == null)
            {
                if (string.IsNullOrWhiteSpace(_txtPassword.Text))
                {
                    UIHelper.ShowWarning("Password is required for new user accounts.");
                    _txtPassword.Focus();
                    _btnSave.Enabled = true;
                    return;
                }

                var dto = new CreateUserDto(username, fullName, role, _txtPassword.Text, _chkActive.Checked, allowedTabs);
                await _userService.CreateAsync(dto);
                UIHelper.ShowSuccess($"User account '{username}' created successfully.");
            }
            else
            {
                var dto = new UpdateUserDto(username, fullName, role, _chkActive.Checked, allowedTabs);
                await _userService.UpdateAsync(_user.Id, dto);
                UIHelper.ShowSuccess($"User account '{username}' updated successfully.");
            }

            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            _btnSave.Enabled = true;
            UIHelper.ShowError($"Save failed: {ex.Message}");
        }
    }
}
