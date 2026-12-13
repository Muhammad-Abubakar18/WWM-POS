using System;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using POSBilling.Business.Interfaces;
using POSBilling.Common.Utilities;
using POSBilling.Data.Context;
using POSBilling.Desktop.Helpers;
using Microsoft.Extensions.DependencyInjection;

namespace POSBilling.Desktop.Forms.Login;

public class PasswordRecoveryForm : Form
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ISettingService _settingService;
    private readonly IUserService _userService;
    
    private int _userId;
    private string _username;

    // UI Controls
    private Panel _pnlHeader = null!;
    private Panel _pnlUserHeader = null!;
    private Label _lblTargetUser = null!;
    private TextBox _txtLookupUser = null!;
    private Button _btnLookup = null!;

    private TabControl _tabControl = null!;
    private TextBox _txtA1 = null!;
    private TextBox _txtA2 = null!;
    private TextBox _txtA3 = null!;
    private TextBox _txtMasterKey = null!;
    
    private Panel _pnlReset = null!;
    private TextBox _txtNewPassword = null!;
    private bool _newPasswordVisible = false;

    public PasswordRecoveryForm(IServiceProvider serviceProvider, int userId = 0, string username = "")
    {
        _serviceProvider = serviceProvider;
        _settingService = serviceProvider.GetRequiredService<ISettingService>();
        _userService = serviceProvider.GetRequiredService<IUserService>();
        _userId = userId;
        _username = username;

        InitializeComponent();
        this.Load += async (s, e) => await InitializeRecoveryStateAsync();
    }

    private void InitializeComponent()
    {
        Text = "HS fitness & sports — Password Recovery";
        Size = new Size(580, 690);
        MinimumSize = new Size(580, 690);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = AppTheme.BackgroundDark;
        ForeColor = AppTheme.TextPrimary;
        Font = AppTheme.FontBody;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;

        // 1. Header Panel
        _pnlHeader = new Panel
        {
            Dock = DockStyle.Top,
            Height = 75,
            BackColor = AppTheme.BackgroundPanel,
            Padding = new Padding(24, 12, 24, 12)
        };

        var lblTitle = new Label
        {
            Text = "🔐 Password Recovery",
            Font = AppTheme.FontTitle,
            ForeColor = AppTheme.TextPrimary,
            AutoSize = true,
            Location = new Point(24, 10)
        };

        var lblSubtitle = new Label
        {
            Text = "Verify your administrator identity to reset account password.",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            AutoSize = true,
            Location = new Point(24, 44)
        };

        _pnlHeader.Controls.Add(lblTitle);
        _pnlHeader.Controls.Add(lblSubtitle);

        // 2. Main Content Container
        var mainContainer = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(24, 16, 24, 16),
            BackColor = AppTheme.BackgroundDark
        };

        // User lookup or display strip
        _pnlUserHeader = new Panel
        {
            Location = new Point(24, 12),
            Size = new Size(514, 48),
            BackColor = AppTheme.BackgroundCard
        };

        _lblTargetUser = new Label
        {
            Text = string.IsNullOrWhiteSpace(_username) ? "Account Username:" : $"Recovering Account:  👤 {_username}",
            Font = AppTheme.FontBodyBold,
            ForeColor = AppTheme.AccentPrimary,
            Location = new Point(14, 14),
            AutoSize = true
        };

        _txtLookupUser = new TextBox
        {
            Width = 180,
            Location = new Point(190, 10),
            Font = AppTheme.FontBody,
            Visible = string.IsNullOrWhiteSpace(_username)
        };

        _btnLookup = new Button
        {
            Text = "Verify User",
            Width = 110,
            Height = 32,
            Location = new Point(385, 8),
            Visible = string.IsNullOrWhiteSpace(_username)
        };
        AppTheme.StyleSecondaryButton(_btnLookup);
        _btnLookup.Click += async (s, e) => await LookupUserAsync();

        _pnlUserHeader.Controls.Add(_lblTargetUser);
        _pnlUserHeader.Controls.Add(_txtLookupUser);
        _pnlUserHeader.Controls.Add(_btnLookup);

        // 3. Tab Control for Verification
        _tabControl = new TabControl
        {
            Location = new Point(24, 72),
            Size = new Size(514, 380),
            Font = AppTheme.FontBody
        };

        // Tab 1: Security Questions
        var tabQuestions = new TabPage("🔒  Security Questions");
        tabQuestions.BackColor = AppTheme.BackgroundPanel;
        tabQuestions.Padding = new Padding(16);

        var lblQ1 = new Label { Name = "lblQ1", Text = "Security Question 1", Location = new Point(16, 14), AutoSize = true, ForeColor = AppTheme.TextPrimary, Font = AppTheme.FontBodyBold };
        _txtA1 = new TextBox { Width = 475, Location = new Point(16, 38), Font = AppTheme.FontBody };
        var pnlA1 = AppTheme.WrapInputPanel(_txtA1, "Enter answer 1...");
        pnlA1.Location = new Point(16, 36);
        pnlA1.Width = 475;

        var lblQ2 = new Label { Name = "lblQ2", Text = "Security Question 2", Location = new Point(16, 88), AutoSize = true, ForeColor = AppTheme.TextPrimary, Font = AppTheme.FontBodyBold };
        _txtA2 = new TextBox { Width = 475, Location = new Point(16, 112), Font = AppTheme.FontBody };
        var pnlA2 = AppTheme.WrapInputPanel(_txtA2, "Enter answer 2...");
        pnlA2.Location = new Point(16, 110);
        pnlA2.Width = 475;

        var lblQ3 = new Label { Name = "lblQ3", Text = "Security Question 3", Location = new Point(16, 162), AutoSize = true, ForeColor = AppTheme.TextPrimary, Font = AppTheme.FontBodyBold };
        _txtA3 = new TextBox { Width = 475, Location = new Point(16, 186), Font = AppTheme.FontBody };
        var pnlA3 = AppTheme.WrapInputPanel(_txtA3, "Enter answer 3...");
        pnlA3.Location = new Point(16, 184);
        pnlA3.Width = 475;

        var btnSubmitQuestions = new Button
        {
            Text = "✓  Verify Answers",
            Width = 180,
            Height = 42,
            Location = new Point(16, 260)
        };
        AppTheme.StylePrimaryButton(btnSubmitQuestions);
        btnSubmitQuestions.Click += async (s, e) => await VerifyQuestionsAsync();

        tabQuestions.Controls.Add(lblQ1); tabQuestions.Controls.Add(pnlA1);
        tabQuestions.Controls.Add(lblQ2); tabQuestions.Controls.Add(pnlA2);
        tabQuestions.Controls.Add(lblQ3); tabQuestions.Controls.Add(pnlA3);
        tabQuestions.Controls.Add(btnSubmitQuestions);

        _tabControl.TabPages.Add(tabQuestions);

        // Tab 2: Master Recovery Key
        var tabKey = new TabPage("🔑  Master Recovery Key");
        tabKey.BackColor = AppTheme.BackgroundPanel;
        tabKey.Padding = new Padding(16);

        var lblKeyPrompt = new Label
        {
            Text = "Enter your system Master Recovery Key:",
            Location = new Point(16, 20),
            AutoSize = true,
            ForeColor = AppTheme.TextPrimary,
            Font = AppTheme.FontBodyBold
        };

        var lblKeyHelp = new Label
        {
            Text = "The Master Key was generated when security recovery was initially setup in Settings.",
            Location = new Point(16, 45),
            AutoSize = true,
            ForeColor = AppTheme.TextSecondary,
            Font = AppTheme.FontSmall
        };

        _txtMasterKey = new TextBox
        {
            Font = new Font("Consolas", 12.5f, FontStyle.Bold),
            TextAlign = HorizontalAlignment.Center
        };
        var pnlKey = AppTheme.WrapInputPanel(_txtMasterKey, "e.g. A1B2-C3D4-E5F6");
        pnlKey.Location = new Point(16, 80);
        pnlKey.Width = 475;

        var btnSubmitKey = new Button
        {
            Text = "✓  Verify Master Key",
            Width = 190,
            Height = 42,
            Location = new Point(16, 150)
        };
        AppTheme.StylePrimaryButton(btnSubmitKey);
        btnSubmitKey.Click += async (s, e) => await VerifyMasterKeyAsync();

        tabKey.Controls.Add(lblKeyPrompt);
        tabKey.Controls.Add(lblKeyHelp);
        tabKey.Controls.Add(pnlKey);
        tabKey.Controls.Add(btnSubmitKey);

        _tabControl.TabPages.Add(tabKey);

        // 4. Reset Password Panel (Revealed upon identity verification)
        _pnlReset = new Panel
        {
            Location = new Point(24, 465),
            Size = new Size(514, 140),
            BackColor = AppTheme.BackgroundCard,
            Padding = new Padding(16),
            Visible = false
        };

        var lblResetTitle = new Label
        {
            Text = "🎉 Identity Verified! Set New Password:",
            Location = new Point(16, 12),
            AutoSize = true,
            ForeColor = AppTheme.AccentSuccess,
            Font = AppTheme.FontBodyBold
        };

        _txtNewPassword = new TextBox
        {
            PasswordChar = '●',
            Font = new Font("Segoe UI", 11f)
        };
        var pnlNewPass = AppTheme.WrapInputPanel(_txtNewPassword, "Enter new password (min 4 chars)...");
        pnlNewPass.Location = new Point(16, 38);
        pnlNewPass.Width = 340;

        var btnToggleNewPass = new Button
        {
            Text = "👁",
            Size = new Size(36, 36),
            Location = new Point(300, 3),
            FlatStyle = FlatStyle.Flat,
            BackColor = AppTheme.BackgroundCard,
            ForeColor = AppTheme.TextPrimary,
            Cursor = Cursors.Hand,
            Font = new Font("Segoe UI Emoji", 10f),
            TabStop = false
        };
        btnToggleNewPass.FlatAppearance.BorderSize = 0;
        btnToggleNewPass.Click += (s, e) =>
        {
            _newPasswordVisible = !_newPasswordVisible;
            _txtNewPassword.PasswordChar = _newPasswordVisible ? '\0' : '●';
            btnToggleNewPass.ForeColor = _newPasswordVisible ? AppTheme.AccentPrimary : AppTheme.TextMuted;
        };
        pnlNewPass.Controls.Add(btnToggleNewPass);
        btnToggleNewPass.BringToFront();

        var btnPerformReset = new Button
        {
            Text = "Reset Password",
            Width = 145,
            Height = 44,
            Location = new Point(362, 38)
        };
        AppTheme.StylePrimaryButton(btnPerformReset);
        btnPerformReset.Click += async (s, e) => await PerformResetAsync();

        _pnlReset.Controls.Add(lblResetTitle);
        _pnlReset.Controls.Add(pnlNewPass);
        _pnlReset.Controls.Add(btnPerformReset);

        mainContainer.Controls.Add(_pnlUserHeader);
        mainContainer.Controls.Add(_tabControl);
        mainContainer.Controls.Add(_pnlReset);

        Controls.Add(mainContainer);
        Controls.Add(_pnlHeader);
    }

    private async Task InitializeRecoveryStateAsync()
    {
        if (!string.IsNullOrWhiteSpace(_username) && _userId > 0)
        {
            await LoadQuestionsAsync();
        }
        else
        {
            _txtLookupUser.Focus();
        }
    }

    private async Task LookupUserAsync()
    {
        string username = _txtLookupUser.Text.Trim();
        if (string.IsNullOrWhiteSpace(username))
        {
            UIHelper.ShowWarning("Please enter your account username.");
            _txtLookupUser.Focus();
            return;
        }

        var users = await _userService.GetAllAsync();
        var user = users.FirstOrDefault(u => string.Equals(u.Username, username, StringComparison.OrdinalIgnoreCase));

        if (user == null)
        {
            UIHelper.ShowError($"Username '{username}' was not found in the system.");
            _txtLookupUser.Focus();
            return;
        }

        if (user.Role != POSBilling.Common.Enums.UserRole.Owner)
        {
            UIHelper.ShowWarning("Password recovery is available for Owner/Admin accounts.");
            return;
        }

        _userId = user.Id;
        _username = user.Username;
        _lblTargetUser.Text = $"Recovering Account:  👤 {_username}";
        _txtLookupUser.Visible = false;
        _btnLookup.Visible = false;

        await LoadQuestionsAsync();
    }

    private async Task LoadQuestionsAsync()
    {
        var settings = (await _settingService.GetAllAsync()).ToDictionary(s => s.Key, s => s.Value);
        
        if (!settings.ContainsKey("AdminRecoveryQ1"))
        {
            MessageBox.Show("No security recovery questions or master key were configured in Settings for this system.", "Recovery Not Configured", MessageBoxButtons.OK, MessageBoxIcon.Information);
            this.Close();
            return;
        }

        var tabQuestions = _tabControl.TabPages[0];
        tabQuestions.Controls["lblQ1"]!.Text = "1. " + settings.GetValueOrDefault("AdminRecoveryQ1", "Question 1");
        tabQuestions.Controls["lblQ2"]!.Text = "2. " + settings.GetValueOrDefault("AdminRecoveryQ2", "Question 2");
        tabQuestions.Controls["lblQ3"]!.Text = "3. " + settings.GetValueOrDefault("AdminRecoveryQ3", "Question 3");
    }

    private async Task VerifyQuestionsAsync()
    {
        var settings = (await _settingService.GetAllAsync()).ToDictionary(s => s.Key, s => s.Value);

        var hash1 = settings.GetValueOrDefault("AdminRecoveryA1Hash", "");
        var hash2 = settings.GetValueOrDefault("AdminRecoveryA2Hash", "");
        var hash3 = settings.GetValueOrDefault("AdminRecoveryA3Hash", "");

        bool ok1 = PasswordHelper.VerifyPassword(_txtA1.Text.Trim().ToLower(), hash1 ?? "");
        bool ok2 = PasswordHelper.VerifyPassword(_txtA2.Text.Trim().ToLower(), hash2 ?? "");
        bool ok3 = PasswordHelper.VerifyPassword(_txtA3.Text.Trim().ToLower(), hash3 ?? "");

        if (ok1 && ok2 && ok3)
        {
            ShowResetPanel();
        }
        else
        {
            UIHelper.ShowError("One or more security answers are incorrect. Please verify your answers.");
        }
    }

    private async Task VerifyMasterKeyAsync()
    {
        var settings = (await _settingService.GetAllAsync()).ToDictionary(s => s.Key, s => s.Value);
        var keyHash = settings.GetValueOrDefault("AdminRecoveryMasterKeyHash", "");

        if (PasswordHelper.VerifyPassword(_txtMasterKey.Text.Trim(), keyHash ?? ""))
        {
            ShowResetPanel();
        }
        else
        {
            UIHelper.ShowError("Invalid Master Recovery Key. Please check the key and try again.");
        }
    }

    private void ShowResetPanel()
    {
        _tabControl.Enabled = false;
        _pnlReset.Visible = true;
        _txtNewPassword.Focus();
    }

    private async Task PerformResetAsync()
    {
        var newPass = _txtNewPassword.Text;
        if (string.IsNullOrWhiteSpace(newPass) || newPass.Length < 4)
        {
            UIHelper.ShowWarning("Password must be at least 4 characters long.");
            _txtNewPassword.Focus();
            return;
        }

        try
        {
            var user = await _userService.GetByIdAsync(_userId);
            if (user == null) throw new Exception("User not found.");

            using var scope = _serviceProvider.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<POSBillingDbContext>();
            var entity = await db.Users.FindAsync(_userId);
            if (entity != null)
            {
                entity.PasswordHash = PasswordHelper.HashPassword(newPass);
                await db.SaveChangesAsync();
                
                UIHelper.ShowSuccess("Password successfully reset! You can now log in with your new password.");
                DialogResult = DialogResult.OK;
                Close();
            }
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Failed to reset password: {ex.Message}");
        }
    }
}
