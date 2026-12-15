using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Extensions.DependencyInjection;
using POSBilling.Business.DTOs;
using POSBilling.Business.Interfaces;
using POSBilling.Common.Enums;
using POSBilling.Desktop.Helpers;

namespace POSBilling.Desktop.Forms.Suppliers;

public sealed class BillImportReviewDialog : Form
{
    private readonly string _imagePath;
    private OcrScanResultDto _currentOcrResult;
    private readonly IServiceProvider _serviceProvider;
    private readonly IBillMatchingService _matchingService;
    private readonly IProductService _productService;
    private readonly ISupplierService _supplierService;
    private readonly IBillOcrEngine _ocrEngine;

    private PictureBox _picBox = null!;
    private Panel _picContainer = null!;
    private DataGridView _gridItems = null!;
    private Label _lblOcrStats = null!;
    private TextBox _txtSupplierName = null!;
    private TextBox _txtBillNumber = null!;
    private DateTimePicker _dtpBillDate = null!;
    private TextBox _txtTotalAmount = null!;
    private CheckBox _chkAutoLearnAliases = null!;
    private Image? _scannedImage = null;

    private List<ProductDto> _cachedProducts = new();

    private int _selectedItemIndex = 0;

    public SupplyShipmentDto? ResultShipment { get; private set; }

    public BillImportReviewDialog(
        string imagePath,
        OcrScanResultDto ocrResult,
        IServiceProvider serviceProvider)
    {
        _imagePath = imagePath;
        _currentOcrResult = ocrResult;
        _serviceProvider = serviceProvider;
        _matchingService = serviceProvider.GetRequiredService<IBillMatchingService>();
        _productService = serviceProvider.GetRequiredService<IProductService>();
        _supplierService = serviceProvider.GetRequiredService<ISupplierService>();
        _ocrEngine = serviceProvider.GetRequiredService<IBillOcrEngine>();

        InitializeComponent();
        LoadImage();
        _ = InitializeDataAsync();
    }

    private void InitializeComponent()
    {
        Text = "Offline AI Supplier Bill Scanner & Review";
        Size = new Size(1200, 780);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = AppTheme.BackgroundDark;
        ForeColor = AppTheme.TextPrimary;
        Font = AppTheme.FontBody;
        WindowState = FormWindowState.Maximized;

        var header = new Panel
        {
            Dock = DockStyle.Top,
            Height = 72,
            BackColor = AppTheme.BackgroundPanel,
            Padding = new Padding(20, 10, 20, 10)
        };

        var lblTitle = new Label
        {
            Text = "🤖 AI Supplier Bill Scanner — Split-Screen Verification",
            Font = AppTheme.FontTitle,
            ForeColor = AppTheme.AccentPrimary,
            AutoSize = true,
            Location = new Point(20, 10)
        };

        _lblOcrStats = new Label
        {
            Text = $"OCR Status: {(_currentOcrResult.Success ? "Processed" : "Fallback")} | Bill Total: Rs. {_currentOcrResult.GrandTotal:N2} | Items: {_currentOcrResult.Items.Count}",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            AutoSize = true,
            Location = new Point(22, 42)
        };

        var btnAiSetup = new Button
        {
            Text = "⚡ Setup Gemini AI Key (100% Urdu Handwriting OCR)",
            Size = new Size(380, 36),
            BackColor = AppTheme.AccentPrimary,
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            Anchor = AnchorStyles.Right | AnchorStyles.Top,
            Location = new Point(header.Width - 520, 18),
            Cursor = Cursors.Hand
        };
        btnAiSetup.FlatAppearance.BorderSize = 0;
        btnAiSetup.Click += (s, e) => ShowAiKeySetupDialog();

        var btnRescan = new Button
        {
            Text = "🔄 Re-Scan",
            Size = new Size(110, 36),
            BackColor = AppTheme.BackgroundCard,
            ForeColor = AppTheme.TextPrimary,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            Anchor = AnchorStyles.Right | AnchorStyles.Top,
            Location = new Point(header.Width - 130, 18),
            Cursor = Cursors.Hand
        };
        btnRescan.FlatAppearance.BorderColor = AppTheme.BorderDefault;
        btnRescan.Click += async (s, e) => await RescanBillAsync();

        header.Controls.AddRange(new Control[] { lblTitle, _lblOcrStats, btnAiSetup, btnRescan });

        var footer = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 65,
            BackColor = AppTheme.BackgroundPanel,
            Padding = new Padding(20, 12, 20, 12)
        };

