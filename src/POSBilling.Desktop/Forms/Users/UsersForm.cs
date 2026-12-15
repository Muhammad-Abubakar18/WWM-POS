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
using Microsoft.Extensions.DependencyInjection;

namespace POSBilling.Desktop.Forms.Users;

public sealed class UsersForm : Form
{
    private readonly IUserService _userService;
    private TextBox _txtSearch = null!;
    private DataGridView _grid = null!;
    private Label _lblTotalUsers = null!;
    private Label _lblActiveUsers = null!;
    private Label _lblAdminUsers = null!;
    private List<UserDto> _allUsers = new();
    private bool _isLoading = false;

    public UsersForm(IServiceProvider serviceProvider)
    {
        _userService = serviceProvider.GetRequiredService<IUserService>();

        InitializeComponent();
    }

    private void InitializeComponent()
    {
        Text = "Walk & Wear Mall — System User Management";
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(1180, 720);
        MinimumSize = new Size(1024, 640);
        BackColor = AppTheme.BackgroundDark;
        ForeColor = AppTheme.TextPrimary;
        Font = AppTheme.FontBody;

        var rootTable = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            BackColor = AppTheme.BackgroundDark,
            Padding = new Padding(16),
            Margin = new Padding(0)
        };
        rootTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 55F)); // Row 0: Header
        rootTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 74F)); // Row 1: KPI Stats & Filters
        rootTable.RowStyles.Add(new RowStyle(SizeType.Percent, 100F)); // Row 2: DataGrid
        rootTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 52F)); // Row 3: Action Buttons

        // ── 1. Header Panel ──────────────────────────────────────────
        var header = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 6) };
        var lblTitle = new Label
        {
            Text = "🧑‍💼 System Accounts & Access Control",
            Font = AppTheme.FontTitle,
            ForeColor = AppTheme.TextPrimary,
            Location = new Point(0, 0),
            AutoSize = true
        };
        var lblSubtitle = new Label
        {
            Text = "Manage system operators, login credentials, role assignments (Owner, SubAdmin, Cashier), and password resets.",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            Location = new Point(0, 32),
            AutoSize = true
        };
        header.Controls.Add(lblTitle);
        header.Controls.Add(lblSubtitle);

        // ── 2. KPI Stats & Filter Toolbar ────────────────────────────
        var toolContainer = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 8) };

        _lblTotalUsers = new Label();
        var cardTotal = BuildStatCard("Total Accounts", "🧑‍💼", AppTheme.AccentPrimary, _lblTotalUsers);
        cardTotal.Location = new Point(0, 0);
        cardTotal.Size = new Size(160, 66);

        _lblActiveUsers = new Label();
        var cardActive = BuildStatCard("Active Users", "✓", AppTheme.AccentSuccess, _lblActiveUsers);
        cardActive.Location = new Point(170, 0);
        cardActive.Size = new Size(160, 66);

        _lblAdminUsers = new Label();
        var cardAdmin = BuildStatCard("Admins & Owners", "🛡️", AppTheme.AccentWarning, _lblAdminUsers);
        cardAdmin.Location = new Point(340, 0);
        cardAdmin.Size = new Size(180, 66);

        // Search & Refresh (Right)
        var pnlRight = new FlowLayoutPanel
        {
            Location = new Point(530, 10),
            Height = 56,
            FlowDirection = FlowDirection.LeftToRight,
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            AutoSize = true
        };

        _txtSearch = new TextBox { Width = 250, Font = AppTheme.FontBody };
        var pnlSearch = AppTheme.WrapInputPanel(_txtSearch, "🔍 Search username, full name...");
        pnlSearch.Width = 250;
        _txtSearch.TextChanged += (s, e) => FilterGrid();

        var btnRefresh = new Button { Text = "🔄 Refresh", Width = 95, Height = 40 };
        AppTheme.StyleSecondaryButton(btnRefresh);
        btnRefresh.Click += async (s, e) => await LoadDataAsync();

        pnlRight.Controls.Add(pnlSearch);
        pnlRight.Controls.Add(btnRefresh);

        toolContainer.Controls.Add(cardTotal);
        toolContainer.Controls.Add(cardActive);
        toolContainer.Controls.Add(cardAdmin);
        toolContainer.Controls.Add(pnlRight);

        // ── 3. DataGridView ──────────────────────────────────────────
        _grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            BackgroundColor = AppTheme.BackgroundCard,
            BorderStyle = BorderStyle.None,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            ReadOnly = true,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
            RowHeadersVisible = false,
            EnableHeadersVisualStyles = false,
            GridColor = AppTheme.BorderDefault,
            RowTemplate = { Height = 42 },
            ColumnHeadersHeight = 42,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            DefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = AppTheme.BackgroundCard,
                ForeColor = AppTheme.TextPrimary,
                Font = AppTheme.FontBody,
                SelectionBackColor = AppTheme.AccentPrimary,
                SelectionForeColor = AppTheme.TextOnAccent,
                Padding = new Padding(6, 0, 6, 0)
            },
            ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = AppTheme.NavyPrimary,
                ForeColor = AppTheme.SecondaryBackground,
                SelectionBackColor = AppTheme.NavyPrimary,
                SelectionForeColor = AppTheme.SecondaryBackground,
                Font = AppTheme.FontBodyBold,
                Alignment = DataGridViewContentAlignment.MiddleLeft,
                Padding = new Padding(6, 0, 6, 0)
            }
        };

        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Id", HeaderText = "ID", FillWeight = 40, Visible = false });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Username", HeaderText = "Login Username", FillWeight = 130 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "FullName", HeaderText = "Full Name", FillWeight = 150 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Role", HeaderText = "Assigned Role", FillWeight = 110 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Permissions", HeaderText = "Tab Permissions", FillWeight = 180 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Status", HeaderText = "Account Status", FillWeight = 100 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "LastLogin", HeaderText = "Last Login Activity", FillWeight = 130 });

        _grid.CellFormatting += Grid_CellFormatting;
        _grid.CellDoubleClick += async (s, e) => await EditSelectedAsync();

        // ── 4. Action Buttons Bar ────────────────────────────────────
        var actionPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            Padding = new Padding(0, 6, 0, 0)
        };

        var btnAdd = new Button { Text = "＋ Add User", Width = 135, Height = 38 };
        AppTheme.StylePrimaryButton(btnAdd);
        btnAdd.Click += async (s, e) => await ShowEditFormAsync(null);

        var btnEdit = new Button { Text = "✏ Edit User", Width = 125, Height = 38 };
        AppTheme.StyleSecondaryButton(btnEdit);
        btnEdit.Click += async (s, e) => await EditSelectedAsync();

        var btnReset = new Button { Text = "🔑 Reset Password", Width = 155, Height = 38 };
        AppTheme.StyleSecondaryButton(btnReset);
        btnReset.Click += (s, e) => ResetSelectedPassword();

        var btnDelete = new Button { Text = "🗑 Delete User", Width = 135, Height = 38 };
        AppTheme.StyleDangerButton(btnDelete);
        btnDelete.Click += async (s, e) => await DeleteSelectedAsync();

        actionPanel.Controls.Add(btnAdd);
        actionPanel.Controls.Add(btnEdit);
        actionPanel.Controls.Add(btnReset);
        actionPanel.Controls.Add(btnDelete);

        rootTable.Controls.Add(header, 0, 0);
        rootTable.Controls.Add(toolContainer, 0, 1);
        rootTable.Controls.Add(_grid, 0, 2);
        rootTable.Controls.Add(actionPanel, 0, 3);

        Controls.Add(rootTable);
    }

    private static Panel BuildStatCard(string title, string icon, Color accent, Label valLabel)
    {
        var card = new Panel
        {
            BackColor = AppTheme.BackgroundCard,
            Margin = new Padding(0, 0, 10, 0)
        };

        card.Paint += (s, e) =>
        {
            using var accentBrush = new SolidBrush(accent);
            e.Graphics.FillRectangle(accentBrush, 0, 0, 4, card.Height);

            using var borderPen = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(borderPen, 0, 0, card.Width - 1, card.Height - 1);
        };

        valLabel.Text = "0";
        valLabel.Font = new Font("Segoe UI", 13f, FontStyle.Bold);
        valLabel.ForeColor = accent;
        valLabel.Location = new Point(12, 10);
        valLabel.AutoSize = true;

        var lblTitle = new Label
        {
            Text = $"{icon}  {title}",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            Location = new Point(12, 38),
            AutoSize = true
        };

        card.Controls.Add(valLabel);
        card.Controls.Add(lblTitle);
        return card;
    }

    private void Grid_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex < 0 || e.RowIndex >= _grid.Rows.Count) return;

        if (e.ColumnIndex == _grid.Columns["Role"].Index && e.Value != null)
        {
            string role = e.Value.ToString() ?? "";
            e.CellStyle!.Font = AppTheme.FontBodyBold;
            if (role.Equals("Owner", StringComparison.OrdinalIgnoreCase))
                e.CellStyle.ForeColor = AppTheme.AccentPrimary;
            else if (role.Equals("SubAdmin", StringComparison.OrdinalIgnoreCase))
                e.CellStyle.ForeColor = AppTheme.AccentWarning;
            else
                e.CellStyle.ForeColor = AppTheme.TextPrimary;
        }
        else if (e.ColumnIndex == _grid.Columns["Status"].Index && e.Value != null)
        {
            string status = e.Value.ToString() ?? "";
            e.CellStyle!.Font = AppTheme.FontBodyBold;
            e.CellStyle.ForeColor = status.Equals("Active", StringComparison.OrdinalIgnoreCase)
                ? AppTheme.AccentSuccess
                : AppTheme.AccentDanger;
        }
    }

    public async Task LoadDataAsync()
    {
        if (_isLoading) return;
        _isLoading = true;

        try
        {
            _allUsers = (await _userService.GetAllAsync()).ToList();

            if (IsHandleCreated && InvokeRequired)
            {
                Invoke(new Action(FilterGrid));
            }
            else
            {
                FilterGrid();
            }
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Failed to load users: {ex.Message}");
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void FilterGrid()
    {
        void Populate()
        {
            var search = _txtSearch?.Text?.Trim().ToLower() ?? "";

            var filtered = string.IsNullOrEmpty(search)
                ? _allUsers
                : _allUsers.Where(u =>
                    u.Username.ToLower().Contains(search) ||
                    u.FullName.ToLower().Contains(search) ||
                    u.Role.ToString().ToLower().Contains(search)
                ).ToList();

            _grid.Rows.Clear();
            foreach (var u in filtered)
            {
                string permissionsText;
                if (u.Role == UserRole.Owner)
                {
                    permissionsText = "⭐ All Tabs (Full Access)";
                }
                else if (!string.IsNullOrWhiteSpace(u.AllowedTabs))
                {
                    var count = u.AllowedTabs.Split(new[] { ',', ';', '|' }, StringSplitOptions.RemoveEmptyEntries).Length;
                    permissionsText = $"{count} Tabs: {u.AllowedTabs.Replace(",", ", ")}";
                }
                else
                {
                    permissionsText = u.Role == UserRole.Cashier ? "Default (Billing, Users)" : "Default (All except Reports/Settings)";
                }

                _grid.Rows.Add(
                    u.Id,
                    u.Username,
                    u.FullName,
                    u.Role.ToString(),
                    permissionsText,
                    u.IsActive ? "Active" : "Disabled",
                    u.LastLoginAt?.ToString("g") ?? "Never logged in"
                );
            }

            int activeCount = _allUsers.Count(u => u.IsActive);
            int adminCount = _allUsers.Count(u => u.Role == UserRole.Owner || u.Role == UserRole.SubAdmin);

            _lblTotalUsers.Text = _allUsers.Count.ToString("N0");
            _lblActiveUsers.Text = activeCount.ToString("N0");
            _lblAdminUsers.Text = adminCount.ToString("N0");
            _grid.Refresh();
        }

        if (InvokeRequired)
        {
            Invoke(new Action(Populate));
        }
        else
        {
            Populate();
        }
    }

    private UserDto? GetSelectedUser()
    {
        if (_grid.CurrentRow is null) return null;
        var id = (int)_grid.CurrentRow.Cells["Id"].Value;
        return _allUsers.FirstOrDefault(u => u.Id == id);
    }

    private async Task ShowEditFormAsync(UserDto? user)
    {
        using var form = new UserEditForm(_userService);
        form.SetUser(user);

        if (form.ShowDialog(this) == DialogResult.OK)
        {
            await LoadDataAsync();
        }
    }

    private async Task EditSelectedAsync()
    {
        var user = GetSelectedUser();
        if (user is null)
        {
            UIHelper.ShowWarning("Please select a user to edit.");
            return;
        }
        await ShowEditFormAsync(user);
    }

    private void ResetSelectedPassword()
    {
        var user = GetSelectedUser();
        if (user is null)
        {
            UIHelper.ShowWarning("Please select a user to reset their password.");
            return;
        }

        var inputForm = new Form
        {
            Width = 440,
            Height = 260,
            Text = $"Reset Password — {user.Username}",
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            BackColor = AppTheme.BackgroundDark,
            ForeColor = AppTheme.TextPrimary,
            Font = AppTheme.FontBody
        };

        var lbl = new Label { Text = $"Enter new password for '{user.Username}':", Location = new Point(24, 24), AutoSize = true, Font = AppTheme.FontBodyBold };
        var txtPwd = new TextBox { Width = 370, UseSystemPasswordChar = true, Font = AppTheme.FontBody };
        var pnlPwd = AppTheme.WrapInputPanel(txtPwd, "New password (min 4 chars)");
        pnlPwd.Location = new Point(24, 52);
        pnlPwd.Width = 370;

        var btnCancel = new Button { Text = "Cancel", Location = new Point(174, 130), Width = 100, Height = 40 };
        AppTheme.StyleSecondaryButton(btnCancel);
        btnCancel.Click += (s, e) => inputForm.DialogResult = DialogResult.Cancel;

        var btnOk = new Button { Text = "Save Password", Location = new Point(284, 130), Width = 120, Height = 40 };
        AppTheme.StylePrimaryButton(btnOk);

        btnOk.Click += async (s, e) =>
        {
            if (string.IsNullOrWhiteSpace(txtPwd.Text))
            {
                UIHelper.ShowWarning("Password cannot be empty.");
                return;
            }
            try
            {
                await _userService.ResetPasswordAsync(user.Id, txtPwd.Text);
                UIHelper.ShowSuccess($"Password for user '{user.Username}' has been reset successfully.");
                inputForm.DialogResult = DialogResult.OK;
                inputForm.Close();
            }
            catch (Exception ex)
            {
                UIHelper.ShowError($"Password reset failed: {ex.Message}");
            }
        };

        inputForm.Controls.AddRange(new Control[] { lbl, pnlPwd, btnCancel, btnOk });
        inputForm.ShowDialog(this);
    }

    private async Task DeleteSelectedAsync()
    {
        var user = GetSelectedUser();
        if (user is null)
        {
            UIHelper.ShowWarning("Please select a user to delete.");
            return;
        }

        if (user.Role == UserRole.Owner && _allUsers.Count(u => u.Role == UserRole.Owner && u.IsActive) <= 1)
        {
            UIHelper.ShowWarning("Cannot delete the only active Owner account in the system.");
            return;
        }

        if (!UIHelper.Confirm($"Are you sure you want to delete user account '{user.Username}'?", "Delete User"))
            return;

        try
        {
            await _userService.DeleteAsync(user.Id);
            UIHelper.ShowSuccess($"User '{user.Username}' deleted successfully.");
            await LoadDataAsync();
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Delete failed: {ex.Message}");
        }
    }
}
