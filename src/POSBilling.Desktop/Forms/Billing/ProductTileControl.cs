using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using POSBilling.Business.DTOs;
using POSBilling.Desktop.Helpers;

namespace POSBilling.Desktop.Forms.Billing;

public class ProductTileControl : UserControl
{
    private ProductDto _product = null!;
    private bool _hidePrice;
    private bool _isHovered = false;

    public int ProductId => _product?.Id ?? 0;
    public ProductDto Product => _product;

    private Label _lblCartBadge = null!;
    private PictureBox _pbImage = null!;
    private Label _lblFallbackImage = null!;
    private Label _lblName = null!;
    private Label _lblPrice = null!;
    private Label _lblBadge = null!;
    private readonly ToolTip _hoverToolTip = new()
    {
        IsBalloon = false,
        ShowAlways = true,
        InitialDelay = 250,
        ReshowDelay = 100,
        AutoPopDelay = 8000
    };

    public event EventHandler<ProductDto>? ProductClicked;

    public ProductTileControl()
    {
        BuildUI();
    }

    public ProductTileControl(ProductDto product, bool hidePrice = false) : this()
    {
        Bind(product, hidePrice, 0);
    }

    public void Bind(ProductDto product, bool hidePrice, int inCartQty)
    {
        _product = product;
        _hidePrice = hidePrice;

        // 1. Update Image / Fallback
        var cachedImg = ImageCache.GetThumbnail(_product.ImagePath);
        if (cachedImg != null)
        {
            _pbImage.Image = cachedImg;
            _pbImage.Visible = true;
            _lblFallbackImage.Visible = false;
        }
        else
        {
            _lblFallbackImage.Text = _product.Name.Length > 2 ? _product.Name.Substring(0, 2).ToUpper() : _product.Name.ToUpper();
            _lblFallbackImage.Visible = true;
            _pbImage.Visible = false;
        }

        // 2. Update Name (auto-wrap up to 5 words / 3 lines, full name on hover)
        _lblName.Text = FormatDisplayName(_product.Name);
        SetTileToolTip(_product.Name);

        // 3. Update Price
        var unitSuffix = string.IsNullOrWhiteSpace(_product.Unit) || _product.Unit.Equals("Pcs", StringComparison.OrdinalIgnoreCase)
            ? ""
            : $" / {_product.Unit}";
        _lblPrice.Text = _hidePrice ? "—" : $"{UIHelper.FormatCurrency(_product.SellingPrice)}{unitSuffix}";
        _lblPrice.ForeColor = _hidePrice ? AppTheme.TextSecondary : AppTheme.AccentPrimary;

        // 4. Update Badge
        var hasVariants = _product.Variants != null && _product.Variants.Count > 0;
        var unitTag = (!string.IsNullOrWhiteSpace(_product.Unit) && !_product.Unit.Equals("Pcs", StringComparison.OrdinalIgnoreCase))
            ? $" ({_product.Unit})"
            : "";
        _lblBadge.Text = hasVariants ? $"🎨 {_product.Variants!.Count} Variants{unitTag}" : (_product.CurrentStock <= 0 ? "✖ Out of Stock" : $"● {_product.CurrentStock} in stock");
        _lblBadge.ForeColor = hasVariants
            ? (AppTheme.IsDarkMode ? AppTheme.SecondaryBackground : Color.FromArgb(2, 132, 199))
            : (_product.CurrentStock <= 0 ? AppTheme.AccentDanger : AppTheme.AccentSuccess);
        _lblBadge.BackColor = hasVariants
            ? (AppTheme.IsDarkMode ? Color.FromArgb(36, 52, 82) : Color.FromArgb(224, 242, 254))
            : Color.Transparent;

        // 5. Update Cart Badge
        UpdateCartQuantity(inCartQty);

        Visible = true;
        Invalidate();
    }

    public void UpdateCartQuantity(int qty)
    {
        if (qty > 0)
        {
            _lblCartBadge.Text = $"🛒 {qty} in Cart";
            _lblCartBadge.Visible = true;
            _lblCartBadge.BringToFront();
        }
        else
        {
            _lblCartBadge.Visible = false;
        }
    }

