# Offline Supplier Bill Import for .NET 8 WinForms POS

## 1. Project Goal

Add an **Import Supplier Bill** feature to the existing offline .NET 8
WinForms POS.

The client receives supplier bills containing many products (for
example, 40 products). Some bills are:

-   Printed in English
-   Printed in Urdu
-   Handwritten in Urdu
-   Mixed Urdu + English
-   Containing handwritten quantities, rates, and amounts

The goal is to reduce manual data entry while keeping the POS completely
offline.

The system should:

1.  Scan or capture a supplier bill.
2.  Process the image locally.
3.  Extract product information, quantities, rates, and amounts.
4.  Convert/normalize Urdu product descriptions where useful.
5.  Match extracted products against the existing POS product database.
6.  Show a review screen.
7.  Allow the employee to correct uncertain items.
8.  Save the confirmed purchase.
9.  Update inventory.
10. Delete the temporary bill image.

**The bill image should NOT be stored permanently in the database.**

------------------------------------------------------------------------

## 2. Recommended Offline Architecture

``` text
                    SUPPLIER BILL
                         |
                         v
                 Camera / Scanner
                         |
                         v
                Temporary Image File
                         |
                         v
                OpenCV Pre-processing
             +-----------+-----------+
             |           |           |
          Rotate      Enhance      Crop
             |           |           |
             +-----------+-----------+
                         |
                         v
                 PaddleOCR (Local)
                   Urdu + English
                         |
                         v
              Table / Row Extraction
                         |
                         v
        +----------------------------------+
        | Quantity | Product | Rate | Amount|
        +----------------------------------+
                         |
                         v
                 Product Matching
                         |
              +----------+----------+
              |                     |
        Known Product          Unknown/Low
              |                 Confidence
              v                     v
         Auto Match             Manual Select
              |                     |
              +----------+----------+
                         |
                         v
                   REVIEW SCREEN
                         |
                         v
                      CONFIRM
                         |
                         v
                    POS Database
                         |
                         v
                 Update Inventory
                         |
                         v
                Delete Temp Image
```

------------------------------------------------------------------------

## 3. Recommended Technology Stack

  Component                 Recommended Technology
  ------------------------- -------------------------------------------
  POS                       .NET 8 WinForms / C#
  OCR                       PaddleOCR
  Urdu OCR                  PaddleOCR Urdu/Arabic-script recognition
  English OCR               PaddleOCR
  Image preprocessing       OpenCV
  Table/row extraction      PaddleOCR structure tools + custom parser
  Product matching          Exact matching + fuzzy matching
  Product translation       Product alias dictionary first
  Local OCR communication   Python local service / localhost
  Database                  Existing POS database
  Bill image storage        Temporary local file only
  Internet                  Not required

### Why PaddleOCR?

PaddleOCR is preferred as the first offline OCR engine because it
supports multilingual OCR including Urdu and English and can run
locally.

For this POS, do not depend on a cloud OCR API because the client's POS
is offline.

------------------------------------------------------------------------

## 4. Important Design Decision: Do Not Automatically Insert OCR Results

OCR is not guaranteed to read handwritten Urdu or handwritten numbers
correctly.

For example, an OCR engine may read:

``` text
126
```

as:

``` text
128
```

If the system automatically updates inventory, this could create an
inventory/accounting error.

Therefore, the correct workflow is:

``` text
OCR
  |
  v
Extract data
  |
  v
Match products
  |
  v
Show confidence
  |
  v
Employee reviews
  |
  v
Confirm
  |
  v
Update inventory
```

The employee should always be able to correct uncertain values.

------------------------------------------------------------------------

## 5. Product Matching Is More Important Than Full Translation

Do not make the system depend on perfect Urdu-to-English translation.

The primary goal is to identify the correct existing POS product.

Example:

``` text
OCR:
کوکا کولا 500

        |
        v

Product Matching

Coca Cola 500ml       96%
Coca Cola 1.5L        61%
Coca Cola Can 330ml   54%

        |
        v

Employee confirms:
Coca Cola 500ml
```

Once confirmed, the system can remember the relationship.

This is more reliable for inventory management than translating every
word perfectly.

------------------------------------------------------------------------

## 6. Product Alias Dictionary

Create a `ProductAliases` table.

