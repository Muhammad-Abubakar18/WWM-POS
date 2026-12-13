using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using POSBilling.Business.DTOs;
using POSBilling.Business.Interfaces;
using POSBilling.Desktop.Helpers;
using Microsoft.Extensions.DependencyInjection;

namespace POSBilling.Desktop.Forms.Measurements;

public sealed class MeasurementEditForm : Form
{
    private readonly IUnitOfMeasureService _unitService;
    private readonly int? _unitId;

    private TextBox _txtName = null!;
    private TextBox _txtSymbol = null!;
    private TextBox _txtDescription = null!;
    private Button _btnSave = null!;
    private Button _btnCancel = null!;

    public MeasurementEditForm(IServiceProvider serviceProvider, int? unitId = null)
    {
        _unitService = serviceProvider.GetRequiredService<IUnitOfMeasureService>();
        _unitId = unitId;

        InitializeComponent();
        if (_unitId.HasValue)
        {
            Load += async (_, __) => await LoadUnitAsync();
        }
    }

    private void InitializeComponent()
    {
        Text = _unitId.HasValue ? "HS fitness & sports — Edit Measurement Unit" : "HS fitness & sports — Add Measurement Unit";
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
            Text = _unitId.HasValue ? "✏ Edit Measurement Unit" : "＋ Add Measurement Unit",
            Font = AppTheme.FontTitle,
            ForeColor = AppTheme.TextPrimary,
            AutoSize = true,
            Location = new Point(28, 20)
        };

        var lblSubtitle = new Label
        {
            Text = "Configure units of measurement (Kg, Ft, Pcs, Meter, Grams, Box) for products & billing.",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            AutoSize = true,
            Location = new Point(28, 52)
        };

        // Form Fields
        int y = 90;

        var lblName = new Label { Text = "Measurement Name *", ForeColor = AppTheme.TextPrimary, Font = AppTheme.FontBodyBold, AutoSize = true, Location = new Point(28, y) };
        _txtName = new TextBox { Width = 468, Font = AppTheme.FontBody };
        var pnlName = AppTheme.WrapInputPanel(_txtName, "e.g. Kilogram, Foot, Pieces, Meter (required)");
        pnlName.Location = new Point(28, y + 22);
        pnlName.Width = 468;

        y += 74;
        var lblSymbol = new Label { Text = "Symbol / Abbreviation *", ForeColor = AppTheme.TextPrimary, Font = AppTheme.FontBodyBold, AutoSize = true, Location = new Point(28, y) };
        _txtSymbol = new TextBox { Width = 468, Font = AppTheme.FontBody };
        var pnlSymbol = AppTheme.WrapInputPanel(_txtSymbol, "e.g. Kg, Ft, Pcs, m, g, Box (displayed on invoices & forms)");
        pnlSymbol.Location = new Point(28, y + 22);
        pnlSymbol.Width = 468;

        y += 74;
        var lblDesc = new Label { Text = "Description / Application Notes", ForeColor = AppTheme.TextPrimary, Font = AppTheme.FontBodyBold, AutoSize = true, Location = new Point(28, y) };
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
            PlaceholderText = "Usage notes (e.g. For gym weights, cricket grips, bulk packages) (optional)"
        };
        _txtDescription.Location = new Point(28, y + 22);

        // Bottom Actions
        y += 115;
        _btnCancel = new Button { Text = "Cancel", Width = 110, Height = 42, Location = new Point(246, y) };
        AppTheme.StyleSecondaryButton(_btnCancel);
        _btnCancel.Click += (_, __) => DialogResult = DialogResult.Cancel;

        _btnSave = new Button { Text = _unitId.HasValue ? "Save Changes" : "Create Unit", Width = 140, Height = 42, Location = new Point(366, y) };
        AppTheme.StylePrimaryButton(_btnSave);
        _btnSave.Click += async (_, __) => await SaveAsync();

        container.Controls.AddRange(new Control[]
        {
            lblTitle, lblSubtitle,
            lblName, pnlName,
            lblSymbol, pnlSymbol,
            lblDesc, _txtDescription,
            _btnCancel, _btnSave
        });

        Controls.Add(container);
    }

    private async Task LoadUnitAsync()
    {
        try
        {
            var unit = await _unitService.GetByIdAsync(_unitId!.Value);
            if (unit is not null)
            {
                _txtName.Text        = unit.Name;
                _txtSymbol.Text      = unit.Symbol ?? string.Empty;
                _txtDescription.Text = unit.Description ?? string.Empty;
            }
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Failed to load measurement unit: {ex.Message}");
        }
    }

    private async Task SaveAsync()
    {
        var name = _txtName.Text.Trim();
        var symbol = _txtSymbol.Text.Trim();

        if (string.IsNullOrWhiteSpace(name))
        {
            UIHelper.ShowWarning("Measurement unit name is required.");
            _txtName.Focus();
            return;
        }

        if (string.IsNullOrWhiteSpace(symbol))
        {
            UIHelper.ShowWarning("Symbol / abbreviation is required (e.g. Kg, Ft, Pcs).");
            _txtSymbol.Focus();
            return;
        }

        var dto = new CreateUnitOfMeasureDto(
            name,
            symbol,
            string.IsNullOrWhiteSpace(_txtDescription.Text) ? null : _txtDescription.Text.Trim()
        );

        try
        {
            if (_unitId.HasValue)
            {
                await _unitService.UpdateAsync(_unitId.Value, dto);
                UIHelper.ShowSuccess($"Measurement unit '{name}' ({symbol}) updated successfully.");
            }
            else
            {
                await _unitService.CreateAsync(dto);
                UIHelper.ShowSuccess($"Measurement unit '{name}' ({symbol}) created successfully.");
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