    private void BuildUI()
    {
        Size = new Size(175, 230);
        Margin = new Padding(8);
        BackColor = AppTheme.BackgroundCard;
        Cursor = Cursors.Hand;
        DoubleBuffered = true;

        var imageSurfaceColor = AppTheme.IsDarkMode ? Color.FromArgb(22, 32, 54) : AppTheme.BackgroundInput;

        // 1. Image Container Panel (Height = 96 so name has room for 3 wrapped lines)
        var pnlImage = new Panel
        {
            Dock = DockStyle.Top,
            Height = 96,
            BackColor = imageSurfaceColor
        };

        _lblCartBadge = new Label
        {
            Text = "🛒 1 in Cart",
            Font = new Font("Segoe UI", 8f, FontStyle.Bold),
            BackColor = Color.FromArgb(245, 158, 11),
            ForeColor = Color.Black,
            AutoSize = true,
            Padding = new Padding(4, 2, 4, 2),
            Location = new Point(6, 6),
            Visible = false
        };

        _pbImage = new PictureBox
        {
            Dock = DockStyle.Fill,
            SizeMode = PictureBoxSizeMode.Zoom,
            BackColor = Color.Transparent,
            Visible = false
        };

        _lblFallbackImage = new Label
        {
            Text = "--",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter,
            Font = new Font("Segoe UI", 22f, FontStyle.Bold),
            ForeColor = AppTheme.TextSecondary,
            BackColor = imageSurfaceColor,
            Visible = false
        };

        pnlImage.Controls.Add(_lblCartBadge);
        pnlImage.Controls.Add(_pbImage);
        pnlImage.Controls.Add(_lblFallbackImage);

        // 2. Info Container Panel (Dock = Fill)
        var pnlInfo = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(8, 4, 8, 6),
            BackColor = Color.Transparent
        };

        _lblName = new Label
        {
            Text = "",
            Dock = DockStyle.Top,
            Height = 56,
            TextAlign = ContentAlignment.MiddleCenter,
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            ForeColor = AppTheme.TextPrimary,
            AutoEllipsis = true,
            UseMnemonic = false,
            BackColor = Color.Transparent
        };

        _lblPrice = new Label
        {
            Text = "",
            Dock = DockStyle.Top,
            Height = 24,
            TextAlign = ContentAlignment.MiddleCenter,
            Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
            ForeColor = AppTheme.AccentPrimary,
            BackColor = Color.Transparent
        };

        _lblBadge = new Label
        {
            Text = "",
            Dock = DockStyle.Bottom,
            Height = 24,
            TextAlign = ContentAlignment.MiddleCenter,
            Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
            BackColor = Color.Transparent
        };

        pnlInfo.Controls.Add(_lblBadge);
        pnlInfo.Controls.Add(_lblPrice);
        pnlInfo.Controls.Add(_lblName);

        Controls.Add(pnlInfo);
        Controls.Add(pnlImage);

        // Forward click events from all controls
        void BindClick(Control c)
        {
            c.Click += (s, e) =>
            {
                if (_product != null) ProductClicked?.Invoke(this, _product);
            };
            c.MouseEnter += (s, e) => SetHover(true);
            c.MouseLeave += (s, e) => SetHover(false);
            foreach (Control child in c.Controls)
            {
                BindClick(child);
            }
        }

        BindClick(this);

        Paint += (s, e) =>
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            var borderCol = _isHovered ? AppTheme.AccentPrimary : AppTheme.BorderDefault;
            var borderWidth = _isHovered ? 2f : 1f;

            using var pen = new Pen(borderCol, borderWidth);
            e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
        };
    }

    private static string FormatDisplayName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return string.Empty;
        var words = name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length <= 5) return string.Join(" ", words);
        return string.Join(" ", words.Take(5)) + "...";
    }

    private void SetTileToolTip(string fullName)
    {
        void ApplyTip(Control c)
        {
            _hoverToolTip.SetToolTip(c, fullName);
            foreach (Control child in c.Controls)
            {
                ApplyTip(child);
            }
        }
        ApplyTip(this);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _hoverToolTip.Dispose();
        }
        base.Dispose(disposing);
    }

    private void SetHover(bool hovered)
    {
        if (_isHovered != hovered)
        {
            _isHovered = hovered;
            BackColor = _isHovered ? AppTheme.BackgroundPanel : AppTheme.BackgroundCard;
            Invalidate();
        }
    }
}
