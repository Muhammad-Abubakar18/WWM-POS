using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace POSBilling.Desktop.Forms.Splash;

/// <summary>
/// Borderless luxury ivory &amp; champagne-gold splash screen with Lemniscate of Bernoulli (∞)
/// particle animation and smooth progress bar interpolation.
/// </summary>
public class SplashScreenForm : Form
{
    private readonly System.Windows.Forms.Timer _animTimer;
    private float _t = 0f;
    private int _targetProgress = 0;
    private float _currentProgress = 0f;
    private string _statusText = "Starting HS fitness & sports...";
    private readonly Image? _logoImage;
    private readonly PictureBox _picLogo;
    private readonly Label _lblTagline;
    private readonly Panel _pnlInfinity;
    private readonly Label _lblStatus;
    private readonly Label _lblPercent;
    private readonly Panel _pnlProgress;
    private readonly Label _lblCopyright;

    public SplashScreenForm()
    {
        Text = "HS fitness & sports";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(680, 440);
        BackColor = Color.FromArgb(246, 244, 238);
        ShowInTaskbar = false;
        DoubleBuffered = true;

        _logoImage = LoadLogoImage();

        _picLogo = new PictureBox
        {
            SizeMode = PictureBoxSizeMode.Zoom,
            Size = new Size(320, 88),
            Location = new Point((ClientSize.Width - 320) / 2, 38),
            BackColor = Color.Transparent
        };
        if (_logoImage != null)
        {
            _picLogo.Image = _logoImage;
        }

        _lblTagline = new Label
        {
            Text = "HS FITNESS & SPORTS   •   ENTERPRISE POINT OF SALE",
            Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
            ForeColor = Color.FromArgb(120, 110, 95),
            TextAlign = ContentAlignment.MiddleCenter,
            Size = new Size(ClientSize.Width, 22),
            Location = new Point(0, 134),
            BackColor = Color.Transparent,
            UseMnemonic = false
        };

        _pnlInfinity = new Panel
        {
            Size = new Size(240, 84),
            Location = new Point((ClientSize.Width - 240) / 2, 168),
            BackColor = Color.Transparent
        };
        _pnlInfinity.Paint += PaintInfinityLoop;

        _lblStatus = new Label
        {
            Text = _statusText,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Regular),
            ForeColor = Color.FromArgb(70, 80, 95),
            Location = new Point(80, 274),
            Size = new Size(420, 22),
            BackColor = Color.Transparent,
            UseMnemonic = false
        };

        _lblPercent = new Label
        {
            Text = "0%",
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            ForeColor = Color.FromArgb(196, 168, 130),
            Location = new Point(500, 274),
            Size = new Size(100, 22),
            TextAlign = ContentAlignment.MiddleRight,
            BackColor = Color.Transparent,
            UseMnemonic = false
        };

        _pnlProgress = new Panel
        {
            Location = new Point(80, 302),
            Size = new Size(520, 8),
            BackColor = Color.FromArgb(230, 223, 211)
        };
        _pnlProgress.Paint += PaintProgressBar;

        _lblCopyright = new Label
        {
            Text = "Version 2.0.0   •   HS fitness & sports   •   All rights reserved.",
            Font = new Font("Segoe UI", 8.5f, FontStyle.Regular),
            ForeColor = Color.FromArgb(145, 135, 120),
            TextAlign = ContentAlignment.MiddleCenter,
            Size = new Size(ClientSize.Width, 24),
            Location = new Point(0, 392),
            BackColor = Color.Transparent,
            UseMnemonic = false
        };

        Controls.AddRange(new Control[]
        {
            _picLogo,
            _lblTagline,
            _pnlInfinity,
            _lblStatus,
            _lblPercent,
            _pnlProgress,
            _lblCopyright
        });

        _animTimer = new System.Windows.Forms.Timer { Interval = 33 };
        _animTimer.Tick += (s, e) =>
        {
            _t += 0.075f;
            if (_t > (float)(Math.PI * 2))
                _t -= (float)(Math.PI * 2);

            if (_currentProgress < _targetProgress)
            {
                _currentProgress = Math.Min(_targetProgress, _currentProgress + 1.8f);
                _lblPercent.Text = $"{(int)Math.Round(_currentProgress)}%";
                _pnlProgress.Invalidate();
            }

            _pnlInfinity.Invalidate();
        };

