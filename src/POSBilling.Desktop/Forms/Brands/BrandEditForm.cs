using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using POSBilling.Business.DTOs;
using POSBilling.Business.Interfaces;
using POSBilling.Desktop.Helpers;
using Microsoft.Extensions.DependencyInjection;

namespace POSBilling.Desktop.Forms.Brands;

public sealed class BrandEditForm : Form
{
    private readonly IBrandService _brandService;
    private readonly int? _brandId;

    private TextBox _txtName = null!;
    private TextBox _txtCountry = null!;
    private TextBox _txtDescription = null!;
    private Button _btnSave = null!;
    private Button _btnCancel = null!;

    public BrandEditForm(IServiceProvider serviceProvider, int? brandId = null)
    {
        _brandService = serviceProvider.GetRequiredService<IBrandService>();
        _brandId = brandId;

        InitializeComponent();
        if (_brandId.HasValue)
        {
            Load += async (_, __) => await LoadBrandAsync();
        }
    }

    private void InitializeComponent()
    {
        Text = _brandId.HasValue ? "HS fitness & sports — Edit Brand" : "HS fitness & sports — Add Brand";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        Size = new Size(540, 480);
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
            Text = _brandId.HasValue ? "✏ Edit Brand" : "＋ Add New Brand",
            Font = AppTheme.FontTitle,
            ForeColor = AppTheme.TextPrimary,
            AutoSize = true,
            Location = new Point(28, 20)
        };

        var lblSubtitle = new Label
        {
            Text = "Brands allow cataloging sports gear by manufacturer and country of origin.",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            AutoSize = true,
            Location = new Point(28, 52)
        };

        // Form Fields
        int y = 90;

        var lblName = new Label { Text = "Brand Name *", ForeColor = AppTheme.TextPrimary, Font = AppTheme.FontBodyBold, AutoSize = true, Location = new Point(28, y) };
        _txtName = new TextBox { Width = 468, Font = AppTheme.FontBody };
        var pnlName = AppTheme.WrapInputPanel(_txtName, "e.g. Nike, Adidas, Wilson (required)");
        pnlName.Location = new Point(28, y + 22);
        pnlName.Width = 468;

        y += 74;
        var lblCountry = new Label { Text = "Country of Origin", ForeColor = AppTheme.TextPrimary, Font = AppTheme.FontBodyBold, AutoSize = true, Location = new Point(28, y) };
        _txtCountry = new TextBox { Width = 468, Font = AppTheme.FontBody };
        var pnlCountry = AppTheme.WrapInputPanel(_txtCountry, "e.g. USA, Germany, Japan (optional)");
        pnlCountry.Location = new Point(28, y + 22);
        pnlCountry.Width = 468;

        y += 74;
        var lblDesc = new Label { Text = "Description / Focus", ForeColor = AppTheme.TextPrimary, Font = AppTheme.FontBodyBold, AutoSize = true, Location = new Point(28, y) };
        _txtDescription = new TextBox
        {
            Width = 468,
            Height = 70,
            Font = AppTheme.FontBody,
            Multiline = true,
            ScrollBars = ScrollBars.Vertical,
            BackColor = AppTheme.BackgroundInput,
            ForeColor = AppTheme.TextPrimary,
            BorderStyle = BorderStyle.FixedSingle,
            PlaceholderText = "Brand product categories or background notes (optional)"
        };
        _txtDescription.Location = new Point(28, y + 22);

        // Bottom Actions
        y += 115;
        _btnCancel = new Button { Text = "Cancel", Width = 110, Height = 42, Location = new Point(246, y) };
        AppTheme.StyleSecondaryButton(_btnCancel);
        _btnCancel.Click += (_, __) => DialogResult = DialogResult.Cancel;

        _btnSave = new Button { Text = _brandId.HasValue ? "Save Changes" : "Create Brand", Width = 140, Height = 42, Location = new Point(366, y) };
        AppTheme.StylePrimaryButton(_btnSave);
        _btnSave.Click += async (_, __) => await SaveAsync();

        container.Controls.AddRange(new Control[]
        {
            lblTitle, lblSubtitle,
            lblName, pnlName,
            lblCountry, pnlCountry,
            lblDesc, _txtDescription,
            _btnCancel, _btnSave
        });

        Controls.Add(container);
    }

    private async Task LoadBrandAsync()
    {
        try
        {
            var brand = await _brandService.GetByIdAsync(_brandId!.Value);
            if (brand is not null)
            {
                _txtName.Text        = brand.Name;
                _txtCountry.Text     = brand.Country ?? string.Empty;
                _txtDescription.Text = brand.Description ?? string.Empty;
            }
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Failed to load brand: {ex.Message}");
        }
    }

    private async Task SaveAsync()
    {
        var name = _txtName.Text.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            UIHelper.ShowWarning("Brand name is required.");
            _txtName.Focus();
            return;
        }

        var dto = new CreateBrandDto(name, string.IsNullOrWhiteSpace(_txtCountry.Text) ? null : _txtCountry.Text.Trim(), string.IsNullOrWhiteSpace(_txtDescription.Text) ? null : _txtDescription.Text.Trim());
        try
        {
            if (_brandId.HasValue)
            {
                await _brandService.UpdateAsync(_brandId.Value, dto);
                UIHelper.ShowSuccess($"Brand '{name}' updated successfully.");
            }
            else
            {
                await _brandService.CreateAsync(dto);
                UIHelper.ShowSuccess($"Brand '{name}' created successfully.");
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
