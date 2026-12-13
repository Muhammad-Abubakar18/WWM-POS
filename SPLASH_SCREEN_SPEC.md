# LOOPER Splash Screen — Exact Design & Implementation Specification

This document specifies **every visual, mathematical, typographic, layout, and behavioral detail** of the LOOPER splash screen so it can be replicated **pixel-for-pixel** in another WinForms (.NET 8 / C#) or cross-framework desktop project.

---

## 1. Window Properties

| Property | Exact Value | Notes |
| :--- | :--- | :--- |
| **Class / Base** | `Form` (WinForms) | Borderless splash window |
| **Text (Window Title)** | `"LOOPER POS"` | Replace with target app name if desired |
| **FormBorderStyle** | `FormBorderStyle.None` | No OS title bar or chrome |
| **StartPosition** | `FormStartPosition.CenterScreen` | Centered on primary monitor |
| **ClientSize** | `680 × 440` px | Fixed client dimensions |
| **BackColor** | `RGB(246, 244, 238)` / `#F6F4EE` | Warm Luxury Ivory Cream fallback |
| **ShowInTaskbar** | `false` | Hidden from Windows taskbar |
| **DoubleBuffered** | `true` | Prevents flicker during 30 FPS repaints |
| **SmoothingMode** | `SmoothingMode.AntiAlias` | Applied in `OnPaint`, `PaintProgressBar`, and `PaintInfinityLoop` |

---

## 2. Exact Color Palette

| Role | RGB / ARGB | Hex | Usage |
| :--- | :--- | :--- | :--- |
| **Form Fallback Background** | `RGB(246, 244, 238)` | `#F6F4EE` | Form `BackColor` |
| **Background Gradient Start** | `RGB(252, 250, 246)` | `#FCFAF6` | Diagonal `45°` gradient top-left |
| **Background Gradient End** | `RGB(242, 239, 231)` | `#F2EFE7` | Diagonal `45°` gradient bottom-right |
| **Linen Texture Grain Lines** | `ARGB(16, 180, 160, 135)` | `#B4A087` (~6% alpha) | Horizontal texture lines (`1px`) |
| **Outer Border** | `RGB(210, 195, 175)` | `#D2C3AF` | `1.5px` outer frame |
| **Inner Inlaid Border** | `ARGB(80, 196, 168, 130)` | `#C4A882` (~31% alpha) | `1px` inner inlaid frame |
| **Champagne Gold (Primary Accent)** | `RGB(196, 168, 130)` | `#C4A882` | Corner brackets, percentage text, accent/progress end, infinity trail start |
| **Champagne Gold Glow** | `ARGB(140, 196, 168, 130)` | `#C4A882` (~55% alpha) | Leading particle outer halo |
| **Midnight Navy (Secondary Accent)** | `RGB(23, 31, 50)` | `#171F32` | Top bar start, progress fill start, infinity trail head |
| **Tagline Text** | `RGB(120, 110, 95)` | `#786E5F` | Subtitle text |
| **Status Text** | `RGB(70, 80, 95)` | `#46505F` | Loading stage message |
| **Copyright Footer Text** | `RGB(145, 135, 120)` | `#918778` | Bottom version & copyright text |
| **Progress Track Background** | `RGB(230, 223, 211)` | `#E6DFD3` | Unfilled progress bar track |
| **Infinity Guide Track** | `RGB(218, 208, 192)` | `#DAD0C0` | Static `∞` loop track (`2.5px`) |
| **Leading Particle Core** | `RGB(255, 255, 255)` | `#FFFFFF` | Pure white center orb |

---

## 3. Background & Ornamental Rendering (`OnPaint`)

All background layers are painted in `OnPaint(PaintEventArgs e)` in the following exact order:

1. **Luxury Warm Ivory Diagonal Gradient**
   - `LinearGradientBrush(ClientRectangle, RGB(252, 250, 246), RGB(242, 239, 231), 45f)`
   - Fills entire `ClientRectangle` (`680 × 440`).

2. **Subtle Linen Texture Lines**
   - `Pen(ARGB(16, 180, 160, 135), 1f)`
   - Horizontal lines from `x = 14` to `x = ClientSize.Width - 14` (`666`).
   - Drawn every `8px` vertically: `for (int y = 14; y < ClientSize.Height - 14; y += 8)`.

3. **Inlaid Gold Double Border**
   - **Outer border:** `Pen(RGB(210, 195, 175), 1.5f)` → `DrawRectangle(penOuter, 1, 1, ClientSize.Width - 3, ClientSize.Height - 3)` (`x=1, y=1, w=677, h=437`).
   - **Inner border:** `Pen(ARGB(80, 196, 168, 130), 1f)` → `DrawRectangle(penInner, 8, 8, ClientSize.Width - 17, ClientSize.Height - 17)` (`x=8, y=8, w=663, h=423`).

4. **Corner Ornamental Brackets**
   - `Pen(RGB(196, 168, 130), 2f)` with bracket arm length `cSize = 14` px:
     - **Top-Left:** `(14, 14) → (28, 14)` and `(14, 14) → (14, 28)`
     - **Top-Right:** `(651, 14) → (665, 14)` and `(665, 14) → (665, 28)` *(using `ClientSize.Width - 15`)*
     - **Bottom-Left:** `(14, 425) → (28, 425)` and `(14, 411) → (14, 425)` *(using `ClientSize.Height - 15`)*
     - **Bottom-Right:** `(651, 425) → (665, 425)` and `(665, 411) → (665, 425)`

5. **Top Brand Accent Line**
   - `LinearGradientBrush(Rectangle(0, 0, ClientSize.Width, 4), RGB(23, 31, 50), RGB(196, 168, 130), LinearGradientMode.Horizontal)`
   - Filled across `(0, 0, 680, 4)`.

---

## 4. Controls & Exact Layout Coordinates (`680 × 440`)

```text
┌────────────────────────────────────────────────────────────────────────┐ 0
│ ███████████████████ 4px Top Gradient Accent Bar ██████████████████████ │ 4
│  ┌──────────────────────────────────────────────────────────────────┐  │ 8 (inner border)
│  │ ┌─ 14px                                                   14px ─┐│  │ 14
│  │ │                                                               ││  │
│  │                   [  _picLogo: 320 × 88  ]                      ││  │ y = 38 .. 126
│  │                                                                 ││  │
│  │         UNTIL FINISH   •   ENTERPRISE POINT OF SALE             ││  │ y = 134 .. 156
│  │                                                                 ││  │
│  │                    [ _pnlInfinity: 240 × 84 ]                   ││  │ y = 168 .. 252
│  │                                                                 ││  │
│  │   Starting LOOPER POS...                                  0%    ││  │ y = 274 .. 296
│  │   █████████████████████░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░    ││  │ y = 302 .. 310
│  │                                                                 ││  │
│  │   Version 2.0.0   •   Developed by Looper Technologies ...      ││  │ y = 392 .. 416
│  │ └─                                                            ─┘│  │ 425
│  └──────────────────────────────────────────────────────────────────┘  │ 431
└────────────────────────────────────────────────────────────────────────┘ 440
```

| Control | Type | Location `(X, Y)` | Size `(W × H)` | Styling & Exact Text / Font |
| :--- | :--- | :--- | :--- | :--- |
| `_picLogo` | `PictureBox` | `(180, 38)` *(centered)* | `320 × 88` | `SizeMode = Zoom`, `BackColor = Transparent` |
| `_lblTagline` | `Label` | `(0, 134)` | `680 × 22` | `"UNTIL FINISH   •   ENTERPRISE POINT OF SALE"`<br>Font: `Segoe UI, 8.5pt, Bold`<br>Color: `RGB(120, 110, 95)`<br>`TextAlign = MiddleCenter`, `UseMnemonic = false` |
| `_pnlInfinity` | `Panel` | `(220, 168)` *(centered)* | `240 × 84` | `BackColor = Transparent`, custom `Paint` handler |
| `_lblStatus` | `Label` | `(80, 274)` | `420 × 22` | Initial: `"Starting LOOPER POS..."`<br>Font: `Segoe UI, 9.5pt, Regular`<br>Color: `RGB(70, 80, 95)`<br>`BackColor = Transparent`, `UseMnemonic = false` |
| `_lblPercent` | `Label` | `(500, 274)` | `100 × 22` | Initial: `"0%"`<br>Font: `Segoe UI, 9.5pt, Bold`<br>Color: `RGB(196, 168, 130)`<br>`TextAlign = MiddleRight`, `BackColor = Transparent`, `UseMnemonic = false` |
| `_pnlProgress` | `Panel` | `(80, 302)` | `520 × 8` | `BackColor = RGB(230, 223, 211)`<br>Custom `Paint` handler for gradient fill |
| `_lblCopyright` | `Label` | `(0, 392)` | `680 × 24` | `"Version 2.0.0   •   Developed by Looper Technologies   •   All rights reserved."`<br>Font: `Segoe UI, 8.5pt, Regular`<br>Color: `RGB(145, 135, 120)`<br>`TextAlign = MiddleCenter`, `UseMnemonic = false` |

> **Important WinForms Detail:** `UseMnemonic = false` is set on all labels so `&` characters in status/copyright strings are never interpreted as accelerator underscores.

---

## 5. Mathematical Infinity Loop Animation (`PaintInfinityLoop`)

### Curve Equation: Lemniscate of Bernoulli ($\infty$)
Centered inside `_pnlInfinity` (`240 × 84`):
- Center: `cx = 120f` (`Width / 2f`), `cy = 42f` (`Height / 2f`)
- Scale factor: `a = 82f`
- Parametric equations for parameter $\theta$:
  $$\text{denom} = 1 + \sin^2(\theta)$$
  $$x(\theta) = cx + \frac{a \cdot \cos(\theta)}{\text{denom}}$$
  $$y(\theta) = cy + \frac{a \cdot \sin(\theta)\cos(\theta)}{\text{denom}}$$

### Rendering Layers (in order)
1. **Background Guide Track**
   - Sample `steps = 120` segments (`121` points from $\theta = 0$ to $2\pi$).
   - Draw using `g.DrawLines(penTrack, points)` with `Pen(RGB(218, 208, 192), 2.5f)`.
   - *(Note: Using `g.DrawLines` directly instead of `GraphicsPath.GetLastPoint()` avoids GDI+ `ArgumentException` crashes.)*

2. **Glowing Particle Trail**
   - `trailLength = 16` (loop `i = 16` down to `0`).
   - Parameter offset: `theta = _t - (i * 0.045f)`.
   - Normalized factor: `factor = 1.0f - ((float)i / trailLength)` (`0.0` at tail, `1.0` at head).
   - Quadratic alpha falloff: `alpha = (int)(255 * factor * factor)`.
   - Particle radius: `radius = 2.5f + (factor * 5.0f)` (scales from `2.5px` to `7.5px`).
   - Linear color interpolation from Champagne Gold `(196, 168, 130)` at tail to Midnight Navy `(23, 31, 50)` at head:
     - `r  = (int)(196 + (23 - 196) * factor)`
     - `gr = (int)(168 + (31 - 168) * factor)`
     - `b  = (int)(130 + (50 - 130) * factor)`
   - Drawn as filled ellipses: `FillEllipse(brushTrail, x - radius, y - radius, radius * 2, radius * 2)`.

3. **Leading Head Particle & Radiant Halo**
   - Evaluated at `_t` (`hx`, `hy`):
   - **Outer Champagne Gold Glow:** `SolidBrush(ARGB(140, 196, 168, 130))`, `18 × 18` ellipse centered at `(hx - 9, hy - 9)`.
   - **Core Orb:** `SolidBrush(Color.White)`, `8 × 8` ellipse centered at `(hx - 4f, hy - 4f)`.

---

## 6. Animation Timer & Progress Bar Interpolation

- **Timer:** `System.Windows.Forms.Timer { Interval = 33 }` (~30 FPS).
- **Lifecycle:** Starts on `Form.Load`; stops and disposes on `Form.FormClosed`.
- **Per-Tick Logic:**
  1. Advance infinity parameter:
     ```csharp
     _t += 0.075f;
     if (_t > (float)(Math.PI * 2))
         _t -= (float)(Math.PI * 2);
     ```
  2. Smoothly interpolate progress bar toward `_targetProgress`:
     ```csharp
     if (_currentProgress < _targetProgress)
     {
         _currentProgress = Math.Min(_targetProgress, _currentProgress + 1.8f);
         _lblPercent.Text = $"{(int)Math.Round(_currentProgress)}%";
         _pnlProgress.Invalidate();
     }
     ```
  3. Redraw infinity loop: `_pnlInfinity.Invalidate();`
- **Progress Bar Fill (`PaintProgressBar`):**
  - `fillW = (int)Math.Round(_pnlProgress.Width * (_currentProgress / 100f))`
  - If `fillW > 0`, fills `(0, 0, fillW, 8)` with a horizontal `LinearGradientBrush` spanning the full `_pnlProgress.Width` (`520px`) from Midnight Navy `RGB(23, 31, 50)` to Champagne Gold `RGB(196, 168, 130)`.
- **Thread-Safe Status Updates (`UpdateStatus(int percent, string status)`):**
  - Clamps `percent` to `[0, 100]`.
  - Uses `BeginInvoke` when `InvokeRequired` is `true` so background `Task.Run` initialization can update `_lblStatus.Text` safely.

---

## 7. Non-Locking Logo Image Loader (`LoadLogoImage`)

Searches candidate filenames in priority order:
1. `withoutBG.png`
2. `withBG.jpg`
3. `looper.png`
4. `ZS-logo.png`

Searches directories in order:
1. `<BaseDirectory>\logo`
2. `<BaseDirectory>`
3. `<CurrentDirectory>\assets\logo`
4. `<BaseDirectory>\..\..\..\..\..\assets\logo`
5. `<BaseDirectory>\..\..\..\assets\logo`
6. `<AppContext.BaseDirectory>\logo`

Reads bytes into memory (`File.ReadAllBytes` → `MemoryStream` → `new Bitmap(ms)`) so the image file on disk is never locked by GDI+.

---

## 8. Startup Orchestration (`Program.cs` Integration)

To ensure the infinity animation and progress bar are visible long enough to feel smooth (even on fast SSD machines), `Program.cs` enforces a **minimum 1800 ms display duration** while pumping WinForms UI events:

```csharp
using var splash = new Forms.Splash.SplashScreenForm();
splash.Show();
splash.Refresh();

var initTask = Task.Run(async () =>
{
    splash.UpdateStatus(15, "Initializing Core Engine...");
    // 1. Configure DI & services

    splash.UpdateStatus(45, "Configuring database & automated backup...");
    // 2. Initialize scheduler / background services

    splash.UpdateStatus(70, "Verifying database integrity...");
    // 3. Run migrations / seed database

    splash.UpdateStatus(95, "Loading security & terminal modules...");
    await Task.Delay(250);

    splash.UpdateStatus(100, "Ready!");
    await Task.Delay(200);
});

var startTime = DateTime.UtcNow;
while (!initTask.IsCompleted || (DateTime.UtcNow - startTime).TotalMilliseconds < 1800)
{
    Application.DoEvents();
    System.Threading.Thread.Sleep(15);
}

if (initTask.IsFaulted)
{
    throw initTask.Exception?.InnerException ?? new Exception("Startup initialization failed.");
}

splash.Close();
Application.Run(new Forms.Login.LoginForm(ServiceProvider));
```

---

## 9. Complete Drop-In C# Class (`SplashScreenForm.cs`)

Copy this file directly into your new WinForms (.NET 8) project and update the `namespace`, logo filenames, tagline, and copyright string as needed:

```csharp
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace YourApp.Forms.Splash;

public class SplashScreenForm : Form
{
    private readonly System.Windows.Forms.Timer _animTimer;
    private float _t = 0f;
    private int _targetProgress = 0;
    private float _currentProgress = 0f;
    private string _statusText = "Starting LOOPER POS...";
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
        Text = "LOOPER POS";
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
            Text = "UNTIL FINISH   •   ENTERPRISE POINT OF SALE",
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
            Text = "Version 2.0.0   •   Developed by Looper Technologies   •   All rights reserved.",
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
        };
    }

    public void UpdateStatus(int percent, string status)
    {
        _targetProgress = Math.Clamp(percent, 0, 100);
        _statusText = status;

        if (InvokeRequired)
        {
            BeginInvoke(new Action(() =>
            {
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
            string[] candidates = { "withoutBG.png", "withBG.jpg", "looper.png", "ZS-logo.png" };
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
```
