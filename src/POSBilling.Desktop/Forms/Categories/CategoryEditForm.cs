using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using POSBilling.Business.DTOs;
using POSBilling.Business.Interfaces;
using POSBilling.Desktop.Helpers;
using Microsoft.Extensions.DependencyInjection;

namespace POSBilling.Desktop.Forms.Categories;

public sealed class CategoryEditForm : Form
{
    private readonly ICategoryService _categoryService;
    private readonly int? _categoryId;

    private TextBox _txtName = null!;
    private TextBox _txtDescription = null!;
    private Button _btnSave = null!;
    private Button _btnCancel = null!;

    public CategoryEditForm(IServiceProvider serviceProvider, int? categoryId = null)
    {
        _categoryService = serviceProvider.GetRequiredService<ICategoryService>();
        _categoryId = categoryId;

        InitializeComponent();
        if (_categoryId.HasValue)
        {
            Load += async (_, __) => await LoadDataAsync();
        }
    }

    private void InitializeComponent()
    {
        Text = _categoryId.HasValue ? "HS fitness & sports — Edit Category" : "HS fitness & sports — Add Category";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        Size = new Size(540, 460);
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
            Text = _categoryId.HasValue ? "✏ Edit Category" : "＋ Add New Category",
            Font = AppTheme.FontTitle,
            ForeColor = AppTheme.TextPrimary,
            AutoSize = true,
            Location = new Point(28, 20)
        };

        var lblSubtitle = new Label
        {
            Text = "Categories organize equipment, sportswear, and footwear on POS billing screens.",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            AutoSize = true,
            Location = new Point(28, 52)
        };

        // Form Fields
        int y = 90;

        var lblName = new Label { Text = "Category Name *", ForeColor = AppTheme.TextPrimary, Font = AppTheme.FontBodyBold, AutoSize = true, Location = new Point(28, y) };
        _txtName = new TextBox { Width = 468, Font = AppTheme.FontBody };
        var pnlName = AppTheme.WrapInputPanel(_txtName, "e.g. Cricket Equipment, Footwear (required)");
        pnlName.Location = new Point(28, y + 22);
        pnlName.Width = 468;

        y += 74;
        var lblDesc = new Label { Text = "Description", ForeColor = AppTheme.TextPrimary, Font = AppTheme.FontBodyBold, AutoSize = true, Location = new Point(28, y) };
        _txtDescription = new TextBox
        {
            Width = 468,
            Height = 80,
            Font = AppTheme.FontBody,
            Multiline = true,
            ScrollBars = ScrollBars.Vertical,
            BackColor = AppTheme.BackgroundInput,
            ForeColor = AppTheme.TextPrimary,
            BorderStyle = BorderStyle.FixedSingle,
            PlaceholderText = "Short description or notes about this category (optional)"
        };
        _txtDescription.Location = new Point(28, y + 22);

        // Bottom Actions
        y += 130;
        _btnCancel = new Button { Text = "Cancel", Width = 110, Height = 42, Location = new Point(246, y) };
        AppTheme.StyleSecondaryButton(_btnCancel);
        _btnCancel.Click += (_, __) => DialogResult = DialogResult.Cancel;

        _btnSave = new Button { Text = _categoryId.HasValue ? "Save Changes" : "Create Category", Width = 140, Height = 42, Location = new Point(366, y) };
        AppTheme.StylePrimaryButton(_btnSave);
        _btnSave.Click += async (_, __) => await SaveAsync();

        container.Controls.AddRange(new Control[]
        {
            lblTitle, lblSubtitle,
            lblName, pnlName,
            lblDesc, _txtDescription,
            _btnCancel, _btnSave
        });

        Controls.Add(container);
    }

    private async Task LoadDataAsync()
    {
        try
        {
            var cat = await _categoryService.GetByIdAsync(_categoryId!.Value);
            if (cat is not null)
            {
                _txtName.Text = cat.Name;
                _txtDescription.Text = cat.Description ?? string.Empty;
            }
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Failed to load category: {ex.Message}");
        }
    }

    private async Task SaveAsync()
    {
        var name = _txtName.Text.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            UIHelper.ShowWarning("Category name is required.");
            _txtName.Focus();
            return;
        }

        var dto = new CreateCategoryDto(name, string.IsNullOrWhiteSpace(_txtDescription.Text) ? null : _txtDescription.Text.Trim());

        try
        {
            if (_categoryId.HasValue)
            {
                await _categoryService.UpdateAsync(_categoryId.Value, dto);
                UIHelper.ShowSuccess($"Category '{name}' updated successfully.");
            }
            else
            {
                await _categoryService.CreateAsync(dto);
                UIHelper.ShowSuccess($"Category '{name}' created successfully.");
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