        Load += (s, e) => _animTimer.Start();
        FormClosed += (s, e) =>
        {
            _animTimer.Stop();
            _animTimer.Dispose();
            _logoImage?.Dispose();
        };
    }

    public void UpdateStatus(int percent, string status)
    {
        _targetProgress = Math.Clamp(percent, 0, 100);
        _statusText = status;

        if (IsDisposed) return;

        if (InvokeRequired)
        {
            BeginInvoke(new Action(() =>
            {
                if (!IsDisposed)
                    _lblStatus.Text = _statusText;
            }));
        }
        else
        {
            _lblStatus.Text = _statusText;
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        using (var brushBg = new LinearGradientBrush(
            ClientRectangle,
            Color.FromArgb(252, 250, 246),
            Color.FromArgb(242, 239, 231),
            45f))
        {
            g.FillRectangle(brushBg, ClientRectangle);
        }

        using (var penGrain = new Pen(Color.FromArgb(16, 180, 160, 135), 1f))
        {
            for (int y = 14; y < ClientSize.Height - 14; y += 8)
            {
                g.DrawLine(penGrain, 14, y, ClientSize.Width - 14, y);
            }
        }

        using (var penOuter = new Pen(Color.FromArgb(210, 195, 175), 1.5f))
        {
            g.DrawRectangle(penOuter, 1, 1, ClientSize.Width - 3, ClientSize.Height - 3);
        }

        using (var penInner = new Pen(Color.FromArgb(80, 196, 168, 130), 1f))
        {
            g.DrawRectangle(penInner, 8, 8, ClientSize.Width - 17, ClientSize.Height - 17);
        }

        using (var penCorner = new Pen(Color.FromArgb(196, 168, 130), 2f))
        {
            int cSize = 14;
            g.DrawLine(penCorner, 14, 14, 14 + cSize, 14);
            g.DrawLine(penCorner, 14, 14, 14, 14 + cSize);

            g.DrawLine(penCorner, ClientSize.Width - 15 - cSize, 14, ClientSize.Width - 15, 14);
            g.DrawLine(penCorner, ClientSize.Width - 15, 14, ClientSize.Width - 15, 14 + cSize);

            g.DrawLine(penCorner, 14, ClientSize.Height - 15, 14 + cSize, ClientSize.Height - 15);
            g.DrawLine(penCorner, 14, ClientSize.Height - 15 - cSize, 14, ClientSize.Height - 15);

            g.DrawLine(penCorner, ClientSize.Width - 15 - cSize, ClientSize.Height - 15, ClientSize.Width - 15, ClientSize.Height - 15);
            g.DrawLine(penCorner, ClientSize.Width - 15, ClientSize.Height - 15 - cSize, ClientSize.Width - 15, ClientSize.Height - 15);
        }

        using (var brushAccent = new LinearGradientBrush(
            new Rectangle(0, 0, ClientSize.Width, 4),
            Color.FromArgb(23, 31, 50),
            Color.FromArgb(196, 168, 130),
            LinearGradientMode.Horizontal))
        {
            g.FillRectangle(brushAccent, 0, 0, ClientSize.Width, 4);
        }
    }

    private void PaintProgressBar(object? sender, PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        int fillW = (int)Math.Round(_pnlProgress.Width * (_currentProgress / 100f));
        if (fillW > 0)
        {
            using var brushFill = new LinearGradientBrush(
                new Rectangle(0, 0, _pnlProgress.Width, _pnlProgress.Height),
                Color.FromArgb(23, 31, 50),
                Color.FromArgb(196, 168, 130),
                LinearGradientMode.Horizontal);

            g.FillRectangle(brushFill, 0, 0, fillW, _pnlProgress.Height);
        }
    }

    private void PaintInfinityLoop(object? sender, PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        float cx = _pnlInfinity.Width / 2f;
        float cy = _pnlInfinity.Height / 2f;
        float a = 82f;

        const int steps = 120;
        var points = new PointF[steps + 1];
        for (int i = 0; i <= steps; i++)
        {
            float theta = (float)(i * 2 * Math.PI / steps);
            float denom = (float)(1.0 + Math.Sin(theta) * Math.Sin(theta));
            points[i] = new PointF(
                cx + (float)(a * Math.Cos(theta) / denom),
                cy + (float)(a * Math.Sin(theta) * Math.Cos(theta) / denom)
            );
        }

        using var penTrack = new Pen(Color.FromArgb(218, 208, 192), 2.5f);
        g.DrawLines(penTrack, points);

        const int trailLength = 16;
        for (int i = trailLength; i >= 0; i--)
        {
            float theta = _t - (i * 0.045f);
            float denom = (float)(1.0 + Math.Sin(theta) * Math.Sin(theta));
            float x = cx + (float)(a * Math.Cos(theta) / denom);
            float y = cy + (float)(a * Math.Sin(theta) * Math.Cos(theta) / denom);

            float factor = 1.0f - ((float)i / trailLength);
            int alpha = (int)(255 * factor * factor);
            float radius = 2.5f + (factor * 5.0f);

            int r = (int)(196 + (23 - 196) * factor);
            int gr = (int)(168 + (31 - 168) * factor);
            int b = (int)(130 + (50 - 130) * factor);

            using var brushTrail = new SolidBrush(Color.FromArgb(alpha, Math.Clamp(r, 0, 255), Math.Clamp(gr, 0, 255), Math.Clamp(b, 0, 255)));
            g.FillEllipse(brushTrail, x - radius, y - radius, radius * 2, radius * 2);
        }

        float headDenom = (float)(1.0 + Math.Sin(_t) * Math.Sin(_t));
        float hx = cx + (float)(a * Math.Cos(_t) / headDenom);
        float hy = cy + (float)(a * Math.Sin(_t) * Math.Cos(_t) / headDenom);

        using var brushGlow = new SolidBrush(Color.FromArgb(140, 196, 168, 130));
        g.FillEllipse(brushGlow, hx - 9, hy - 9, 18, 18);

        using var brushCore = new SolidBrush(Color.White);
        g.FillEllipse(brushCore, hx - 4f, hy - 4f, 8, 8);
    }

    private static Image? LoadLogoImage()
    {
        try
        {
            string[] candidates = { "HS-logo.png", "HS.jpeg", "withoutBG.png", "looper.png" };
            foreach (var name in candidates)
            {
                string[] possibleDirs = new[]
                {
                    Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "logo"),
                    AppDomain.CurrentDomain.BaseDirectory,
                    Path.Combine(Directory.GetCurrentDirectory(), "assets", "logo"),
                    Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", "..", "..", "assets", "logo")),
                    Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", "assets", "logo")),
                    Path.Combine(AppContext.BaseDirectory, "logo")
                };

                foreach (var dir in possibleDirs)
                {
                    var p = Path.Combine(dir, name);
                    if (File.Exists(p))
                    {
                        var bytes = File.ReadAllBytes(p);
                        using var ms = new MemoryStream(bytes);
                        return new Bitmap(ms);
                    }
                }
            }
        }
        catch { }
        return null;
    }
}
