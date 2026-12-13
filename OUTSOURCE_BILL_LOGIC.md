# 🤝 Outsource Bills & Arranged Products — Complete System Logic

---

## 1. Executive Overview

### What is an "Outsource / Arranged Product"?
In retail sports and fitness businesses, customers frequently request specialized, out-of-stock, or custom items that the store does not keep in regular inventory. Instead of turning the customer away, shopkeepers arrange the product immediately from a neighboring shop or partner supplier, hand it to the customer, and bill them directly through the POS terminal.

### The Business Challenge
- **No Store Stock**: These products cannot deduct regular store inventory because they do not exist in the store's warehouse.
- **Delayed Cost Settlement**: At the time of customer billing, the exact wholesale purchase price paid to the neighboring shopkeeper may not be finalized or paid immediately.
- **Profit Tracking**: The store owner needs to know exact customer revenue, wholesale cost paid to neighbor shops, and clean net profit once the neighbor shop bill is settled.

### The Solution in POS-Billing
POS-Billing provides a complete end-to-end workflow:
1. **Instant Billing (`Billing Terminal`)**: Cashiers click `🤝 + Outsource Item`, enter the item name and customer selling price, and generate the customer receipt in seconds.
2. **Dedicated Tracking Tab (`🤝 Outsource Bills` in Sidebar)**: Owners and managers track all pending neighbor bills, enter purchase costs whenever settled, and monitor live revenue, costs, and profit margins.

---

## 2. Complete Workflow Diagram

```mermaid
flowchart TD
    A[Customer requests item not in stock] --> B[Cashier clicks '🤝 + Outsource Item' in Billing Terminal]
    B --> C[AddOutsourceItemDialog opens]
    C --> D[Enter Item Name, Qty, Selling Price\nOptional: Neighbor Shop Name, Base Cost]
    D --> E[Item added to Cart with IsOutsourced = true]
    E --> F[Cashier Completes Order]
    
    F --> G{Was Base Cost Entered?}
    G -- No / Zero Cost --> H[Sale saved with HasPendingOutsourceCost = true\nIsCostSettled = false]
    G -- Yes (> 0) --> I[Sale saved with HasPendingOutsourceCost = false\nIsCostSettled = true]
    
    H --> J[Item appears in '🤝 Outsource Bills' -> '⏳ Pending Base Cost']
    I --> K[Item appears in '🤝 Outsource Bills' -> '✓ Settled Bills']
    
    J --> L[Shopkeeper settles payment with Neighbor Shop]
    L --> M[Manager clicks 'Settle Cost' in Outsource Bills Tab]
    M --> N[Enter final Base Cost & Supplier Name]
    N --> O[SaleItem updated: UnitCost, TotalCost, IsCostSettled = true]
    O --> P[Sale updated: HasPendingOutsourceCost re-evaluated]
    P --> K
    K --> Q[Clean Net Profit & Margin automatically calculated in Reports]
```

---

## 3. Database Architecture & Models

### `Sale` Entity (`POSBilling.Data.Models.Sale`)
| Field | Type | Description |
| :--- | :--- | :--- |
| `IsOutsourced` | `bool` | `true` if this sale invoice contains at least one outsourced item. |
| `HasPendingOutsourceCost` | `bool` | `true` if any outsourced item in this sale is still awaiting base cost settlement (`IsCostSettled == false`). |

### `SaleItem` Entity (`POSBilling.Data.Models.SaleItem`)
| Field | Type | Description |
| :--- | :--- | :--- |
| `ProductId` | `int?` | `null` for outsourced items (or points to dummy/placeholder if linked). |
| `IsOutsourced` | `bool` | Flag designating the line item as arranged from a third-party shop. |
| `OutsourceItemName` | `string?` | Custom description or product name of the outsourced item. |
| `OutsourceSupplier` | `string?` | Name of the neighboring shop or supplier where item was arranged. |
| `IsCostSettled` | `bool` | `true` when base wholesale cost has been confirmed and settled. |
| `UnitCost` | `decimal` | Cost paid per unit to the neighbor shop. |
| `TotalCost` | `decimal` | Total wholesale cost (`UnitCost * Quantity`). |
| `UnitPrice` | `decimal` | Customer selling price per unit. |
| `TotalPrice` | `decimal` | Total customer selling price (`UnitPrice * Quantity - Discount`). |

---

## 4. Part 1: Billing Terminal Logic (`BillingForm.cs`)

### 4.1. The "🤝 + Outsource Item" Button
Located in the product search and action bar of the Billing Terminal (`BillingForm.cs`):
```csharp
_btnAddOutsource = new Button
{
    Text = "🤝 + Outsource Item",
    Height = 36,
    Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
    Cursor = Cursors.Hand
};
AppTheme.StyleCustomColorButton(_btnAddOutsource, Color.FromArgb(13, 148, 136)); // Modern Teal Theme
_btnAddOutsource.Click += (s, e) => OpenAddOutsourceItemDialog();
```

