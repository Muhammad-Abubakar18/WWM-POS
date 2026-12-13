# Zahid Shah Sport & Fitness — POS & Billing System
## Complete Comprehensive System Feature Specification (`FEATURES.md`)

> **Application Name:** Zahid Shah Sport & Fitness — POS & Billing System  
> **Platform & Framework:** Windows Desktop (.NET 8.0 Windows Forms, C# 12)  
> **Architecture:** Clean Architecture (Data, Common, Business, Desktop, Tests)  
> **Database:** SQLite with Entity Framework Core 8, Self-healing Migrations & WAL Mode  
> **Deployment Model:** Standalone, Single-file Self-Contained Win-x64 (`publish/POSBilling.Desktop.exe`) + Inno Setup Automated Windows Installer (`Installer-Output/ZahidShah-Sport-Fitness-Setup.exe`)  
> **Primary Audience:** Retail managers, cashiers, inventory clerks, warehouse supervisors, accountants, and administrators.

---

## 📑 Table of Contents

1. [Executive Overview & Architectural Highlights](#1-executive-overview--architectural-highlights)
2. [Authentication, Security & Access Control](#2-authentication-security--access-control)
3. [Point of Sale (POS) & Billing Terminal](#3-point-of-sale-pos--billing-terminal)
4. [Pending Bills & Receivables Management](#4-pending-bills--receivables-management)
5. [Outsourced Products Management (External Sourcing)](#5-outsourced-products-management-external-sourcing)
6. [Sales History, Invoicing & Editing](#6-sales-history-invoicing--editing)
7. [Product & Catalog Management (Multi-Variant Engine)](#7-product--catalog-management-multi-variant-engine)
8. [Inventory & Stock Management](#8-inventory--stock-management)
9. [Suppliers, Shipments & OCR Smart Bill Scanner](#9-suppliers-shipments--ocr-smart-bill-scanner)
10. [Customer Management & Customer Ledger](#10-customer-management--customer-ledger)
11. [Salesmen Management & Commission Tracking](#11-salesmen-management--commission-tracking)
12. [Product Exchange & Return Processing](#12-product-exchange--return-processing)
13. [Expense Tracking & Profit Adjustments](#13-expense-tracking--profit-adjustments)
14. [Reporting, Analytics & PDF Export Engine](#14-reporting-analytics--pdf-export-engine)
15. [Settings, Hardware ESC/POS & Receipt Customization](#15-settings-hardware-escpos--receipt-customization)
16. [Database Backup, Restore & Storage Health](#16-database-backup-restore--storage-health)
17. [Packaging, Installer & Deployment Infrastructure](#17-packaging-installer--deployment-infrastructure)

---

## 1. Executive Overview & Architectural Highlights

The **Zahid Shah Sport & Fitness POS & Billing System** is an enterprise-grade retail POS and inventory management platform built specifically for sporting goods, fitness equipment, gym gear, sportswear, and outsourced sports manufacturing.

### Core Architectural Pillars
- **Zero-Dependency Portable Runtime:** Runs on 64-bit Windows (Windows 10/11/Server) without requiring pre-installed .NET runtimes, SQL Server, or external database engines.
- **ACID-Compliant Local Storage:** Embedded SQLite engine configured with Write-Ahead Logging (`WAL`), dynamic schema synchronization via `DbSeeder`, and automated transactional rollbacks.
- **Multi-Variant Matrix Engine:** Native support for multidimensional variants (Size, Color, Dimension, Weight, Brand, Sub-SKU) with customized pricing and real-time inventory deductions.
- **ESC/POS Hardware Integration:** Supports dual physical thermal printers (Cashier 58mm/80mm + Kitchen/Slip), automated ESC/POS paper cutting, and RJ11/RJ12 cash drawer kick pulses.
- **Hybrid AI/Local OCR Processing:** Built-in Bill Scanner powered by Tesseract and fuzzy token matching for importing supplier supply shipments directly from paper bills and photo receipts.

---

## 2. Authentication, Security & Access Control

### 2.1 Role-Based Access Control (RBAC)
- **Role Hierarchy:**
  - `Owner / Administrator`: Unrestricted access across all financial, inventory, security, settings, user configuration, and history deletion modules.
  - `Manager`: Access to operational inventory, purchasing, sales history, customer ledgers, and reporting.
  - `Cashier`: Streamlined billing terminal access, quick lookups, customer prompts, and pending bill settlements.
- **Granular Tab-Level Permissions (`AllowedTabs`):**
  - Owner can restrict or permit specific sidebar modules per user:
    `Dashboard`, `Billing`, `Sales`, `OutsourceProducts`, `PendingBills`, `PendingBillsHistory`, `Products`, `Categories`, `Brands`, `Measurements`, `Inventory`, `Customers`, `CustomerLedger`, `Salesmen`, `Suppliers`, `Exchange`, `Expenses`, `Reports`, `Users`, `Settings`.
- **Runtime Role Switching:**
  - Instant session elevation via `RoleSwitchDialog` allowing an administrator to authorize sensitive operations (discounts, cost inspection, invoice edits) without full re-login.

### 2.2 Security, Storage & Master Key Recovery
- **PBKDF2 Password Hashing:** User passwords and recovery answers are cryptographically salted and hashed using PBKDF2 (`Rfc2898DeriveBytes`) with 100,000 iterations and SHA-256.
- **Session Locking (Quick Lock Form):**
  - Instant screen lock (`LockForm`) preserving active cart contents and draft billing states while preventing unauthorized terminal use during cashier absence.
- **Multi-Factor Administrative Self-Service Recovery:**
  - 3 customizable security recovery questions (`AdminRecoveryQ1`, `AdminRecoveryQ2`, `AdminRecoveryQ3`).
  - Master Override Recovery Key (`AdminRecoveryMasterKeyHash`) enabling emergency administrative password reset if credentials are forgotten.

---

## 3. Point of Sale (POS) & Billing Terminal

### 3.1 Terminal Layout & High-Speed Cashier Ergonomics
- **Dual Mode Views:**
  - **Tile Catalog View:** Visual touch-friendly product tiles categorized by sports gear, equipment, and apparel, displaying thumbnail, price, and live stock indicator badges.
  - **Grid / List Mode:** High-density inventory table optimized for keyboard-only barcode scanner gun workflow.
- **Incremental Search Engine:**
  - Instant search across Product Name, Category, Brand, Barcode, SKU, and Variant titles.
  - Paginated tile rendering with `_tilePool` reuse to prevent memory overhead and UI lag on catalogs exceeding 10,000+ items.

### 3.2 Dynamic Cart Management
- **Barcode Scanner Integration:**
  - Rapid single-scan barcode detection directly adds products or increments quantities in the active cart with audio-visual feedback.
- **In-Grid Price & Quantity Inline Editing:**
  - Direct quantity modification via keypad or instant `+` / `−` / `✕` row buttons.
  - Price cell override: Allows typing custom prices while automatically protecting minimum base cost limits (unless item is outsourced).
- **Interactive Multi-Variant Selection (`VariantSelectionDialog`):**
  - Clicking variant products opens an intuitive size/color matrix dialog allowing multi-quantity selection across sizes (e.g., 2× Small, 3× Medium, 1× Large) with distinct variant pricing aggregated into a single cart entry.

### 3.3 Financial Calculations & Cart Adjustments
- **Real-Time Financial Formulas:**
  - $\text{SubTotal} = \sum (\text{Cart Item Total})$
  - $\text{Tax Amount} = \text{SubTotal} \times \left(\frac{\text{Tax Percent}}{100}\right)$
  - $\text{Grand Total} = \text{SubTotal} - \text{Discount} - \text{Return Credit} + \text{Tax Amount} + \mathbf{\text{Pending Amount}}$
- **4-Column Summary Adjustment Toolbar:**
  - `Disc (PKR)`: Instant monetary bill discount.
  - `Return (PKR)`: Instant exchange credit deduction.
  - `Tax (%)`: System default tax rate loaded from settings with live monetary recalculation.
  - `Pending (PKR)`: Manual prior outstanding balance addition for customers carrying unpaid accounts.
- **Change Due & Remaining Balances:**
  - Highlights `Change Due: PKR X` in vibrant emerald green when paid in full.
  - Highlights `Remaining: PKR X` in vivid crimson red when payment is partial or unpaid.

### 3.4 Multi-Channel Payment Modes
- **Cash:** Standard direct cash transactions with automatic change calculation.
- **Online / Card / Bank Transfer:**
  - Channel selector supporting: `📱 EasyPaisa`, `📱 JazzCash`, `🏦 Bank Transfer`, `💳 Card / POS Machine`, `🌐 Other Online`.
  - Transaction logs record channel tags for daily banking reconciliations.
- **Pay Later (Customer Credit / Udhaar):**
  - Direct integration into Accounts Receivable and Pending Bills module.
  - Prompts `CustomerInfoForm` capturing customer contact details and optional partial advance down payments.

---

## 4. Pending Bills & Receivables Management

### 4.1 Active Pending Bills Terminal (`PendingBillsForm`)
- **Real-Time Receivables Dashboard:**
  - Stat cards: **Pending Invoices Count** and **Total Outstanding Amount (₨)**.
  - Filterable by Invoice Number, Customer Name, Contact Phone, and Date Range.
- **Interactive Settlement Modal (`SettlePaymentDialog`):**
  - Enables single-click partial or full payment collection.
  - Supports settling via Cash, Bank, Card, or EasyPaisa/JazzCash.
  - Automatic invoice status transition from `Pending` to `Completed` when balance reaches zero.
  - Generates updated payment receipts noting previous payments and remaining due balance.

### 4.2 Pending Bills History & Audit Trail (`PendingBillsHistoryForm`)
- **Historical Settlement Ledger:**
  - Preserves record of all invoices that ever carried a pending balance, their full payment timeline, clearing cashier, and exact clearance timestamp.
- **Safe Dismissal & Archival:**
  - Allows store owners to dismiss cleared records from the active history view while preserving 100% of underlying transaction records in the financial ledger.

---

## 5. Outsourced Products Management (External Sourcing)

Designed for sports shops that arrange custom bats, imported gym machines, bespoke tournament uniforms, or third-party sports gear on demand.

### 5.1 On-the-Fly Outsource Cart Addition (`AddOutsourceItemDialog`)
- **No Catalog Pre-registration Required:**
  - Cashier can add arranged items directly to any sale with Item Name, Supplier Name, Selling Price, and Actual Unit Cost.
- **Settlement Status Tracking:**
  - Track whether supplier cost was paid immediately or remains unsettled (`IsCostSettled`).

### 5.2 Outsource Operations Terminal (`OutsourceProductsForm`)
- **Pending Supplier Payable Tracker:**
  - Filter all sales containing outsourced goods to see supplier debts, unpaid procurement costs, and earned gross profit margins.
- **Supplier Cost Settlement Modal (`SettleOutsourceCostDialog`):**
  - Allows paying the external supplier and marking the cost settled with confirmation timestamp and reference logs.

---

## 6. Sales History, Invoicing & Editing

### 6.1 Sales History Control Center (`SalesHistoryForm`)
- **Comprehensive Ledger DataGrid:**
  - Columns: Invoice #, Date/Time, Customer, Phone, Salesman, Order Type, Payment Method, SubTotal, Discount, Return, Tax, Grand Total, Paid, Pending, Profit, Status.
- **Multi-Token Fast Search & Filtering:**
  - Instant search across invoice numbers, customer names, phone numbers, and product lines.
  - Quick filters: `Today`, `Yesterday`, `Last 7 Days`, `This Month`, `Custom Range`, plus payment type and status filters.
- **Universal Clipboard Copying:**
  - Cashiers can right-click or press `Ctrl+C` to copy invoice numbers, customer phone numbers, or full row summaries instantly.

### 6.2 Invoice Inspector & Details (`SaleDetailsForm`)
- **Zero-Overlap Card Design:**
  - Customer information, order metadata, salesman credit, and cashier notes displayed in an elegant high-contrast layout.
  - Product lines table displaying product names, selected variants (Color/Size/Weight), outsourced badges, rate, discount, and line totals.
  - Financial summary breakdown: SubTotal, Discount, Return Credit, Tax, Prev. Pending, Grand Total, Paid Amount, and Pending Balance.
- **One-Click Actions:**
  - Direct receipt reprinting, customer WhatsApp bill sharing, and pending bill settlement launch.

### 6.3 Full Post-Sale Invoice Editing (`EditSaleReceiptDialog`)
- **Complete Receipt Rectification:**
  - Modify customer info, payment methods, order type, discounts, and tax rates on already-completed orders.
  - Add or remove items, change quantities, and adjust line prices.
  - Automatically reverses old inventory stock movements, applies new inventory deductions, updates financial profit figures, and tags invoice with an `[Edited on YYYY-MM-DD HH:mm]` audit trail.

---

## 7. Product & Catalog Management (Multi-Variant Engine)

### 7.1 Master Product Directory (`ProductListForm`)
- **Comprehensive Inventory Table:**
  - Displays SKU, Barcode, Product Name, Category, Brand, Unit of Measure, Purchase Price, Selling Price, Margin %, Current Stock, Minimum Stock Alert, and Status.
- **Export & Batch Operations:**
  - Export product directories to Excel/CSV with complete variant breakdowns.
  - Filter by category, brand, low stock warning, or zero stock alerts.

### 7.2 Product Editor (`ProductEditForm`)
- **Core Product Attributes:**
  - Product Name, Barcode (auto-generate or scan), Category, Brand, Measurement Unit (`Pcs`, `Pairs`, `Kg`, `Grams`, `Sets`, `Boxes`, `Dozens`, `Meters`).
  - Pricing: Purchase Cost, Markup %, Selling Price, Tax classification.
  - Inventory Controls: Current Stock, Minimum Stock Threshold (triggers dashboard warning).
  - Warranty tracking: Set warranty duration in days with automatic customer expiry computation.
- **Integrated Product Image Manager:**
  - Image cropping, auto-resizing, base64 thumbnail caching, and fast rendering.

### 7.3 Multi-Variant Matrix Engine (`BulkVariantMatrixDialog`)
- **Dynamic Variant Generator:**
  - Define custom variant attributes: Colors (e.g., Red, Blue, Matte Black) and Sizes/Weights (e.g., S, M, L, XL, 2kg, 5kg, 10kg, Size 5).
  - Bulk Matrix Generator automatically generates cross-product combinations with individual SKU codes, additional prices, and initial stock quantities.

---

## 8. Inventory & Stock Management

### 8.1 Stock Overview Terminal (`InventoryForm`)
- **Live Stock Valuations:**
  - Real-time aggregation of **Total Inventory Units**, **Total Valuation at Cost (₨)**, and **Total Expected Retail Value (₨)**.
- **Stock Alert Highlights:**
  - Color-coded rows: Red (Out of Stock), Orange (Below Minimum Threshold), Green (Healthy Stock).

### 8.2 Inventory Adjustments & Movement Tracking (`InventoryMovementForm`)
- **Stock Movement Log:**
  - Complete history of every inventory transaction: `StockIn`, `StockOut`, `Sale`, `Return`, `Exchange`, `Damage`, `Adjustment`, and `Supply Shipment`.
  - Captures Stock Before, Quantity Changed, Stock After, User ID, Date/Time, and Reference Notes.
- **Manual Stock Adjustments:**
  - Fast adjustment forms to increment or decrement stock due to physical warehouse audits, breakage, supplier returns, or shop shrinkage.

---

## 9. Suppliers, Shipments & OCR Smart Bill Scanner

### 9.1 Supplier Directory (`SupplierListForm` & `SupplierEditForm`)
- **Supplier Ledger & Balances:**
  - Track Company Name, Contact Person, Phone, Email, Address, Categories Supplied.
  - Tracks **Total Purchases (₨)**, **Total Paid Amount (₨)**, and **Outstanding Balance (₨)**.
  - Due Date Alerts: Configurable payment due alert reminders before supplier bills mature.

### 9.2 Supply Shipment Management (`SuppliesMainForm` & `SupplyShipmentEditDialog`)
- **Procurement & Shipment Inwarding:**
  - Log wholesale purchase shipments with Shipment Number, Supplier Invoice Number, Date, Shipping Costs, and Customs/Transport fees.
  - Add items with variant breakdowns (e.g. 50 pairs shoes across sizes 7 to 11 with custom purchase costs).
  - Automatic inventory replenishment upon shipment receipt.
- **Supplier Payment Voucher & Thermal Slips (`SupplyReceiptPrinter`):**
  - Print dedicated supplier receipt vouchers (80mm/58mm) for proof of delivery and payment confirmation.

### 9.3 OCR Smart Bill Scanner & Auto-Matcher (`LocalBillOcrEngine` & `BillImportReviewDialog`)
- **Local Neural OCR Extraction:**
  - Integrated with local Python/Tesseract OCR engine (`OCR/ocr_extractor.py`) requiring zero internet or third-party cloud API costs.
  - Cashiers/Store Managers can drop or scan paper supplier bills and invoices.
- **Fuzzy Token Matching (`BillMatchingService`):**
  - Parses text, quantities, unit prices, and line items from scanned bills.
  - Automatically matches bill text against existing catalog products using Levenshtein distance and tokenized similarity scoring.
  - Review dialog allows confirming quantities and costs before committing stock to the database.

---

## 10. Customer Management & Customer Ledger

### 10.1 Customer Profiles (`CustomerListForm` & `CustomerEditForm`)
- **Customer CRM:**
  - Name, Phone / WhatsApp, Email, Billing Address, NTN/CNIC, Loyalty Points, and Notes.
  - Customer lifetime statistics: Total Orders, Total Spent, and Current Outstanding Balance.

### 10.2 Professional Customer Ledger & Statement (`CustomerLedgerForm`)
- **Chronological Accounting Statement:**
  - Debit (Invoices, Debit Adjustments) vs. Credit (Cash/Bank Payments, Return Refunds).
  - Running balance calculation after every individual event.
  - Expandable nested line-item breakdown showing exact products, variants, quantities, and rates for every transaction on the statement.
- **Ledger PDF Statements (`CustomerLedgerExportDialog` & `ReportPdfService`):**
  - **Detailed Customer Statement PDF:** Formal A4 document with store branding, customer header, full transaction table, line-item itemization, and balance summary.
  - **Summary Statement PDF:** Compact transaction overview for fast WhatsApp or email distribution.

### 10.3 Direct WhatsApp Communication (`CustomerWhatsAppDialog` & `WhatsAppHelper`)
- **One-Click WhatsApp Messaging:**
  - Sends invoice summaries, balance reminders, and payment receipts directly to customer WhatsApp phone numbers via WhatsApp Web or desktop protocol (`whatsapp://send?phone=...`).

---

## 11. Salesmen Management & Commission Tracking

### 11.1 Sales Team Directory (`SalesmanListForm` & `SalesmanEditForm`)
- **Salesman Configuration:**
  - Salesman Name, Contact Phone, Commission Percentage (e.g., 2.5%), Monthly Target, and Active Status.
- **Billing Assignment:**
  - Cashiers select active salesman during checkout for accurate performance attribution.

### 11.2 Salesman Performance & Commission Audits
- **Target Tracking & Commission Calculations:**
  - Reports calculate total volume sold by each salesman, total gross revenue generated, and commission amount owed based on settled sales.

---

## 12. Product Exchange & Return Processing

### 12.1 Interactive Exchange Terminal (`ExchangeForm`)
- **Seamless Return & Replacement in One Form:**
  - Search original sale by Invoice Number or scan receipt barcode.
  - Select specific line items and quantities being returned.
  - Select new replacement products from catalog with live variant price comparison.
- **Difference Calculation & Settlement:**
  - If New Item > Returned Item: Calculates **Customer Difference Due (PKR)** and takes payment.
  - If New Item < Returned Item: Calculates **Store Refund Due (PKR)** and handles cash refund.
  - Automatic inventory adjustments: Returned goods returned to stock, newly exchanged goods deducted from stock.

---

## 13. Expense Tracking & Profit Adjustments

### 13.1 Shop Expense Register (`ExpenseListForm` & `ExpenseEditForm`)
- **Categorized Expense Logging:**
  - Categories: Utilities (Electricity/Water/Gas), Shop Rent, Staff Salaries, Tea & Refreshments, Equipment Maintenance, Marketing, Shipping/Courier, Miscellaneous.
  - Amount, Payment Date, Payment Method (Cash/Bank), Paid To, and Receipt Reference.

### 13.2 Net Profit Real-Time Calculation
- **Accurate Financial Formulas:**
  - $\text{Gross Profit} = \sum (\text{Selling Price} - \text{Unit Cost})$
  - $\text{Net Operating Profit} = \text{Gross Profit} - \sum (\text{Shop Expenses})$
- Real-time deduction ensures profit reports represent actual money made after operational expenses.

---

## 14. Reporting, Analytics & PDF Export Engine

### 14.1 Interactive Analytics Dashboard (`ReportsForm`)
- **Multi-Category Report Tabs:**
  1. **Sales Summary Report:** Daily, weekly, monthly gross sales, net revenue, discounts given, and tax collected.
  2. **Product Sales & Top Sellers:** Most profitable sports products, highest volume items, and slow-moving stock.
  3. **Profit & Loss Statement (P&L):** Revenue vs. Cost of Goods Sold (COGS) vs. Operating Expenses vs. Net Profit.
  4. **Customer Receivables Report:** Aging of pending bills and total market credit.
  5. **Supplier Payables Report:** Total wholesale liabilities and upcoming due shipments.
  6. **Inventory Valuation Report:** Total asset value across categories and warehouse branches.

### 14.2 PDF Generation Engine (`ReportPdfService`)
- **Vector-Rendered High-Resolution PDF Documents:**
  - Built using QuestPDF / SkiaSharp vector graphics.
  - Includes store logo, date ranges, tabular styling, alternating row shading, right-aligned monetary formatting, and developer credits.
- **Excel & CSV Raw Data Exports (`ReportExportDialog`):**
  - Export filtered data tables directly into CSV / Excel formats for external tax consultants and accountants.

---

## 15. Settings, Hardware ESC/POS & Receipt Customization

### 15.1 System & Hardware Settings Terminal (`SettingsForm`)
- **Store Identity:** Business Name, Address, Phone, WhatsApp, Currency Symbol (`PKR`, `$`, `AED`, `SAR`, `€`), Default Sales Tax %, and Business Logo upload with image preview.
- **Print Modes:**
  - `Mode 1 — Two Printers`: Primary Cashier Counter Printer + Secondary Kitchen/Warehouse Packing Slip Printer.
  - `Mode 2 — Single Printer Direct`: High-speed direct printing without print preview dialog.
  - `Mode 3 — Single Printer (Show Preview)`: Displays interactive print preview before physical output.

### 15.2 Real-Time Receipt Customization & Live Thermal Preview
- **WYSIWYG 1/3-Screen Live Thermal Preview:**
  - Real-time visual receipt simulator reflecting changes instantly as settings are adjusted.
- **Paper Roll & Typography Controls:**
  - Paper Width: `58mm` (narrow roll) and `80mm` (standard commercial roll).
  - Font Selection: Monospaced thermal fonts (`Courier New`, `Consolas`, `Lucida Console`).
  - Independent font size controls: Header Size, Body Size, Total Size, Footer Size.
  - Margin & Spacing controls: Left padding (0 to 16 px), Printable Width (Auto/Narrow/Wide), and Section Gap Spacing.
- **17 Configurable Visibility Checkboxes:**
  - Store Logo, Store Name, Address, Phone/WhatsApp, NTN/Tax Number, Header Greeting Note.
  - Invoice Number, Date & Time, Salesman Name, Customer Details, Payment Method.
  - Item Code, Item Discount, **Product Variant Details** (toggle showing/hiding variant strings), Subtotal & Tax Summary, Cash & Change Due.
  - Invoice Barcode, Return Policy Note, Thank You / Footer Note.
- **Hardware ESC/POS Automation:**
  - `AutoCutPaper`: Sends ESC/POS `GS V 0` cut command after receipt print.
  - `OpenCashDrawer`: Sends ESC/POS pulse `ESC p 0 25 250` to open cash drawer automatically.

---

## 16. Database Backup, Restore & Storage Health

### 16.1 Automated Background Scheduler (`AutoBackupScheduler`)
- **Zero-Disruption Scheduled Backups:**
  - Automatic backup taken daily at user-selected hour (e.g. 17:00 / 5:00 PM).
  - Option to trigger automatic database backup on application startup (`AutoBackupOnStartup`).
- **Retention & Auto-Purge:**
  - Retains backup archives for configurable days (1 to 365 days) and automatically purges old backups to prevent disk saturation.

### 16.2 Manual Backup, Restore & Storage Health (`StorageHealthDialog`)
- **One-Click Manual Backup & Restore:**
  - Backup entire database into compressed timestamped files (`POSBilling_Backup_YYYY-MM-DD_HHmmss.db`).
  - Safe restoration module with integrity checks preventing database corruption.
- **Storage Diagnostics:**
  - Inspects SQLite database file size, WAL file size, free disk space, and total record counts across all tables.

---

## 17. Packaging, Installer & Deployment Infrastructure

### 17.1 Automated Build Pipeline
- **`publish-app.bat`:**
  - Compiles self-contained, optimized standalone release bundle for `win-x64` into the `publish/` directory.
  - Automatically copies supplementary OCR scripts, font licenses, icon assets, and documentation.
- **`build-installer.bat`:**
  - Calls Inno Setup Compiler (`ISCC.exe`) using `Installer/POSBilling-Setup.iss`.
  - Produces compressed, enterprise-grade installer:  
    `Installer-Output/ZahidShah-Sport-Fitness-Setup.exe`.

### 17.2 Installer Features
- **Clean Installation & Shortcuts:**
  - Desktop shortcut, Start Menu group, and uninstaller in Windows Add/Remove Programs.
  - Auto-launches installed app upon setup completion.
  - Bundles embedded user manuals (`User_Manual.txt`, `Admin_Manual.txt`, `Backup_Restore_Guide.txt`, `Troubleshooting.txt`).
- **Data Protection Guarantee:**
  - Installer and uninstaller are engineered to preserve customer database files (`POSBilling.db`) and user configurations during application updates or re-installations.

---

## 📊 Summary Feature Matrix

| Module | Key Functionality | Primary Forms / Services |
| :--- | :--- | :--- |
| **Authentication & Security** | Role-based tabs, PBKDF2 hashing, lock screen, 3-question recovery, master key | `LoginForm`, `LockForm`, `PasswordRecoveryForm`, `AuthService` |
| **POS & Billing** | Barcode scan, variant breakdown, custom rates, 4-col adjustments, multi-channel payment | `BillingForm`, `VariantSelectionDialog`, `ReceiptActionForm` |
| **Pending Receivables** | Pay-later accounts, partial/full settlements, customer down payments, clearance audit | `PendingBillsForm`, `PendingBillsHistoryForm`, `SettlePaymentDialog` |
| **Outsourced Products** | Non-inventory item arrangement, supplier cost settlement, outsource profit tracking | `AddOutsourceItemDialog`, `OutsourceProductsForm`, `SettleOutsourceCostDialog` |
| **Sales Management** | Multi-token search, cell/row clipboard copy, full post-sale editing, invoice inspect | `SalesHistoryForm`, `SaleDetailsForm`, `EditSaleReceiptDialog`, `SaleService` |
| **Products & Variants** | Matrix size/color generator, unit conversion, minimum stock alerts, barcode generation | `ProductListForm`, `ProductEditForm`, `BulkVariantMatrixDialog`, `ProductService` |
| **Inventory & Stock** | Live stock valuation (cost/retail), transaction audit log, stock-in/out adjustment | `InventoryForm`, `InventoryMovementForm`, `AdjustMinStockForm`, `InventoryService` |
| **Suppliers & OCR** | Shipment logs, payment tracking, neural bill OCR scanner, fuzzy product matcher | `SuppliesMainForm`, `SupplyShipmentEditDialog`, `BillImportReviewDialog`, `LocalBillOcrEngine` |
| **Customer Ledger** | Statement running balance, expandable line items, detailed/summary PDF export, WhatsApp | `CustomerListForm`, `CustomerLedgerForm`, `CustomerLedgerExportDialog`, `CustomerService` |
| **Salesmen Tracking** | Commission %, volume attribution, monthly target monitoring | `SalesmanListForm`, `SalesmanEditForm`, `SalesmanService` |
| **Exchanges & Returns** | Invoice search, return difference calculations, immediate cash in/out settlement | `ExchangeForm`, `ExchangeService` |
| **Shop Expenses** | Categorized expense register, operational cost deduction, net profit reporting | `ExpenseListForm`, `ExpenseEditForm`, `ExpenseAdjustmentDialog`, `ExpenseService` |
| **Reports & Analytics** | Sales, P&L, stock valuation, top-sellers, customer receivables, high-res PDF generation | `ReportsForm`, `ReportExportDialog`, `ReportService`, `ReportPdfService` |
| **Hardware & Receipts** | 58mm/80mm dual profiles, ESC/POS autocut, drawer kick, 17 toggles, live thermal simulator | `SettingsForm`, `ReceiptPrinter`, `SupplyReceiptPrinter` |
| **Backup & Health** | Scheduled daily backup, auto-purge retention, storage health diagnostics, restore | `StorageHealthDialog`, `AutoBackupScheduler`, `SettingService` |
| **Deployment** | Self-contained single-file win-x64 executable, Inno Setup installer builder | `publish-app.bat`, `build-installer.bat`, `POSBilling-Setup.iss` |

---
*Document generated and verified against the complete POSBilling codebase.*