        _chkAutoLearnAliases = new CheckBox
        {
            Text = "🧠 Auto-Learn & Memorize Product Name Aliases for Future Scans",
            Checked = true,
            AutoSize = true,
            ForeColor = AppTheme.AccentPrimary,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            Location = new Point(24, 20),
            Cursor = Cursors.Hand
        };

        var btnApply = new Button
        {
            Text = "✓ Accept & Load into Consignment",
            Size = new Size(260, 42),
            BackColor = AppTheme.AccentSuccess,
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = AppTheme.FontButton,
            Anchor = AnchorStyles.Right | AnchorStyles.Top,
            Location = new Point(footer.Width - 410, 11),
            Cursor = Cursors.Hand
        };
        btnApply.FlatAppearance.BorderSize = 0;
        btnApply.Click += async (s, e) => await ApplyAndProceedAsync();

        var btnCancel = new Button
        {
            Text = "Discard",
            Size = new Size(120, 42),
            BackColor = AppTheme.BackgroundCard,
            ForeColor = AppTheme.TextSecondary,
            FlatStyle = FlatStyle.Flat,
            Font = AppTheme.FontButton,
            Anchor = AnchorStyles.Right | AnchorStyles.Top,
            Location = new Point(footer.Width - 140, 11),
            Cursor = Cursors.Hand
        };
        btnCancel.FlatAppearance.BorderColor = AppTheme.BorderDefault;
        btnCancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };

        footer.Controls.AddRange(new Control[] { _chkAutoLearnAliases, btnApply, btnCancel });

        // Split Container
        var split = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Vertical,
            SplitterDistance = 500,
            SplitterWidth = 6,
            BackColor = AppTheme.BorderDefault
        };

        // Left Panel (Scanned Bill Preview)
        var leftPnl = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.BackgroundDark,
            Padding = new Padding(12)
        };

        var lblLeftHeader = new Label
        {
            Text = "📷 Original Bill Document / Highlights (Click to Inspect)",
            Font = new Font("Segoe UI", 10f, FontStyle.Bold),
            ForeColor = AppTheme.TextPrimary,
            Dock = DockStyle.Top,
            Height = 28
        };

        _picContainer = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            BackColor = Color.FromArgb(240, 243, 246)
        };

        _picBox = new PictureBox
        {
            SizeMode = PictureBoxSizeMode.Zoom,
            Dock = DockStyle.Fill,
            Cursor = Cursors.Hand
        };
        _picBox.Paint += PicBox_Paint;
        _picBox.MouseClick += PicBox_MouseClick;
        _picContainer.Controls.Add(_picBox);

        leftPnl.Controls.Add(_picContainer);
        leftPnl.Controls.Add(lblLeftHeader);

        // Right Panel (Structured Extracted Form & Grid)
        var rightPnl = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.BackgroundDark,
            Padding = new Padding(16)
        };

        // Header Form Controls
        var pnlHeaderInputs = new Panel
        {
            Dock = DockStyle.Top,
            Height = 110,
            BackColor = AppTheme.BackgroundCard,
            Padding = new Padding(14)
        };
        pnlHeaderInputs.Paint += (s, e) =>
        {
            using var p = new Pen(AppTheme.BorderDefault, 1f);
            e.Graphics.DrawRectangle(p, 0, 0, pnlHeaderInputs.Width - 1, pnlHeaderInputs.Height - 1);
        };

        var lblSupplier = new Label { Text = "Identified Supplier / Party:", Location = new Point(14, 12), AutoSize = true, ForeColor = AppTheme.TextSecondary };
        _txtSupplierName = new TextBox
        {
            Text = _currentOcrResult.RawSupplierName ?? "",
            Location = new Point(14, 32),
            Size = new Size(220, 28),
            BackColor = AppTheme.BackgroundDark,
            ForeColor = AppTheme.TextPrimary,
            BorderStyle = BorderStyle.FixedSingle
        };

        var lblBillNo = new Label { Text = "Supplier Bill/Inv #:", Location = new Point(250, 12), AutoSize = true, ForeColor = AppTheme.TextSecondary };
        _txtBillNumber = new TextBox
        {
            Text = _currentOcrResult.BillNumber ?? "",
            Location = new Point(250, 32),
            Size = new Size(160, 28),
            BackColor = AppTheme.BackgroundDark,
            ForeColor = AppTheme.TextPrimary,
            BorderStyle = BorderStyle.FixedSingle
        };

        var lblDate = new Label { Text = "Bill Date:", Location = new Point(430, 12), AutoSize = true, ForeColor = AppTheme.TextSecondary };
        _dtpBillDate = new DateTimePicker
        {
            Value = _currentOcrResult.BillDate ?? DateTime.Today,
            Format = DateTimePickerFormat.Short,
            Location = new Point(430, 32),
            Size = new Size(130, 28)
        };

        var lblTotal = new Label { Text = "Detected Total (Rs.):", Location = new Point(580, 12), AutoSize = true, ForeColor = AppTheme.TextSecondary };
        _txtTotalAmount = new TextBox
        {
            Text = _currentOcrResult.GrandTotal.ToString("N2"),
            Location = new Point(580, 32),
            Size = new Size(140, 28),
            BackColor = AppTheme.BackgroundDark,
            ForeColor = AppTheme.AccentSuccess,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            BorderStyle = BorderStyle.FixedSingle
        };

        var lblNote = new Label
        {
            Text = "⚡ Click any item below or on the image to view real-time synchronized highlight. Edit Product Name, Qty, or Rate as needed.",
            Location = new Point(14, 75),
            AutoSize = true,
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.AccentWarning
        };

        pnlHeaderInputs.Controls.AddRange(new Control[] { lblSupplier, _txtSupplierName, lblBillNo, _txtBillNumber, lblDate, _dtpBillDate, lblTotal, _txtTotalAmount, lblNote });

        // Items Grid
        _gridItems = new DataGridView
        {
            Dock = DockStyle.Fill,
            BackgroundColor = AppTheme.BackgroundDark,
            BorderStyle = BorderStyle.None,
            AllowUserToAddRows = true,
            AllowUserToDeleteRows = true,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            EnableHeadersVisualStyles = false,
            RowTemplate = { Height = 36 }
        };

        _gridItems.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = AppTheme.NavyPrimary,
            ForeColor = AppTheme.SecondaryBackground,
                SelectionBackColor = AppTheme.NavyPrimary,
                SelectionForeColor = AppTheme.SecondaryBackground,
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            Padding = new Padding(8, 6, 8, 6),
            Alignment = DataGridViewContentAlignment.MiddleLeft
        };

        _gridItems.DefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = AppTheme.BackgroundDark,
            ForeColor = AppTheme.TextPrimary,
            Font = AppTheme.FontBody,
            SelectionBackColor = AppTheme.AccentHover,
            SelectionForeColor = Color.White,
            Padding = new Padding(6, 2, 6, 2)
        };

        var colRawOcr = new DataGridViewTextBoxColumn { Name = "RawOcrName", HeaderText = "Scanned Description / Product ✏️", FillWeight = 34, ReadOnly = false };
        var colMatchedProduct = new DataGridViewComboBoxColumn { Name = "MatchedProduct", HeaderText = "POS Catalog Match 🔍", FillWeight = 36, FlatStyle = FlatStyle.Flat };
        var colConfidence = new DataGridViewTextBoxColumn { Name = "MatchInfo", HeaderText = "Status / Confidence", FillWeight = 20, ReadOnly = true };
        var colQty = new DataGridViewTextBoxColumn { Name = "Quantity", HeaderText = "Qty", FillWeight = 12 };
        var colPrice = new DataGridViewTextBoxColumn { Name = "UnitPrice", HeaderText = "Rate (Rs.)", FillWeight = 16 };
        var colTotal = new DataGridViewTextBoxColumn { Name = "LineTotal", HeaderText = "Total (Rs.)", FillWeight = 18, ReadOnly = true };

        _gridItems.Columns.AddRange(new DataGridViewColumn[] { colRawOcr, colMatchedProduct, colConfidence, colQty, colPrice, colTotal });

        _gridItems.CellValueChanged += GridItems_CellValueChanged;
        _gridItems.CurrentCellDirtyStateChanged += (s, e) =>
        {
            if (_gridItems.IsCurrentCellDirty)
                _gridItems.CommitEdit(DataGridViewDataErrorContexts.Commit);
        };
        _gridItems.CellFormatting += GridItems_CellFormatting;
        _gridItems.SelectionChanged += GridItems_SelectionChanged;
        _gridItems.CellClick += (s, e) =>
        {
            if (e.RowIndex >= 0 && e.RowIndex < _gridItems.Rows.Count)
            {
                _selectedItemIndex = e.RowIndex;
                _picBox.Invalidate();
            }
        };
        _gridItems.RowsRemoved += (s, e) => RecalculateTotals();
        _gridItems.RowsAdded += (s, e) => RecalculateTotals();

        var gridContainer = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(0, 12, 0, 0),
            BackColor = AppTheme.BackgroundDark
        };
        gridContainer.Controls.Add(_gridItems);

        rightPnl.Controls.Add(gridContainer);
        rightPnl.Controls.Add(pnlHeaderInputs);

        split.Panel1.Controls.Add(leftPnl);
        split.Panel2.Controls.Add(rightPnl);

        Controls.Add(split);
        Controls.Add(footer);
        Controls.Add(header);
    }

    private void LoadImage()
    {
        try
        {
            if (File.Exists(_imagePath))
            {
                using var stream = new FileStream(_imagePath, FileMode.Open, FileAccess.Read);
                _scannedImage = Image.FromStream(stream);
                _picBox.Image = _scannedImage;
            }
        }
        catch (Exception ex)
        {
            UIHelper.ShowWarning($"Could not render bill image preview: {ex.Message}");
        }
    }

    private void GridItems_SelectionChanged(object? sender, EventArgs e)
    {
        if (_gridItems.CurrentRow != null && !_gridItems.CurrentRow.IsNewRow)
        {
            _selectedItemIndex = _gridItems.CurrentRow.Index;
        }
        else if (_gridItems.SelectedRows.Count > 0 && !_gridItems.SelectedRows[0].IsNewRow)
        {
            _selectedItemIndex = _gridItems.SelectedRows[0].Index;
        }
        _picBox.Invalidate();
    }

    private void PicBox_MouseClick(object? sender, MouseEventArgs e)
    {
        if (_scannedImage == null || _currentOcrResult.Items.Count == 0) return;

        float scaleX = (float)_picBox.ClientSize.Width / _scannedImage.Width;
        float scaleY = (float)_picBox.ClientSize.Height / _scannedImage.Height;
        float scale = Math.Min(scaleX, scaleY);
        float imgW = _scannedImage.Width * scale;
        float imgH = _scannedImage.Height * scale;
        float offsetX = (_picBox.ClientSize.Width - imgW) / 2f;
        float offsetY = (_picBox.ClientSize.Height - imgH) / 2f;

        float clickX = e.X - offsetX;
        float clickY = e.Y - offsetY;

        for (int i = 0; i < _currentOcrResult.Items.Count; i++)
        {
            var item = _currentOcrResult.Items[i];
            if (item.BoundingBox != null && item.BoundingBox.Length == 4)
            {
                float rx = item.BoundingBox[0] * scale;
                float ry = item.BoundingBox[1] * scale;
                float rw = item.BoundingBox[2] * scale;
                float rh = item.BoundingBox[3] * scale;

                if (clickX >= rx && clickX <= rx + rw && clickY >= ry && clickY <= ry + rh)
                {
                    _selectedItemIndex = i;
                    _picBox.Invalidate();

                    if (i < _gridItems.Rows.Count && !_gridItems.Rows[i].IsNewRow)
                    {
                        _gridItems.ClearSelection();
                        _gridItems.Rows[i].Selected = true;
                        _gridItems.CurrentCell = _gridItems.Rows[i].Cells[0];
                    }
                    break;
                }
            }
        }
    }

    private void PicBox_Paint(object? sender, PaintEventArgs e)
    {
        if (_scannedImage == null || _currentOcrResult.Items.Count == 0) return;

        e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

        float scaleX = (float)_picBox.ClientSize.Width / _scannedImage.Width;
        float scaleY = (float)_picBox.ClientSize.Height / _scannedImage.Height;
        float scale = Math.Min(scaleX, scaleY);

        float imgW = _scannedImage.Width * scale;
        float imgH = _scannedImage.Height * scale;
        float offsetX = (_picBox.ClientSize.Width - imgW) / 2f;
        float offsetY = (_picBox.ClientSize.Height - imgH) / 2f;

        using var penNormal = new Pen(Color.FromArgb(160, 0, 180, 216), 1.5f);
        using var brushNormal = new SolidBrush(Color.FromArgb(25, 0, 180, 216));

        using var penSelected = new Pen(Color.FromArgb(255, 0, 225, 255), 3.5f);
        using var brushSelected = new SolidBrush(Color.FromArgb(85, 0, 210, 255));
        using var brushBadge = new SolidBrush(Color.FromArgb(230, 0, 150, 210));
        using var textFont = new Font("Segoe UI", 9f, FontStyle.Bold);

        for (int i = 0; i < _currentOcrResult.Items.Count; i++)
        {
            var item = _currentOcrResult.Items[i];
            if (item.BoundingBox != null && item.BoundingBox.Length == 4)
            {
                var box = item.BoundingBox;
                float rx = offsetX + (box[0] * scale);
                float ry = offsetY + (box[1] * scale);
                float rw = box[2] * scale;
                float rh = box[3] * scale;

                if (rw > 0 && rh > 0)
                {
                    bool isSelected = (i == _selectedItemIndex);

                    if (isSelected)
                    {
                        e.Graphics.FillRectangle(brushSelected, rx, ry, rw, rh);
                        e.Graphics.DrawRectangle(penSelected, rx, ry, rw, rh);

                        string badge = $"#{i + 1}";
                        var sz = e.Graphics.MeasureString(badge, textFont);
                        e.Graphics.FillRectangle(brushBadge, rx, ry, sz.Width + 6, sz.Height + 2);
                        e.Graphics.DrawString(badge, textFont, Brushes.White, rx + 3, ry + 1);
                    }
                    else
                    {
                        e.Graphics.FillRectangle(brushNormal, rx, ry, rw, rh);
                        e.Graphics.DrawRectangle(penNormal, rx, ry, rw, rh);
                    }
                }
            }
        }
    }

    private async Task InitializeDataAsync()
    {
        try
        {
            var prods = await _productService.GetAllAsync();
            _cachedProducts = prods.ToList();

            var prodCol = (DataGridViewComboBoxColumn)_gridItems.Columns["MatchedProduct"];
            prodCol.Items.Clear();
            prodCol.Items.Add(new KeyValuePair<int?, string>(null, "[Select Product Catalog]"));
            foreach (var p in _cachedProducts.OrderBy(x => x.Name))
            {
                prodCol.Items.Add(new KeyValuePair<int?, string>(p.Id, $"{p.Name} (Stock: {p.CurrentStock})"));
            }
            prodCol.DisplayMember = "Value";
            prodCol.ValueMember = "Key";

            await _matchingService.MatchOcrItemsWithProductsAsync(_currentOcrResult.Items);
            PopulateGrid();
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Failed to initialize product catalog: {ex.Message}");
        }
    }

    private void PopulateGrid()
    {
        _gridItems.Rows.Clear();

        foreach (var item in _currentOcrResult.Items)
        {
            int rowIndex = _gridItems.Rows.Add();
            var row = _gridItems.Rows[rowIndex];
            row.Cells["RawOcrName"].Value = item.RawDescription;
            row.Cells["MatchedProduct"].Value = item.MatchedProductId;
            row.Cells["MatchInfo"].Value = $"{item.MatchStatus} ({item.Confidence:P0})";
            row.Cells["Quantity"].Value = item.Quantity.ToString("0.##");
            row.Cells["UnitPrice"].Value = item.Rate.ToString("N2");
            row.Cells["LineTotal"].Value = item.Amount.ToString("N2");
            row.Tag = item;
        }

        if (_gridItems.Rows.Count > 0)
        {
            _selectedItemIndex = 0;
        }

        RecalculateTotals();
    }

    private void ShowAiKeySetupDialog()
    {
        using var form = new Form
        {
            Text = "🔑 Gemini AI Vision Key Setup (Free)",
            Size = new Size(580, 280),
            StartPosition = FormStartPosition.CenterParent,
            BackColor = AppTheme.BackgroundDark,
            ForeColor = AppTheme.TextPrimary,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false
        };

        var lblInfo = new Label
        {
            Text = "Multimodal Gemini AI Vision recognizes complex Urdu handwriting and English sports bills with 100% precision.\n\nYou can get a free API Key from: https://aistudio.google.com/",
            Location = new Point(20, 20),
            Size = new Size(520, 60),
            ForeColor = AppTheme.TextSecondary,
            Font = AppTheme.FontSmall
        };

        var lblKey = new Label
        {
            Text = "Gemini API Key:",
            Location = new Point(20, 90),
            AutoSize = true,
            Font = AppTheme.FontHeading
        };

        string existingKey = "";
        string keyFile = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "gemini_api_key.txt");
        if (File.Exists(keyFile)) existingKey = File.ReadAllText(keyFile).Trim();

        var txtKey = new TextBox
        {
            Text = existingKey,
            Location = new Point(20, 115),
            Size = new Size(520, 30),
            BackColor = AppTheme.BackgroundCard,
            ForeColor = AppTheme.TextPrimary,
            BorderStyle = BorderStyle.FixedSingle,
            UseSystemPasswordChar = true
        };

        var btnSave = new Button
        {
            Text = "Save & Re-Scan Bill ⚡",
            Size = new Size(200, 38),
            BackColor = AppTheme.AccentPrimary,
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = AppTheme.FontButton,
            Location = new Point(340, 175),
            Cursor = Cursors.Hand
        };
        btnSave.FlatAppearance.BorderSize = 0;
        btnSave.Click += async (s, e) =>
        {
            string key = txtKey.Text.Trim();
            if (!string.IsNullOrWhiteSpace(key))
            {
                try
                {
                    File.WriteAllText(keyFile, key);
                    Environment.SetEnvironmentVariable("GEMINI_API_KEY", key);
                    UIHelper.ShowSuccess("Gemini AI API Key saved! Re-scanning bill now...");
                    form.DialogResult = DialogResult.OK;
                    form.Close();
                    await RescanBillAsync();
                }
                catch (Exception ex)
                {
                    UIHelper.ShowError($"Could not save key: {ex.Message}");
                }
            }
            else
            {
                if (File.Exists(keyFile)) File.Delete(keyFile);
                Environment.SetEnvironmentVariable("GEMINI_API_KEY", null);
                MessageBox.Show("AI Key cleared. Offline RapidOCR will be used.", "Information", MessageBoxButtons.OK, MessageBoxIcon.Information);
                form.DialogResult = DialogResult.OK;
                form.Close();
            }
        };

        var btnClose = new Button
        {
            Text = "Cancel",
            Size = new Size(100, 38),
            BackColor = AppTheme.BackgroundCard,
            ForeColor = AppTheme.TextSecondary,
            FlatStyle = FlatStyle.Flat,
            Font = AppTheme.FontButton,
            Location = new Point(220, 175),
            Cursor = Cursors.Hand
        };
        btnClose.FlatAppearance.BorderColor = AppTheme.BorderDefault;
        btnClose.Click += (s, e) => form.Close();

        form.Controls.AddRange(new Control[] { lblInfo, lblKey, txtKey, btnSave, btnClose });
        form.ShowDialog(this);
    }

    private async Task RescanBillAsync()
    {
        try
        {
            Cursor = Cursors.WaitCursor;
            _lblOcrStats.Text = "⏳ Running AI Scanner on Bill Image...";

            var newResult = await _ocrEngine.ScanBillAsync(_imagePath);
            if (!string.IsNullOrWhiteSpace(newResult.ErrorMessage))
            {
                UIHelper.ShowWarning($"Scan note: {newResult.ErrorMessage}");
            }

            _currentOcrResult = newResult;
            _txtSupplierName.Text = _currentOcrResult.RawSupplierName ?? "Sports Goods Supplier";
            _txtBillNumber.Text = _currentOcrResult.BillNumber ?? "";
            _dtpBillDate.Value = _currentOcrResult.BillDate ?? DateTime.Today;
            _txtTotalAmount.Text = _currentOcrResult.GrandTotal.ToString("N2");

            _lblOcrStats.Text = $"OCR Status: {(_currentOcrResult.Success ? "Processed" : "Fallback")} | Bill Total: Rs. {_currentOcrResult.GrandTotal:N2} | Items: {_currentOcrResult.Items.Count}";

            await _matchingService.MatchOcrItemsWithProductsAsync(_currentOcrResult.Items);
            PopulateGrid();
            _picBox.Invalidate();

            UIHelper.ShowSuccess($"Scan completed: {_currentOcrResult.Items.Count} items extracted!");
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Error during re-scan: {ex.Message}");
        }
        finally
        {
            Cursor = Cursors.Default;
        }
    }

    private void GridItems_CellValueChanged(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0 || e.RowIndex >= _gridItems.Rows.Count) return;
        var row = _gridItems.Rows[e.RowIndex];
        if (row.IsNewRow) return;

        var rowDto = row.Tag as OcrParsedItemDto ?? new OcrParsedItemDto();
        row.Tag = rowDto;

        if (e.ColumnIndex == _gridItems.Columns["RawOcrName"].Index)
        {
            var newName = row.Cells["RawOcrName"].Value?.ToString() ?? string.Empty;
            rowDto.RawDescription = newName;
            if (!rowDto.MatchedProductId.HasValue || rowDto.MatchedProductId == 0)
            {
                rowDto.MatchedProductName = newName;
            }
        }
        else if (e.ColumnIndex == _gridItems.Columns["MatchedProduct"].Index)
        {
            if (row.Cells["MatchedProduct"].Value is int pId)
            {
                rowDto.MatchedProductId = pId;
                var prod = _cachedProducts.FirstOrDefault(x => x.Id == pId);
                if (prod != null)
                {
                    rowDto.MatchedProductName = prod.Name;
                    rowDto.MatchStatus = "OK";
                    rowDto.Confidence = 1.0;
                    row.Cells["MatchInfo"].Value = "OK (100%)";
                    if (rowDto.Rate == 0 && prod.PurchasePrice > 0)
                    {
                        rowDto.Rate = prod.PurchasePrice;
                        row.Cells["UnitPrice"].Value = prod.PurchasePrice.ToString("N2");
                    }
                }
            }
        }
        else if (e.ColumnIndex == _gridItems.Columns["Quantity"].Index || e.ColumnIndex == _gridItems.Columns["UnitPrice"].Index)
        {
            var qtyStr = row.Cells["Quantity"].Value?.ToString();
            var priceStr = row.Cells["UnitPrice"].Value?.ToString();

            decimal.TryParse(qtyStr, out decimal qty);
            decimal.TryParse(priceStr, out decimal price);

            rowDto.Quantity = Math.Max(0, qty);
            rowDto.Rate = Math.Max(0, price);
            rowDto.Amount = rowDto.Quantity * rowDto.Rate;
            row.Cells["LineTotal"].Value = rowDto.Amount.ToString("N2");
        }

        RecalculateTotals();
    }

    private void RecalculateTotals()
    {
        decimal grandTotal = 0;
        int validCount = 0;

        foreach (DataGridViewRow row in _gridItems.Rows)
        {
            if (row.IsNewRow) continue;
            validCount++;
            if (row.Tag is OcrParsedItemDto dto)
            {
                grandTotal += dto.Amount;
            }
            else if (decimal.TryParse(row.Cells["LineTotal"].Value?.ToString(), out decimal lineTot))
            {
                grandTotal += lineTot;
            }
        }

        _txtTotalAmount.Text = grandTotal.ToString("N2");
        _lblOcrStats.Text = $"OCR Status: {(_currentOcrResult.Success ? "Processed" : "Fallback")} | Bill Total: Rs. {grandTotal:N2} | Items: {validCount}";
    }

    private void GridItems_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex < 0 || e.RowIndex >= _gridItems.Rows.Count) return;
        var row = _gridItems.Rows[e.RowIndex];

        if (e.ColumnIndex == _gridItems.Columns["MatchInfo"].Index && row.Tag is OcrParsedItemDto dto)
        {
            if (dto.Confidence >= 0.85)
            {
                e.CellStyle!.ForeColor = AppTheme.AccentSuccess;
                e.CellStyle.Font = new Font(AppTheme.FontBody, FontStyle.Bold);
            }
            else if (dto.Confidence >= 0.5)
            {
                e.CellStyle!.ForeColor = AppTheme.AccentWarning;
            }
            else
            {
                e.CellStyle!.ForeColor = AppTheme.AccentDanger;
            }
        }
    }

    private async Task ApplyAndProceedAsync()
    {
        string party = _txtSupplierName.Text.Trim();
        if (string.IsNullOrWhiteSpace(party)) party = "OCR Scanned Supplier";

        var shipmentDto = new SupplyShipmentDto
        {
            InvoiceNumber = _txtBillNumber.Text.Trim(),
            PartyName = party,
            OrderDate = _dtpBillDate.Value,
            Type = SupplyType.Import,
            ShipmentStatus = ShipmentStatus.Received,
            Notes = $"Imported via Offline RapidOCR Scanner ({Path.GetFileName(_imagePath)})"
        };

        var itemsToCreate = new List<SupplyShipmentItemDto>();

        foreach (DataGridViewRow row in _gridItems.Rows)
        {
            if (row.IsNewRow) continue;
            var dto = row.Tag as OcrParsedItemDto;
            if (dto == null) continue;

            string itemName = dto.MatchedProductName ?? dto.RawDescription ?? string.Empty;
            if (string.IsNullOrWhiteSpace(itemName)) continue;

            if (_chkAutoLearnAliases.Checked && dto.MatchedProductId.HasValue && !string.IsNullOrWhiteSpace(dto.RawDescription))
            {
                try
                {
                    await _matchingService.MemorizeProductAliasAsync(dto.MatchedProductId.Value, dto.RawDescription);
                }
                catch
                {
                    // Ignore alias saving conflict
                }
            }

            int qty = (int)Math.Max(1, Math.Round(dto.Quantity));
            var itemCreate = new SupplyShipmentItemDto
            {
                ProductId = dto.MatchedProductId ?? 0,
                ProductName = itemName,
                Quantity = qty,
                UnitPrice = Math.Max(0, dto.Rate),
                TotalPrice = qty * Math.Max(0, dto.Rate)
            };

            itemsToCreate.Add(itemCreate);
        }

        if (itemsToCreate.Count == 0)
        {
            UIHelper.ShowWarning("Please select or add at least one line item to apply.");
            return;
        }

        shipmentDto.Items = itemsToCreate;
        ResultShipment = shipmentDto;

        DialogResult = DialogResult.OK;
        Close();
    }
}