### 4.2. Modal Dialog (`AddOutsourceItemDialog.cs`)
When clicked, a dedicated dialog pops up with the following inputs:
- **Item Name / Description** *(Required)*: e.g. `"Yonex Astrox 88D Pro"`.
- **Quantity** *(Required)*: Numeric spinner (defaults to `1`).
- **Customer Selling Price (PKR)** *(Required)*: Price charged to the customer.
- **Neighbor / Source Shop Name** *(Optional)*: e.g. `"Khan Sports G-9"`.
- **Base Cost Paid to Neighbor (PKR)** *(Optional)*: Wholesale purchase cost (can be left blank or `0` if not yet settled).
- **Live Profit Preview**: Dynamically displays estimated profit and margin as the cashier types prices.

### 4.3. Adding to Cart (`CartItem`)
When submitted, an item is appended to the active cart with:
```csharp
_cart.Add(new CartItem
{
    ProductId = 0,
    ProductVariantId = null,
    ProductName = $"{result.ItemName} (Outsourced)",
    Quantity = result.Quantity,
    BasePrice = result.SellingPrice,
    UnitPrice = result.SellingPrice,
    IsOutsourced = true,
    OutsourceItemName = result.ItemName,
    OutsourceSupplier = result.SupplierName,
    UnitCost = result.UnitCost,
    IsCostSettled = result.IsCostSettled
});
```

### 4.4. Order Completion & Inventory Bypass
When the cashier completes the sale in `SaleService.CreateSaleAsync`:
1. **Inventory Deduction Bypass**:
   ```csharp
   if (item.IsOutsourced)
   {
       // Outsourced items skip warehouse stock checks and stock deduction
       unitCost = item.UnitCost;
       totalItemCost = unitCost * item.Quantity;
   }
   ```
2. **Sale Flags Calculation**:
   ```csharp
   bool isOutsourcedSale = dto.Items.Any(i => i.IsOutsourced);
   bool hasPendingCost = dto.Items.Any(i => i.IsOutsourced && !i.IsCostSettled);

   sale.IsOutsourced = isOutsourcedSale;
   sale.HasPendingOutsourceCost = hasPendingCost;
   ```

---

## 5. Part 2: Sidebar "🤝 Outsource Bills" Tab (`OutsourceProductsForm.cs`)

### 5.1. Sidebar Navigation
Accessible via the sidebar navigation button in `MainForm.cs`:
```csharp
_btnOutsourceProducts = CreateSidebarButton("🤝  Outsource Bills");
_btnOutsourceProducts.Click += (s, e) => { SetActiveNavButton(_btnOutsourceProducts); OpenOutsourceProductsModule(); };
```
*Permission Control*: Managed via `SessionManager.CanAccessTab("OutsourceProducts")`.

---

### 5.2. Live KPI Statistics Cards
The top of the Outsource Bills form displays 4 analytical KPI metric cards with period-based filtering:

1. **⏳ Awaiting Base Cost**:
   - Total number of outsourced items that are still pending base cost confirmation (`IsCostSettled == false`).
   - Color: Warning Amber (`#F59E0B`).
2. **💰 Outsource Revenue**:
   - Total customer sales generated from outsourced items within the selected period.
   - Formula: `Σ (Item.TotalPrice)`
3. **💎 Clean Net Profit**:
   - Realized profit on settled bills.
   - Formula: `Σ (SettledItem.TotalPrice - SettledItem.TotalCost)`
4. **📈 Profit Margin**:
   - Percentage return on outsourced sales.
   - Formula: `(Clean Net Profit / Settled Revenue) * 100%`

---

### 5.3. Filtering System
1. **Quick Status Filter Buttons**:
   - `⏳ Pending Base Cost`: Shows only items requiring payment settlement with neighbors.
   - `✓ Settled Bills`: Shows all settled records with confirmed profit.
   - `All Records`: Displays the complete historical log.
2. **Date Period Dropdown**:
   - Options: `Today`, `Yesterday`, `Last 30 Days`, `This Month`, `Last Month`, `This Year`, `All Time`.
3. **Instant Search Box**:
   - Live debounced search across: Invoice Number, Item Name, Neighbor Shop / Supplier Name, and Customer Name.

---

