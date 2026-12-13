namespace POSBilling.Desktop.Forms.Purchases;

/// <summary>Placeholder for the Purchase Management form. Implement full UI in the next phase.</summary>
public partial class PurchaseListForm : Form
{
    private readonly IServiceProvider _serviceProvider;

    public PurchaseListForm(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
        InitializeComponent();
    }

    private void InitializeComponent()
    {
        this.Text = "HS fitness & sports — Purchase Management";
        this.Size = new Size(1000, 650);
        this.StartPosition = FormStartPosition.CenterScreen;

        var lblPlaceholder = new Label
        {
            Text = "Purchase Management � Full UI coming in Phase implementation.",
            Font = new Font("Segoe UI", 14),
            AutoSize = true,
            Location = new Point(50, 50)
        };
        this.Controls.Add(lblPlaceholder);
    }
}
