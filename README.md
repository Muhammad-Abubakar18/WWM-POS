# POS-Billing — Offline POS & Billing System

## 🛒 Overview

**POS-Billing** is a professional, robust offline Point of Sale (POS) and Billing System designed for Windows Desktop. It empowers businesses to efficiently manage their products, inventory, sales, purchases, customers, and suppliers while generating detailed reports and printing receipts without requiring an active internet connection.

Built with modern technologies following **Clean Architecture** principles, the application ensures high performance, maintainability, and scalability.

---

## 🚀 Key Features

- **Billing (POS):** Barcode scanning, shopping cart, discounts, tax calculations, print receipts, save invoices, and hold/resume bills.
- **Inventory Management:** Track current stock, stock in/out, low stock alerts, and history.
- **Product & Category Management:** Manage products with categories, minimum stock levels, barcodes, purchase/selling prices, and images.
- **Customer & Supplier Management:** Maintain records, track purchase histories, and analyze performance.
- **Dashboard & Analytics:** Real-time metrics on today's sales, monthly sales, top-selling products, and recent transactions.
- **Reporting:** Exportable (PDF/Print) daily, weekly, monthly sales reports, profit reports, and inventory alerts.
- **Receipt Printing:** Support for thermal printers, A4 invoices, business logos, and barcodes.
- **Authentication:** Secure login, user roles, lock application, and password management.

---

## 🛠️ Technology Stack

| Layer | Technology |
|-------|-----------|
| **Language** | C# 12 |
| **Framework** | .NET 8 LTS |
| **UI** | WinForms |
| **Database** | SQLite |
| **ORM** | Entity Framework Core 8 |
| **Reporting** | QuestPDF |
| **Barcode** | ZXing.Net |
| **Validation** | FluentValidation 11 |
| **Logging** | Serilog 4 |
| **DI** | Microsoft.Extensions.DependencyInjection 8 |

---

## 🏗️ Architecture & Structure

POS-Billing follows **Clean Architecture** to separate concerns:
```
Presentation Layer (WinForms UI)
        │
Business Layer (Services, DTOs, Validators)
        │
Data Access Layer (EF Core, Repositories)
        │
SQLite Database
```

### Directory Structure

```text
POS-Billing/
├── src/
│   ├── POSBilling.Desktop/     # WinForms UI (Presentation)
│   ├── POSBilling.Business/    # Services, DTOs, Validators (Business)
│   ├── POSBilling.Data/        # EF Core, Models, Repositories (Data)
│   ├── POSBilling.Common/      # Enums, Constants, Utilities (Shared)
│   └── POSBilling.Tests/       # xUnit Tests
├── database/               # SQLite DB file + Backups
├── documents/              # PRD and technical docs
├── assets/                 # Logos, icons, images
├── appsettings.json
└── POS-Billing.sln
```

---

## 🚦 Quick Start

Follow these steps to run the application locally:

```bash
# 1. Restore packages
dotnet restore

# 2. Run migrations (first time setup)
cd src/POSBilling.Data
dotnet ef migrations add InitialCreate
dotnet ef database update

# 3. Run the application
cd ../POSBilling.Desktop
dotnet run
```

**Default Login Credentials:**
- **Username:** `admin`
- **Password:** `admin123`

---

## 🎯 Development Roadmap

The project is divided into multiple phases to ensure continuous delivery:

### ✅ Phase 1 (MVP)
- Authentication & Dashboard
- Product, Category, Customer, and Supplier Management
- Billing (POS) & Receipt Printing
- Inventory & Reports

### 🚧 Phase 2 (In Progress)
- Purchase Management (Returns, Invoices)
- Sales Returns
- User Management & Roles
- Backup & Restore Configuration

### 🔮 Phase 3 (Planned)
- Expense & Employee Management
- Barcode Scanner & QR Code Support
- Advanced Analytics Dashboard
- Cloud Backup & Multi-Branch Support

---

## 📦 Building Standalone Executable & Windows Installer (.exe)

### 1. Publish Self-Contained Release (.exe)
To generate a standalone `.exe` that runs on any 64-bit Windows PC without requiring .NET or external runtimes:
```cmd
publish-app.bat
```
Output location: `publish\POSBilling.Desktop.exe`

### 2. Build Inno Setup Installer Setup Wizard (.exe)
To compile a complete Windows setup installer wizard with desktop shortcuts, bundled documentation, icons, and uninstaller:
```cmd
build-installer.bat
```
Output location: `Installer-Output\HS-Fitness-Sports-Setup.exe`

---

## 📊 Financial Metrics & Profitability Overview

| Metric | Calculation / Formula | Description |
| :--- | :--- | :--- |
| **Gross Sales Revenue** | $\sum \text{Invoice Totals}$ | Total sales revenue realized across completed bills. |
| **Cost of Goods Sold (COGS)** | $\sum (\text{Unit Purchase Cost} \times \text{Quantity})$ | Total acquisition cost of inventory sold (including variants & outsource base costs). |
| **Gross Margin (Raw Profit)** | $\text{Sales SubTotal} - \text{COGS}$ | Direct merchandise profit before deducting operational overhead. |
| **Gross Margin %** | $\frac{\text{Gross Margin}}{\text{Sales SubTotal}} \times 100$ | Product markup & catalog profit performance percentage. |
| **Adjusted Expenses** | $\sum \text{Paid Operating Expenses}$ | Rent, electricity, salaries, and daily maintenance paid. |
| **Clean Net Profit** | $\text{Gross Margin} - \text{Adjusted Expenses}$ | Bottom-line net earnings after all merchandise and store operating costs. |
| **Net Profit %** | $\frac{\text{Clean Net Profit}}{\text{Gross Revenue}} \times 100$ | Overall store net profit margin. |

---

## 📄 License

**Private** — All rights reserved.
