# TrailFlow Retail – System Architecture & Technical Specifications

## 1. Executive Summary & Product Vision

TrailFlow Retail is a production-grade, offline-first mobile retail management and point-of-sale (POS) platform tailored specifically for Indian small-and-medium enterprises (SMEs) and shopkeepers (Kirana stores, medical shops, clothing/apparel, electronics, hardware, stationary, and general retail). 

The platform guarantees sub-second invoice creation, complete GST compliance (CGST, SGST, IGST, HSN codes, Bill of Supply), double-entry stock movement tracking, Udhar (customer credit ledger) bookkeeping, multi-user role-based access control, and bidirectional, conflict-tolerant offline synchronization.

---

## 2. High-Level System Architecture

```mermaid
flowchart TB
    subgraph MobileApp ["Mobile Application (Flutter / Dart)"]
        UI["Presentation Layer (Flutter Material 3 / Riverpod)"]
        BLoC["Application / State Layer (Riverpod Notifiers & Controllers)"]
        Repo["Data & Repository Layer (Clean Arch)"]
        SQLite[("Local Database (Drift / SQLite)")]
        SyncClient["Sync Engine & Durable Outbox Queue"]
        SecStore["Secure Storage (Encrypted KeyStore / Keychain)"]
        
        UI --> BLoC
        BLoC --> Repo
        Repo --> SQLite
        Repo --> SyncClient
        Repo --> SecStore
    end

    subgraph BackendGateway ["Cloud Backend (ASP.NET Core Web API)"]
        API["REST Controllers / Endpoints (Swagger / OpenAPI)"]
        AuthMiddleware["JWT Auth, Tenant Isolation & Rate Limiting"]
        AppServices["Application Services & MediatR Handlers"]
        DomainCore["Domain Layer (Entities, Invariants, Calculation Engines)"]
        EFCore["Infrastructure Layer (EF Core, Dapper)"]
        
        API --> AuthMiddleware
        AuthMiddleware --> AppServices
        AppServices --> DomainCore
        AppServices --> EFCore
    end

    subgraph CloudInfra ["Data & Cloud Infrastructure"]
        Postgres[("Primary DB (PostgreSQL 16)")]
        RedisCache[("Redis (Distributed Cache, Idempotency, PubSub)")]
        S3Storage["S3-Compatible Object Store (Invoices, Receipts, Images)"]
        WorkerService["Background Worker (Cron, Reports, Sync Processor)"]
        
        EFCore --> Postgres
        AppServices --> RedisCache
        AppServices --> S3Storage
        WorkerService --> Postgres
    end

    SyncClient <== "HTTPS / TLS 1.3 (Idempotent Sync Batches)" ==> API
```

---

## 3. Technology Stack Breakdown

