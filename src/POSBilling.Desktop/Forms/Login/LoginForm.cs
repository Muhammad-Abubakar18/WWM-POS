using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Extensions.DependencyInjection;
using POSBilling.Business.Interfaces;
using POSBilling.Desktop.Helpers;

namespace POSBilling.Desktop.Forms.Login;

/// <summary>
/// Modern full-bleed navy &amp; warm-beige login form for HS fitness &amp; sports.
/// Matches the clean hero-left / floating-card-right layout.
/// </summary>
public sealed class LoginForm : Form
{
    // ── Palette Constants ─────────────────────────────────────────────────────
    private static readonly Color NavyPrimary = AppTheme.NavyPrimary;          // #1F2A44
    private static readonly Color BeigeSecondary = AppTheme.SecondaryBackground; // #E8DCC8
    private static readonly Color InputSurface = Color.White;                    // #FFFFFF
    private static readonly Color InputBorder = Color.FromArgb(209, 196, 174);   // #D1C4AE
    private static readonly Color ErrorOnBeige = Color.FromArgb(185, 28, 28);    // High-contrast crimson

    // ── Services ──────────────────────────────────────────────────────────────
    private readonly IServiceProvider _serviceProvider;
    private readonly IAuthService _authService;

    // ── Controls ──────────────────────────────────────────────────────────────
    private Panel _stagePanel = null!;
    private Panel _formCard = null!;
    private TextBox _txtUsername = null!;
    private TextBox _txtPassword = null!;
    private CheckBox _chkRemember = null!;
    private Button _btnLogin = null!;
    private Label _lblError = null!;
    private Label _lblCopyright = null!;
    private bool _passwordVisible = false;
    private Image? _logoImage;

    // ── Constructor ───────────────────────────────────────────────────────────
    public LoginForm(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
        _authService = serviceProvider.GetRequiredService<IAuthService>();

        DoubleBuffered = true;
        SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);

        SessionManager.LoadSavedSettings();
        LoadLogoImage();

        BuildUI();
        WireEvents();
        PreFillRememberedUser();