### 5.4. Outsource Bills Data Table Columns
| Column Header | Field Source | Format / Style |
| :--- | :--- | :--- |
| **Invoice #** | `Sale.InvoiceNumber` | Bold primary text (Click to view full receipt) |
| **Date & Time** | `Sale.SaleDate` | `yyyy-MM-dd HH:mm` |
| **Outsourced Item** | `SaleItem.OutsourceItemName` | Item description with "Outsourced" tag |
| **Qty** | `SaleItem.Quantity` | Centered count |
| **Selling Price** | `SaleItem.TotalPrice` | Customer revenue (PKR) |
| **Neighbor Shop** | `SaleItem.OutsourceSupplier` | Supplier name or `"— Pending —"` |
| **Base Cost** | `SaleItem.TotalCost` | Settled cost or `"⏳ Not Set"` in Amber |
| **Net Profit** | `TotalPrice - TotalCost` | Green bold text (or `"—"` if pending) |
| **Status** | `SaleItem.IsCostSettled` | `⏳ Pending Cost` (Amber badge) / `✓ Settled` (Green badge) |
| **Action** | Action Buttons | `💳 Settle Cost` / `✏️ Edit Cost` |

---

### 5.5. Settle Cost Action & Modal Logic
When a manager clicks `💳 Settle Cost` on a row:
1. `SettleOutsourceCostDialog` opens, pre-filled with Item Name, Quantity, Customer Selling Price, and existing supplier.
2. Manager inputs:
   - **Neighbor / Supplier Shop**: Confirms neighbor shop identity.
   - **Settled Base Purchase Cost (PKR)**: Exact amount paid to neighbor.
3. Upon clicking **Save & Settle**:
   - Service method `_saleService.SettleOutsourceCostAsync(dto)` executes:
     - Updates `SaleItem.UnitCost = enteredCost / Quantity`.
     - Updates `SaleItem.TotalCost = enteredCost`.
     - Sets `SaleItem.IsCostSettled = true`.
     - Sets `SaleItem.OutsourceSupplier = enteredSupplier`.
     - Recalculates parent `Sale.HasPendingOutsourceCost`:
       - If all items in the sale are settled, `Sale.HasPendingOutsourceCost = false`.
   - Grid and KPI cards update instantly in real-time.

---

## 6. Part 3: Receipt Editing Integration (`EditSaleReceiptDialog.cs`)

When editing an existing receipt in Sales History:
1. Cashiers can click **`🤝 + Outsource Item`** to add an outsourced product to an existing invoice.
2. Existing outsourced items can be modified (changing quantity, selling price, or cost).
3. On save, `SaleService.UpdateSaleAsync` preserves cost settlement statuses and updates profit tracking.

---

## 7. Financial & Profit Reporting Integration

Outsource bills seamlessly integrate into the main Financial Reports (`POSBilling.Business.Services.ReportService`):
- **Gross Sales Revenue**: Includes customer selling prices of outsourced items.
- **Cost of Goods Sold (COGS)**: Includes settled neighbor purchase costs (`TotalCost`).
- **Unsettled Liability Tracking**: Unsettled outsource costs are flagged as pending liabilities so profit is never overstated before paying neighbor suppliers.

---

## 8. Summary Checklist of Key Files

| Layer | File Path | Primary Responsibility |
| :--- | :--- | :--- |
| **UI Dialog** | [`src/POSBilling.Desktop/Forms/Billing/AddOutsourceItemDialog.cs`](file:///c:/Users/QS/Downloads/Client%20Projects/POS-Sport/src/POSBilling.Desktop/Forms/Billing/AddOutsourceItemDialog.cs) | Pop-up modal to capture outsource item details in Billing. |
| **UI Tab** | [`src/POSBilling.Desktop/Forms/Sales/OutsourceProductsForm.cs`](file:///c:/Users/QS/Downloads/Client%20Projects/POS-Sport/src/POSBilling.Desktop/Forms/Sales/OutsourceProductsForm.cs) | Dedicated Outsource Bills management, KPIs, filters, and settlement. |
| **UI Terminal** | [`src/POSBilling.Desktop/Forms/Billing/BillingForm.cs`](file:///c:/Users/QS/Downloads/Client%20Projects/POS-Sport/src/POSBilling.Desktop/Forms/Billing/BillingForm.cs) | Outsource button placement and cart handling. |
| **Business Logic**| [`src/POSBilling.Business/Services/SaleService.cs`](file:///c:/Users/QS/Downloads/Client%20Projects/POS-Sport/src/POSBilling.Business/Services/SaleService.cs) | Inventory bypass, cost snapshotting, and settlement methods. |
| **Data Models** | [`src/POSBilling.Data/Models/Sale.cs`](file:///c:/Users/QS/Downloads/Client%20Projects/POS-Sport/src/POSBilling.Data/Models/Sale.cs) & [`SaleItem.cs`](file:///c:/Users/QS/Downloads/Client%20Projects/POS-Sport/src/POSBilling.Data/Models/SaleItem.cs) | Entity definitions with outsource metadata columns. |
| **DTOs** | [`src/POSBilling.Business/DTOs/SaleDto.cs`](file:///c:/Users/QS/Downloads/Client%20Projects/POS-Sport/src/POSBilling.Business/DTOs/SaleDto.cs) | `OutsourceBillDto`, `SettleOutsourceCostDto`, etc. |