| Tier | Technology | Purpose & Rationale |
| :--- | :--- | :--- |
| **Mobile Runtime** | Flutter 3.x / Dart 3.x | Cross-platform native mobile performance (Android & iOS). Single codebase. |
| **Mobile State** | Riverpod 2.x | Compile-safe, testable state management without BuildContext coupling. |
| **Mobile Navigation**| GoRouter | Declarative routing with deep linking and auth redirect guards. |
| **Mobile Local DB** | Drift / SQLite | Reactive SQLite client with type-safe queries and schema migrations. |
| **Mobile Network** | Dio + PrettyDioLogger | Interceptors for JWT auto-refresh, timeout handling, and exponential backoff. |
| **Backend Runtime** | ASP.NET Core 9.0 / 10.0 (C# 13) | High-throughput, cross-platform enterprise REST Web API. |
| **Backend ORM** | Entity Framework Core + Npgsql | Code-first migrations, shadow properties, global query filters for multi-tenancy. |
| **Primary Database**| PostgreSQL 16+ | Robust ACID transactions, JSONB, native UUIDs, rich indexing (B-Tree, GIN). |
| **Caching / Locks** | Redis 7+ | Distributed caching, token blacklisting, and atomic idempotency locks. |
| **Background Jobs** | Quartz.NET / BackgroundService | Periodic report aggregation, overdue Udhar reminders, audit log archival. |
| **Containerization** | Docker & Docker Compose | Multi-container reproducible local dev and production deployment. |

---

## 4. Multi-Tenancy & Tenant Data Isolation

### 4.1 Shop Isolation Model
TrailFlow Retail adopts a **Discriminator Column (`ShopId`) Multi-Tenant Strategy with Hard Database-Enforced Global Query Filters**.
- Every tenant-scoped entity implements `IShopScopedEntity` with a required `Guid ShopId`.
- In ASP.NET Core EF Core `DbContext`, `OnModelCreating` applies global query filters:
  ```csharp
  modelBuilder.Entity<T>().HasQueryFilter(e => e.ShopId == _currentTenantService.ShopId);
  ```
- **Zero Trust API Security:** The backend extracts `ShopId` exclusively from the validated JWT claims of the authenticated user. Even if a client sends a different `shopId` in the route or request body, the backend rejects the operation (`403 Forbidden`) or automatically overrides the discriminator with the cryptographically verified token claim.
- A user can belong to multiple shops (`ShopUsers` junction table with distinct per-shop roles). Switching active shops requires exchanging or refreshing the token for the chosen `ShopId`.

---

## 5. Normalized Relational Database Schema

```mermaid
erDiagram
    Users ||--o{ ShopUsers : "belongs to"
    Shops ||--o{ ShopUsers : "has staff"
    Shops ||--o{ Categories : "owns"
    Shops ||--o{ Products : "owns"
    Categories ||--o{ Products : "categorizes"
    Products ||--o{ ProductVariants : "has"
    Products ||--o{ Inventory : "tracks"
    Units ||--o{ Products : "measures"
    TaxRates ||--o{ Products : "applies tax"
    Shops ||--o{ Customers : "maintains"
    Shops ||--o{ Suppliers : "maintains"
    Shops ||--o{ Sales : "executes"
    Sales ||--o{ SaleItems : "contains"
    Sales ||--o{ SalePayments : "settles"
    Sales ||--o{ SalesReturns : "reversed by"
    Shops ||--o{ Purchases : "procures"
    Purchases ||--o{ PurchaseItems : "contains"
    Purchases ||--o{ PurchasePayments : "disburses"
    Shops ||--o{ StockMovements : "records"
    Shops ||--o{ Expenses : "incurs"
    ExpenseCategories ||--o{ Expenses : "classifies"
    Customers ||--o{ CustomerLedger : "udhar trail"
    Suppliers ||--o{ SupplierLedger : "payable trail"
    Shops ||--o{ SyncTransactions : "synchronizes"
```

### 5.1 Core Database Entities & Field Specifications

1. **Users (`users`)**
   - `Id` (UUID, PK)
   - `PhoneNumber` (VARCHAR(15), Unique, Indexed)
   - `FullName` (VARCHAR(100))
   - `Email` (VARCHAR(150), Nullable)
   - `PasswordHash` (VARCHAR(255)) - Argon2id / BCrypt
   - `IsActive` (BOOLEAN, Default: true)
   - `CreatedAtUtc`, `UpdatedAtUtc` (TIMESTAMP WITH TIME ZONE)

2. **Shops (`shops`)**
   - `Id` (UUID, PK)
   - `Name` (VARCHAR(150), Indexed)
   - `BusinessType` (VARCHAR(50)) -- Kirana, Medical, Apparel, Electronics, etc.
   - `Gstin` (VARCHAR(15), Nullable, Indexed)
   - `AddressLine1`, `AddressLine2`, `City`, `State`, `Pincode` (VARCHAR)
   - `StateCode` (VARCHAR(2)) -- e.g. "24" for Gujarat, "27" for Maharashtra
   - `Phone`, `Email` (VARCHAR)
   - `InvoicePrefix` (VARCHAR(10), Default: "INV-")
   - `NextInvoiceNumber` (BIGINT, Default: 1)
   - `TermsAndConditions` (TEXT)
   - `IsGstRegistered` (BOOLEAN, Default: false)
   - `CreatedAtUtc`, `UpdatedAtUtc` (TIMESTAMP WITH TIME ZONE)

3. **ShopUsers (`shop_users`)**
   - `Id` (UUID, PK)
   - `ShopId` (UUID, FK -> shops.Id)
   - `UserId` (UUID, FK -> users.Id)
   - `Role` (VARCHAR(30)) -- Owner, Manager, Cashier, InventoryManager
   - `IsActive` (BOOLEAN)
   - Unique Index: `(ShopId, UserId)`

4. **TaxRates (`tax_rates`)**
   - `Id` (UUID, PK)
   - `Name` (VARCHAR(50)) -- e.g. "GST 0%", "GST 5%", "GST 12%", "GST 18%", "GST 28%"
   - `RatePercentage` (DECIMAL(5, 2)) -- e.g. 18.00
   - `CgstRate` (DECIMAL(5, 2)) -- 9.00
   - `SgstRate` (DECIMAL(5, 2)) -- 9.00
   - `IgstRate` (DECIMAL(5, 2)) -- 18.00
   - `IsActive` (BOOLEAN)

5. **Products (`products`) & ProductVariants (`product_variants`)**
   - `Id` (UUID, PK)
   - `ShopId` (UUID, FK -> shops.Id, Indexed)
   - `CategoryId` (UUID, FK -> categories.Id, Indexed)
   - `Name` (VARCHAR(200), Indexed)
   - `Description` (TEXT)
   - `Sku` (VARCHAR(50), Indexed)
   - `Barcode` (VARCHAR(50), Indexed)
   - `HsnCode` (VARCHAR(10), Indexed)
   - `UnitId` (UUID, FK -> units.Id)
   - `TaxRateId` (UUID, FK -> tax_rates.Id)
   - `PurchasePrice` (DECIMAL(12, 2))
   - `SellingPrice` (DECIMAL(12, 2))
   - `Mrp` (DECIMAL(12, 2))
   - `CurrentStock` (DECIMAL(12, 3))
   - `MinStockAlertLevel` (DECIMAL(12, 3))
   - `ExpiryDate` (DATE, Nullable)
   - `BatchNumber` (VARCHAR(50), Nullable)
   - `ImageUrl` (VARCHAR(500), Nullable)
   - `IsActive` (BOOLEAN, Default: true)

6. **StockMovements (`stock_movements`) — Double-Entry Inventory Ledger**
   - `Id` (UUID, PK)
   - `ShopId` (UUID, FK -> shops.Id, Indexed)
   - `ProductId` (UUID, FK -> products.Id, Indexed)
   - `VariantId` (UUID, Nullable, FK -> product_variants.Id)
   - `MovementType` (VARCHAR(30)) -- SALE, PURCHASE, SALE_RETURN, PURCHASE_RETURN, ADJUSTMENT_UP, ADJUSTMENT_DOWN, DAMAGE
   - `Quantity` (DECIMAL(12, 3)) -- positive or negative signed delta
   - `RemainingStockSnapshot` (DECIMAL(12, 3)) -- balance immediately after movement
   - `UnitCost` (DECIMAL(12, 2))
   - `ReferenceId` (UUID, Indexed) -- SaleId, PurchaseId, ReturnId, or AdjustmentId
   - `Notes` (VARCHAR(255))
   - `CreatedAtUtc` (TIMESTAMP WITH TIME ZONE, Indexed)

7. **Sales (`sales`) & SaleItems (`sale_items`) & SalePayments (`sale_payments`)**
   - `sales.Id` (UUID, PK)
   - `sales.ShopId` (UUID, FK -> shops.Id, Indexed)
   - `sales.CustomerId` (UUID, Nullable, FK -> customers.Id, Indexed)
   - `sales.InvoiceNumber` (VARCHAR(50), Unique per Shop, Indexed)
   - `sales.InvoiceType` (VARCHAR(30)) -- GST_INVOICE, BILL_OF_SUPPLY, NON_GST_RETAIL
   - `sales.SubTotal` (DECIMAL(12, 2))
   - `sales.DiscountAmount` (DECIMAL(12, 2))
   - `sales.TaxableAmount` (DECIMAL(12, 2))
   - `sales.CgstAmount` (DECIMAL(12, 2))
   - `sales.SgstAmount` (DECIMAL(12, 2))
   - `sales.IgstAmount` (DECIMAL(12, 2))
   - `sales.TotalAmount` (DECIMAL(12, 2))
   - `sales.RoundOff` (DECIMAL(5, 2))
   - `sales.PaidAmount` (DECIMAL(12, 2))
   - `sales.BalanceAmount` (DECIMAL(12, 2))
   - `sales.PaymentStatus` (VARCHAR(20)) -- PAID, PARTIAL, UNPAID (Udhar)
   - `sales.Status` (VARCHAR(20)) -- COMPLETED, RETURNED_PARTIAL, RETURNED_FULL, CANCELLED
   - `sales.IdempotencyKey` (VARCHAR(64), Unique per Shop, Indexed)
   - `sales.CreatedAtUtc` (TIMESTAMP WITH TIME ZONE, Indexed)

   - `sale_items.Id` (UUID, PK)
   - `sale_items.SaleId` (UUID, FK -> sales.Id, Indexed)
   - `sale_items.ProductId` (UUID, FK -> products.Id)
   - `sale_items.Quantity` (DECIMAL(12, 3))
   - `sale_items.UnitPrice` (DECIMAL(12, 2))
   - `sale_items.DiscountAmount` (DECIMAL(12, 2))
   - `sale_items.TaxRatePercentage` (DECIMAL(5, 2))
   - `sale_items.TaxAmount` (DECIMAL(12, 2))
   - `sale_items.TotalAmount` (DECIMAL(12, 2))

   - `sale_payments.Id` (UUID, PK)
   - `sale_payments.SaleId` (UUID, FK -> sales.Id, Indexed)
   - `sale_payments.PaymentMode` (VARCHAR(30)) -- CASH, UPI, CARD, CREDIT (Udhar), SPLIT
   - `sale_payments.Amount` (DECIMAL(12, 2))
   - `sale_payments.ReferenceTransactionNumber` (VARCHAR(100), Nullable)

8. **CustomerLedger (`customer_ledger`) & SupplierLedger (`supplier_ledger`)**
   - Append-only financial transactions tracking Udhar, credit sales, cash/UPI receipts, and balance summaries.

9. **SyncTransactions (`sync_transactions`)**
   - `Id` (UUID, PK)
   - `ShopId` (UUID, Indexed)
   - `DeviceId` (VARCHAR(100), Indexed)
   - `ClientEntityId` (UUID, Indexed)
   - `EntityType` (VARCHAR(50)) -- SALE, PRODUCT, CUSTOMER, etc.
   - `Action` (VARCHAR(20)) -- CREATE, UPDATE, DELETE
   - `PayloadJson` (TEXT / JSONB)
   - `Status` (VARCHAR(20)) -- PENDING, APPLIED, CONFLICT_RESOLVED, REJECTED
   - `ServerAppliedVersion` (BIGINT)
   - `SyncTimestampUtc` (TIMESTAMP WITH TIME ZONE)

---

## 6. Financial & GST Calculation Engine Specifications

### 6.1 Intra-State vs. Inter-State Logic
1. When `Shop.StateCode == Customer.StateCode` (or Customer is unregistered B2C):
   - **Intra-State GST:** Total GST is split equally:
     $$\text{CGST} = \text{TaxableAmount} \times \left(\frac{\text{Rate}}{2 \times 100}\right)$$
     $$\text{SGST} = \text{TaxableAmount} \times \left(\frac{\text{Rate}}{2 \times 100}\right)$$
     $$\text{IGST} = 0$$
2. When `Shop.StateCode != Customer.StateCode` (Registered B2B interstate or specified interstate):
   - **Inter-State GST:**
     $$\text{IGST} = \text{TaxableAmount} \times \left(\frac{\text{Rate}}{100}\right)$$
     $$\text{CGST} = 0, \quad \text{SGST} = 0$$

### 6.2 Item-Level Discount & Tax Order
$$\text{Gross} = \text{Quantity} \times \text{SellingPrice}$$
$$\text{TaxableAmount} = \text{Gross} - \text{ItemDiscount} - \text{ProportionalBillDiscount}$$
$$\text{TaxAmount} = \text{TaxableAmount} \times \left(\frac{\text{TaxRate}}{100}\right)$$
$$\text{LineTotal} = \text{TaxableAmount} + \text{TaxAmount}$$
$$\text{BillFinalTotal} = \text{Round}\left(\sum \text{LineTotals}\right)$$
$$\text{RoundOff} = \text{BillFinalTotal} - \sum \text{LineTotals}$$

---

## 7. Inventory Ledger & Consistency Model

1. **Invariant 1 (Strict Ledger Accounting):** Under no circumstance can `products.CurrentStock` be modified without inserting a record into `stock_movements`.
2. **Invariant 2 (Atomic DB Transactions):** Invoicing executes in a serializable or read-committed row-locked transaction:
   - Acquire row locks on affected product rows: `SELECT * FROM products WHERE id IN (...) FOR UPDATE;`
   - Verify stock availability (if negative stock is disallowed by shop settings).
   - Decrement `CurrentStock`.
   - Insert `stock_movements` record.
   - Insert `sales`, `sale_items`, `sale_payments`.
   - Commit transaction.
3. **Invariant 3 (Reversals over Deletion):** Completed sales or purchases can never be deleted. Reversals must generate a corresponding `sales_returns` or `purchase_returns` record and a compensatory `stock_movements` record with positive delta.

---

## 8. Offline-First Synchronization & Conflict Engine

```mermaid
sequenceDiagram
    participant MobileUI as Mobile UI / POS
    participant DriftDB as Drift SQLite
    participant Outbox as Sync Outbox Table
    participant SyncWorker as Background Sync Worker
    participant BackendAPI as ASP.NET Core API
    participant Postgres as PostgreSQL DB

    MobileUI->>DriftDB: Create Sale / Invoice (Offline)
    DriftDB->>DriftDB: Update Local Stock & Customer Balance
    DriftDB->>Outbox: Enqueue SyncTransaction (Status: PENDING, IdempotencyKey)
    MobileUI-->>MobileUI: Instant Invoice PDF & Thermal Print

    Note over SyncWorker: Internet Connectivity Restored
    SyncWorker->>Outbox: Poll Pending Batches (ORDER BY ClientSeq ASC)
    SyncWorker->>BackendAPI: POST /api/v1/sync/batch (Headers: DeviceId, Token, Batch)
    BackendAPI->>Postgres: Verify IdempotencyKey (Deduplication)
    BackendAPI->>Postgres: Execute Tenant Isolation & Financial Validation
    BackendAPI->>Postgres: Atomically Commit Sale & Stock Movements
    BackendAPI-->>SyncWorker: 200 OK (AppliedEntityIds, ServerVersionMap)
    SyncWorker->>Outbox: Mark Completed / Purge
    SyncWorker->>DriftDB: Reconcile Authoritative Server State
```

### 8.1 Multi-Cashier Concurrency Strategy
When two cashiers work offline and sell the same item:
- **Server Determinism:** The server maintains true global stock. When sync transactions arrive:
  - If shop allows negative stock (typical Kirana model, where physical items were handed over anyway), sale is accepted, stock dips negative, and a high-priority `InventoryReconciliationAlert` is raised.
  - If shop disallows negative stock, the transaction is flagged as `CONFLICT_STOCK_EXHAUSTED`, requiring manager review while preserving financial integrity.

---

## 9. Security & Access Control (RBAC + PBAC)

- **Authentication:** Phone Number + OTP with SMS Provider adapter (Twilio / MSG91 / Fast2SMS / Mock in dev).
- **Password / Pin:** Cashier Quick-PIN login supported for rapid till unlock, hashed with Argon2id.
- **JWT Architecture:** Short-lived Access Tokens (15 minutes), Long-lived Refresh Tokens (30 days) stored in secure device storage with absolute token rotation and family invalidation on reuse detection.
- **Role Permissions:**
  - `Owner`: Unlimited shop access.
  - `Manager`: Full operational access, view reports, staff administration.
  - `Cashier`: Billing, product lookup, customer creation. Blocked from viewing purchase cost, profit, and financial P&L.
  - `InventoryManager`: Stock adjustments, purchase entry, supplier bills. Blocked from customer Udhar and profit reports.

---

## 10. Thermal Printing & Hardware Architecture

- **Bluetooth ESC/POS & Network ESC/POS Integration:**
  - 58mm (32 characters per line) and 80mm (48 characters per line) support.
  - Pure vector receipt formatting: Shop Header, GSTIN, Invoice No, Itemized Table, CGST/SGST breakdown, QR Code for UPI payment, Footer greeting.
- **Direct PDF Generation:**
  - High-res vector PDF generation on-device via `pdf` package for WhatsApp / Email sharing.