### Products

``` text
ProductId
Name
SKU
PurchasePrice
SalePrice
Stock
```

### ProductAliases

``` text
AliasId
ProductId
AliasText
Language
```

Example:

  Alias Text        Product
  ----------------- -----------------
  Coca Cola 500ml   Coca Cola 500ml
  کوکا کولا 500     Coca Cola 500ml
  کوک 500           Coca Cola 500ml
  Coke 500          Coca Cola 500ml

Another example:

  Alias Text   Product
  ------------ ---------
  صابن         Soap
  Sabun        Soap
  Soap         Soap

The first time a product is encountered, the employee can select the
correct product. The POS then remembers the alias for future bills.

This allows the system to become increasingly useful for the client's
regular suppliers.

------------------------------------------------------------------------

## 7. English vs Roman Urdu

The POS should use **English as the primary internal product name**.

Roman Urdu can be supported as an optional normalized form, but it
should not be required for inventory processing.

Example:

``` text
Original:
کوکا کولا 500

English:
Coca Cola 500ml

Roman Urdu:
Coca Cola 500ml
```

For generic products:

``` text
Original:
صابن

English:
Soap

Roman Urdu:
Sabun
```

For branded products, English names are usually more useful because the
existing product database is likely to use English names.

Recommended priority:

``` text
OCR
  |
  v
Normalize text
  |
  v
Product alias lookup
  |
  v
Existing product match
  |
  v
Human verification if required
```

------------------------------------------------------------------------

## 8. Confidence-Based Review

Every extracted product should have a confidence/matching status.

### Green - High Confidence

Example:

``` text
Coca Cola 500ml    98%
```

Can be automatically selected.

### Yellow - Medium Confidence

Example:

``` text
Coca Cola 500ml    76%
```

Employee should verify.

### Red - Low Confidence

Example:

``` text
Unknown Urdu Item    41%
```

Employee must select or enter the product manually.

Suggested UI:

``` text
40 Items | 34 Matched | 4 Review | 2 Unknown
```

This prevents incorrect OCR data from silently entering inventory.

------------------------------------------------------------------------

## 9. Recommended Import Bill Screen

``` text
+---------------------------------------------------------------+
|                    IMPORT SUPPLIER BILL                      |
+---------------------------------------------------------------+
| Supplier: [ ABC Supplier v ]    Bill No: [354]               |
| Date:     [23/07/2026]          Total:   [47,607]             |
+---------------------------------------------------------------+
| Product                 Qty      Rate      Amount     Status   |
+---------------------------------------------------------------+
| Coca Cola 500ml          3       600       1800       OK 98%  |
| Pepsi 500ml             11       140       1540       OK 95%  |
| Product XYZ               2       800       1600       REVIEW  |
| Lays Chips              126        80      10080       OK 97%  |
| Unknown Urdu Item        95        65       6175       SELECT  |
| ...                                                           |
+---------------------------------------------------------------+
| 40 Items | 34 Matched | 4 Review | 2 Unknown                  |
|                                                               |
|              [ Cancel ]       [ Confirm Import ]              |
+---------------------------------------------------------------+
```

The user should be able to edit:

-   Product
-   Quantity
-   Purchase rate
-   Discount
-   Tax, if applicable
-   Amount, if required

------------------------------------------------------------------------

## 10. Local OCR Service

Because the main POS is C#, a practical architecture is to run the OCR
engine as a small local Python service.

``` text
.NET 8 WinForms POS
        |
        | localhost
        v
Local Python OCR Service
        |
        +-- OpenCV
        +-- PaddleOCR
        +-- Parser
        |
        v
JSON result
        |
        v
.NET WinForms
```

Example request:

``` json
{
  "image": "C:\\POS\\Temp\\Bill\\bill_123.jpg"
}
```

Example response:

``` json
{
  "items": [
    {
      "ocr_text": "کوکا کولا 500",
      "quantity": 20,
      "rate": 80
    },
    {
      "ocr_text": "پیپسی 500",
      "quantity": 10,
      "rate": 75
    }
  ]
}
```

The C# application then performs:

``` text
JSON
  |
  v
Product matching
  |
  v
DataGridView
  |
  v
User correction
  |
  v
Purchase transaction
  |
  v
Inventory update
```