        Shown += async (s, e) =>
        {
            try
            {
                var settingService = _serviceProvider.GetRequiredService<ISettingService>();
                var symbol = await settingService.GetValueAsync("Currency");
                if (!string.IsNullOrWhiteSpace(symbol))
                {
                    UIHelper.CurrencySymbol = symbol;
                }
            }
            catch { }
        };
    }

    private void LoadLogoImage()
    {
        var logoPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "logo", "WWM-logo.png");
        if (!File.Exists(logoPath))
        {
            logoPath = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", "..", "..", "assets", "logo", "WWM-logo.png"));
        }
        if (File.Exists(logoPath))
        {
            _logoImage = Image.FromFile(logoPath);
        }
    }

    // ── UI Construction ───────────────────────────────────────────────────────

    private void BuildUI()
    {
        Text = "Walk & Wear Mall — Login";
        Size = new Size(1080, 680);
        MinimumSize = new Size(940, 600);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.Sizable;
        MaximizeBox = true;
        BackColor = NavyPrimary;
        Icon = UIHelper.AppIcon ?? SystemIcons.Shield;

        // Centered responsive stage (transparent over full-bleed painted navy canvas)
        _stagePanel = new Panel
        {
            Size = new Size(920, 520),
            BackColor = Color.Transparent
        };

        BuildBrandHeader();
        BuildHeroCopy();
        BuildLoginCard();

        // Bottom-center copyright footer
        _lblCopyright = new Label
        {
            Text = "© 2026 Walk & Wear Mall. All Rights Reserved." + Environment.NewLine + "Developed By Looper  •  www.looperofficial.com",
            Font = new Font("Segoe UI", 8.5f, FontStyle.Regular),
            ForeColor = AppTheme.TextMutedOnNavy,
            BackColor = Color.Transparent,
            AutoSize = false,
            Height = 62,
            UseMnemonic = false,
            Dock = DockStyle.Bottom,
            TextAlign = ContentAlignment.TopCenter,
            Padding = new Padding(0, 4, 0, 10)
        };

        Controls.Add(_stagePanel);
        Controls.Add(_lblCopyright);

        CenterStage();
        Resize += (_, _) => CenterStage();
        Paint += LoginForm_Paint;
    }

    private void CenterStage()
    {
        int x = Math.Max(20, (ClientSize.Width - _stagePanel.Width) / 2);
        int y = Math.Max(16, (ClientSize.Height - _lblCopyright.Height - _stagePanel.Height) / 2);
        _stagePanel.Location = new Point(x, y);
    }

    private void BuildBrandHeader()
    {
        var picLogo = new Panel
        {
            Size = new Size(92, 92),
            Location = new Point(16, 16),
            BackColor = Color.Transparent
        };
        picLogo.Paint += (s, e) =>
        {
            if (_logoImage == null) return;
            e.Graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.HighQuality;
            e.Graphics.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
            e.Graphics.CompositingQuality = System.Drawing.Drawing2D.CompositingQuality.HighQuality;
            e.Graphics.DrawImage(_logoImage, new Rectangle(0, 0, picLogo.Width, picLogo.Height));
        };

        var lblBrand = new Label
        {
            Text = "Walk & Wear Mall",
            Font = new Font("Segoe UI", 17f, FontStyle.Bold),
            ForeColor = BeigeSecondary,
            BackColor = Color.Transparent,
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(120, 46)
        };

        _stagePanel.Controls.Add(picLogo);
        _stagePanel.Controls.Add(lblBrand);
    }

    private void BuildHeroCopy()
    {
        var lblHeading = new Label
        {
            Text = "Login into\nyour account",
            Font = new Font("Segoe UI", 30f, FontStyle.Bold),
            ForeColor = BeigeSecondary,
            BackColor = Color.Transparent,
            AutoSize = false,
            Size = new Size(390, 118),
            Location = new Point(16, 175)
        };

        var lblSub = new Label
        {
            Text = "Fast billing, smart inventory & complete store control.",
            Font = new Font("Segoe UI", 11f, FontStyle.Regular),
            ForeColor = AppTheme.TextMutedOnNavy,
            BackColor = Color.Transparent,
            AutoSize = false,
            Size = new Size(380, 50),
            Location = new Point(18, 300)
        };

        _stagePanel.Controls.Add(lblHeading);
        _stagePanel.Controls.Add(lblSub);
    }

    private void BuildLoginCard()
    {
        _formCard = new Panel
        {
            Size = new Size(430, 380),
            Location = new Point(465, 80),
            BackColor = Color.Transparent
        };
        _formCard.Paint += FormCard_Paint;

        int padX = 36;
        int fieldW = _formCard.Width - (padX * 2);

        // Username
        var lblUsername = new Label
        {
            Text = "Username",
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            ForeColor = NavyPrimary,
            BackColor = BeigeSecondary,
            AutoSize = true,
            Location = new Point(padX, 38)
        };

        _txtUsername = new TextBox { TabIndex = 0 };
        var pnlUsername = CreateCardInput(_txtUsername, "Enter your username", fieldW);
        pnlUsername.Location = new Point(padX, 64);

        // Password
        var lblPassword = new Label
        {
            Text = "Password",
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            ForeColor = NavyPrimary,
            BackColor = BeigeSecondary,
            AutoSize = true,
            Location = new Point(padX, 128)
        };

        _txtPassword = new TextBox { TabIndex = 1, PasswordChar = '●' };
        var pnlPassword = CreateCardInput(_txtPassword, "Your password", fieldW, rightPadding: 42);
        pnlPassword.Location = new Point(padX, 154);

        // Toggle password visibility button
        var btnTogglePass = new Button
        {
            Text = "👁",
            Size = new Size(34, 34),
            Location = new Point(fieldW - 41, 6),
            FlatStyle = FlatStyle.Flat,
            BackColor = InputSurface,
            ForeColor = Color.FromArgb(110, 118, 134),
            Cursor = Cursors.Hand,
            Font = new Font("Segoe UI Emoji", 10.5f),
            TabStop = false
        };
        btnTogglePass.FlatAppearance.BorderSize = 0;
        btnTogglePass.FlatAppearance.MouseOverBackColor = Color.FromArgb(241, 245, 249);
        btnTogglePass.Click += (s, e) =>
        {
            _passwordVisible = !_passwordVisible;
            _txtPassword.PasswordChar = _passwordVisible ? '\0' : '●';
            btnTogglePass.ForeColor = _passwordVisible ? NavyPrimary : Color.FromArgb(110, 118, 134);
        };
        pnlPassword.Controls.Add(btnTogglePass);
        btnTogglePass.BringToFront();

        // Error label
        _lblError = new Label
        {
            Text = "",
            Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
            ForeColor = ErrorOnBeige,
            BackColor = BeigeSecondary,
            AutoSize = false,
            Size = new Size(fieldW, 24),
            Location = new Point(padX, 206),
            TextAlign = ContentAlignment.MiddleLeft
        };

        // Remember me & Forgot Password row
        _chkRemember = new CheckBox
        {
            Text = "Remember me",
            Font = new Font("Segoe UI", 9f, FontStyle.Regular),
            ForeColor = NavyPrimary,
            BackColor = BeigeSecondary,
            AutoSize = true,
            Location = new Point(padX, 240),
            Cursor = Cursors.Hand,
            TabIndex = 2
        };

        var lnkForgot = new LinkLabel
        {
            Text = "Forgot password?",
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            LinkColor = NavyPrimary,
            ActiveLinkColor = Color.FromArgb(52, 69, 110),
            VisitedLinkColor = NavyPrimary,
            BackColor = BeigeSecondary,
            AutoSize = true,
            Cursor = Cursors.Hand,
            LinkBehavior = LinkBehavior.HoverUnderline
        };
        lnkForgot.Location = new Point(
            padX + fieldW - lnkForgot.PreferredWidth,
            _chkRemember.Top + (_chkRemember.PreferredSize.Height - lnkForgot.PreferredHeight) / 2);
        lnkForgot.LinkClicked += async (s, e) => await HandleForgotPasswordAsync();

        // Primary Login button (bottom-right inside card, matching reference)
        _btnLogin = new Button
        {
            Text = "Login",
            Size = new Size(136, 44),
            Location = new Point(padX + fieldW - 136, 294),
            FlatStyle = FlatStyle.Flat,
            BackColor = NavyPrimary,
            ForeColor = BeigeSecondary,
            Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
            Cursor = Cursors.Hand,
            TabIndex = 3
        };
        _btnLogin.FlatAppearance.BorderSize = 0;
        _btnLogin.Paint += LoginButton_Paint;
        _btnLogin.MouseEnter += (_, _) => _btnLogin.BackColor = Color.FromArgb(44, 59, 94);
        _btnLogin.MouseLeave += (_, _) => _btnLogin.BackColor = NavyPrimary;

        // Subtle helper label on bottom-left of card
        var lblRoleHint = new Label
        {
            Text = "Authorized Staff Only",
            Font = new Font("Segoe UI", 8.5f, FontStyle.Regular),
            ForeColor = Color.FromArgb(82, 92, 112),
            BackColor = BeigeSecondary,
            AutoSize = true,
            Location = new Point(padX, 308)
        };

        _formCard.Controls.AddRange(new Control[]
        {
            lblUsername, pnlUsername,
            lblPassword, pnlPassword,
            _lblError,
            _chkRemember, lnkForgot,
            lblRoleHint, _btnLogin
        });

        _stagePanel.Controls.Add(_formCard);
    }

    private static Panel CreateCardInput(TextBox textBox, string placeholder, int width, int rightPadding = 14)
    {
        textBox.BorderStyle = BorderStyle.None;
        textBox.BackColor = InputSurface;
        textBox.ForeColor = NavyPrimary;
        textBox.Font = new Font("Segoe UI", 10.5f, FontStyle.Regular);
        textBox.PlaceholderText = placeholder;
        textBox.Margin = new Padding(0);

        var wrapper = new Panel
        {
            BackColor = BeigeSecondary,
            Size = new Size(width, 46)
        };

        void LayoutBox()
        {
            textBox.Width = wrapper.Width - 16 - rightPadding;
            textBox.Location = new Point(16, (wrapper.Height - textBox.Height) / 2);
        }

        wrapper.Resize += (_, _) => LayoutBox();
        LayoutBox();

        wrapper.Controls.Add(textBox);
        wrapper.Click += (_, _) => textBox.Focus();
        wrapper.GotFocus += (_, _) => textBox.Focus();

        wrapper.Paint += (s, e) =>
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            var rect = new Rectangle(1, 1, wrapper.Width - 3, wrapper.Height - 3);
            using var path = CreateRoundedRect(rect, 10);

            using var fillBrush = new SolidBrush(InputSurface);
            g.FillPath(fillBrush, path);

            using var pen = new Pen(textBox.Focused ? NavyPrimary : InputBorder, textBox.Focused ? 1.8f : 1.2f);
            g.DrawPath(pen, path);
        };

        textBox.GotFocus += (_, _) => wrapper.Invalidate();
        textBox.LostFocus += (_, _) => wrapper.Invalidate();

        return wrapper;
    }

    // ── Custom Painting ───────────────────────────────────────────────────────

    private void LoginForm_Paint(object? sender, PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        int w = ClientSize.Width;
        int h = ClientSize.Height;

        // Base deep navy gradient (#1F2A44 -> #182136)
        using (var bgBrush = new LinearGradientBrush(
            new Rectangle(0, 0, Math.Max(1, w), Math.Max(1, h)),
            NavyPrimary,
            Color.FromArgb(24, 33, 54),
            135f))
        {
            g.FillRectangle(bgBrush, 0, 0, w, h);
        }

        // Architectural Lemniscate of Bernoulli (∞) infinity loop background design
        float cx = w * 0.38f;
        float cy = h * 0.52f;
        float a = Math.Max(220f, Math.Min(w * 0.42f, h * 0.65f));

        const int steps = 180;
        var infinityPoints = new PointF[steps + 1];
        for (int i = 0; i <= steps; i++)
        {
            float theta = (float)(i * 2.0 * Math.PI / steps);
            float denom = (float)(1.0 + Math.Sin(theta) * Math.Sin(theta));
            infinityPoints[i] = new PointF(
                cx + (float)(a * Math.Cos(theta) / denom),
                cy + (float)(a * Math.Sin(theta) * Math.Cos(theta) / denom)
            );
        }

        using (var outerGlowPen = new Pen(Color.FromArgb(26, 78, 108, 178), Math.Max(72f, w * 0.09f))
        {
            LineJoin = LineJoin.Round
        })
        {
            g.DrawLines(outerGlowPen, infinityPoints);
        }

        using (var innerRibbonPen = new Pen(Color.FromArgb(38, 48, 68, 114), Math.Max(40f, w * 0.052f))
        {
            LineJoin = LineJoin.Round
        })
        {
            g.DrawLines(innerRibbonPen, infinityPoints);
        }

        using (var accentHairlinePen = new Pen(Color.FromArgb(34, 232, 220, 200), 2f)
        {
            LineJoin = LineJoin.Round
        })
        {
            g.DrawLines(accentHairlinePen, infinityPoints);
        }
    }

    private void FormCard_Paint(object? sender, PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var cardRect = new Rectangle(0, 0, _formCard.Width - 1, _formCard.Height - 1);
        using var path = CreateRoundedRect(cardRect, 18);

        using var fillBrush = new SolidBrush(BeigeSecondary);
        g.FillPath(fillBrush, path);

        using var borderPen = new Pen(Color.FromArgb(60, 255, 255, 255), 1f);
        g.DrawPath(borderPen, path);
    }

    private void LoginButton_Paint(object? sender, PaintEventArgs e)
    {
        var btn = (Button)sender!;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var rect = new Rectangle(0, 0, btn.Width - 1, btn.Height - 1);
        using var path = CreateRoundedRect(rect, 8);
        using var brush = new SolidBrush(btn.BackColor);
        g.FillPath(brush, path);

        TextRenderer.DrawText(
            g,
            btn.Text,
            btn.Font,
            rect,
            btn.ForeColor,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }

    private static GraphicsPath CreateRoundedRect(Rectangle bounds, int radius)
    {
        int d = radius * 2;
        var path = new GraphicsPath();
        path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    // ── Event Wiring ──────────────────────────────────────────────────────────

    private void WireEvents()
    {
        _btnLogin.Click += BtnLogin_Click;
        _txtPassword.KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Enter) _ = PerformLoginAsync();
        };
        _txtUsername.KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Enter) _txtPassword.Focus();
        };
    }

    private void PreFillRememberedUser()
    {
        if (!string.IsNullOrEmpty(SessionManager.RememberedUsername))
        {
            _txtUsername.Text = SessionManager.RememberedUsername;
            _txtUsername.ForeColor = NavyPrimary;
            _chkRemember.Checked = true;
            _txtPassword.Focus();
        }
    }

    private async Task HandleForgotPasswordAsync()
    {
        var username = _txtUsername.Text.Trim();
        if (username == "Enter your username") username = "";

        if (!string.IsNullOrWhiteSpace(username))
        {
            var userService = _serviceProvider.GetRequiredService<IUserService>();
            var users = await userService.GetAllAsync();
            var user = users.FirstOrDefault(u => string.Equals(u.Username, username, StringComparison.OrdinalIgnoreCase));

            if (user != null)
            {
                using var recoveryForm = new PasswordRecoveryForm(_serviceProvider, user.Id, user.Username);
                recoveryForm.ShowDialog(this);
                return;
            }
        }

        using var directRecoveryForm = new PasswordRecoveryForm(_serviceProvider);
        directRecoveryForm.ShowDialog(this);
    }

    // ── Login Logic ───────────────────────────────────────────────────────────

    private async void BtnLogin_Click(object? sender, EventArgs e)
        => await PerformLoginAsync();

    private async Task PerformLoginAsync()
    {
        _lblError.Text = "";

        var username = _txtUsername.Text.Trim();
        var password = _txtPassword.Text;

        if (string.IsNullOrWhiteSpace(username) || username == "Enter your username")
        {
            ShowError("Please enter your username.");
            _txtUsername.Focus();
            return;
        }
        if (string.IsNullOrWhiteSpace(password))
        {
            ShowError("Please enter your password.");
            _txtPassword.Focus();
            return;
        }

        SetFormEnabled(false);
        _btnLogin.Text = "Signing in…";

        try
        {
            var user = await _authService.LoginAsync(username, password);

            if (user == null)
            {
                ShowError("Invalid username or password. Please try again.");
                _txtPassword.Clear();
                _txtPassword.Focus();
                return;
            }

            SessionManager.SetUser(user, _chkRemember.Checked);

            var mainForm = new Forms.Dashboard.MainForm(_serviceProvider);
            mainForm.FormClosed += (_, __) =>
            {
                if (!SessionManager.IsLoggedIn)
                {
                    this.Show();
                    _txtPassword.Clear();
                    _txtUsername.Focus();
                }
                else
                {
                    this.Close();
                }
            };
            mainForm.Show();
            this.Hide();
        }
        catch (Exception ex)
        {
            ShowError($"Login error: {ex.Message}");
        }
        finally
        {
            SetFormEnabled(true);
            _btnLogin.Text = "Login";
        }
    }

    private void ShowError(string message)
    {
        _lblError.Text = "⚠  " + message;
        _lblError.ForeColor = ErrorOnBeige;
    }

    private void SetFormEnabled(bool enabled)
    {
        _txtUsername.Enabled = enabled;
        _txtPassword.Enabled = enabled;
        _btnLogin.Enabled = enabled;
        _chkRemember.Enabled = enabled;
    }

    // ── Keyboard shortcut: Enter to login ─────────────────────────────────────
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Enter && _btnLogin.Enabled)
        {
            _ = PerformLoginAsync();
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }
}