Everything can remain on the local machine.

------------------------------------------------------------------------

## 11. Temporary Bill Image Handling

Do not store bill images in the database.

Recommended process:

``` text
Camera / Scanner
       |
       v
C:\POS\Temp\Bill\bill_123.jpg
       |
       v
OCR processing
       |
       v
User review
       |
       v
Confirm Import
       |
       v
Save purchase data
       |
       v
Update inventory
       |
       v
Delete bill_123.jpg
```

The database should store structured purchase information only.

------------------------------------------------------------------------

## 12. Suggested Database Structure

### Purchase

``` text
PurchaseId
SupplierId
InvoiceNo
PurchaseDate
Subtotal
Discount
Tax
Total
CreatedAt
```

### PurchaseItems

``` text
PurchaseItemId
PurchaseId
ProductId
Quantity
PurchasePrice
Discount
Tax
Amount
```

### ProductAliases

``` text
AliasId
ProductId
AliasText
Language
```

No `BillImage` field is required.

------------------------------------------------------------------------

## 13. Example Final Workflow

For a 40-product supplier bill:

``` text
1. Employee opens:
   Inventory > Import Supplier Bill

2. Selects supplier.

3. Scans/takes a photo of the bill.

4. System temporarily saves the image.

5. OpenCV improves the image.

6. PaddleOCR extracts Urdu + English text.

7. Parser identifies rows and columns.

8. System extracts:
   - Product description
   - Quantity
   - Rate
   - Amount

9. Product matcher compares descriptions against:
   - Product name
   - SKU
   - Existing aliases

10. System shows:
    - Automatically matched items
    - Items requiring review
    - Unknown products

11. Employee corrects uncertain items.

12. Employee clicks:
    Confirm Import

13. Purchase transaction is saved.

14. Inventory is updated.

15. Temporary image is deleted.
```

------------------------------------------------------------------------

## 14. Important Limitation

The provided supplier bill contains:

-   Urdu handwriting
-   English text
-   Handwritten numbers
-   Mixed Urdu and English
-   Table columns
-   Different handwriting styles

Therefore, the system should **not be advertised as 100% automatic
OCR**.

A better client-facing description is:

> "Scan the supplier bill and the system automatically extracts
> products, quantities and prices. The user reviews uncertain items
> before importing them into inventory."

This is more realistic and safer for an accounting/inventory
application.

------------------------------------------------------------------------

## 15. Development Plan

### Phase 1 - OCR Proof of Concept

Test 5-10 real supplier bills.

Goal:

-   Detect Urdu text
-   Detect English text
-   Detect quantities
-   Detect rates
-   Detect amounts

Do not build the complete POS UI yet.

### Phase 2 - Table Extraction

Improve recognition of:

-   Product column
-   Quantity column
-   Rate column
-   Amount column

### Phase 3 - Product Matching

Implement:

-   Exact matching
-   Case-insensitive matching
-   SKU matching
-   Fuzzy matching
-   Product aliases

### Phase 4 - Review Screen

Build the WinForms review interface with:

-   Confidence status
-   Product selection
-   Editable quantity
-   Editable rate
-   Editable amount
-   Unknown product handling

### Phase 5 - Purchase Integration

Connect confirmed items to:

-   Purchase records
-   Purchase items
-   Inventory updates
-   Supplier history

### Phase 6 - Learning/Alias System

When an employee manually matches an OCR name to a product, save the
alias.

This should improve future imports from the client's regular suppliers.

### Phase 7 - Real-World Testing

Test bills from multiple suppliers.

Measure:

-   Product recognition accuracy
-   Quantity accuracy
-   Rate accuracy
-   Product matching accuracy
-   Number of manual corrections
-   Processing time

------------------------------------------------------------------------

## 16. Final Recommendation

For this offline POS, the recommended solution is:

**.NET 8 WinForms + Local Python OCR Service + OpenCV + PaddleOCR +
Product Matching + Alias Dictionary + Human Verification**

The most important principle is:

> **Automate data extraction, but require verification before inventory
> changes.**

This provides a practical balance between automation, offline operation,
privacy, storage efficiency, and inventory accuracy.

The bill image should remain temporary and should be deleted after
successful processing. The permanent database should contain only
structured purchase and inventory data.
