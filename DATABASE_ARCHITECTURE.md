# TrailFlow Retail — Database Architecture

**Engine:** PostgreSQL 16+ (verified on local PostgreSQL 18, `trailflow_db`)  
**ORM:** Entity Framework Core 8 (`Npgsql.EntityFrameworkCore.PostgreSQL`)  
**Multi-Tenancy Model:** Shared Database, Shared Schema with mandatory `ShopId` discriminator (`IShopScopedEntity`) + EF Core Global Query Filters

---

## 1. Entity Groups & Tables

### Identity & Access (Global / Cross-Shop)
- `Users` (`Id`, `PhoneNumber`, `FullName`, `Email`, `PasswordHash`, `QuickPinHash`, `IsActive`)
- `RefreshTokens` (`Id`, `UserId`, `TokenHash` [UNIQUE], `JwtId`, `TokenFamily`, `DeviceId`, `ExpiresAtUtc`, `IsRevoked`, `ReplacedByTokenHash`)
- `OtpVerifications` (`Id`, `PhoneNumber`, `OtpCodeHash`, `ExpiresAtUtc`, `AttemptCount`, `IsVerified`)
- `Shops` (`Id`, `Name`, `BusinessType`, `Gstin`, `StateCode`, `InvoicePrefix`, `NextInvoiceNumber`, `IsGstRegistered`, `AllowNegativeStock`)
- `ShopUsers` (`Id`, `ShopId`, `UserId`, `Role`, `IsActive`, `PermissionsJson`) — tenant-scoped membership join

### Catalog & Inventory (Shop-Scoped)
- `Categories` (hierarchical via `ParentCategoryId`)
- `Units` (`BaseType`, `ConversionFactor`)
- `TaxRates` (`RatePercentage`, `CgstRate`, `SgstRate`, `IgstRate`)
- `Products` (`Sku`, `Barcode`, `HsnCode`, `PurchasePrice`, `SellingPrice`, `Mrp`, `CurrentStock`, `MinStockAlertLevel`, `ExpiryDate`, `BatchNumber`, `IsActive`)
- `ProductVariants` (`ProductId`, `VariantName`, `Sku`, `Barcode`, `AdditionalPrice`, `CurrentStock`)
- `StockMovements` (immutable double-entry stock ledger: `ProductId`, `MovementType`, `Quantity`, `RemainingStockSnapshot`, `UnitCost`, `ReferenceId`, `Notes`)

### Sales, Returns & Receipts (Shop-Scoped)
- `Sales` (`InvoiceNumber`, `IdempotencyKey`, `CustomerId`, `SubTotal`, `DiscountAmount`, `TaxableAmount`, `CgstAmount`, `SgstAmount`, `IgstAmount`, `TotalAmount`, `RoundOff`, `PaidAmount`, `BalanceAmount`, `PaymentStatus`, `Status`)
- `SaleItems` (`SaleId`, `ProductId`, `Quantity`, `UnitPrice`, `DiscountAmount`, `TaxRatePercentage`, `TaxAmount`, `TotalAmount`, `PurchaseCostPerUnit`)
- `SalePayments` (`SaleId`, `PaymentMode`, `Amount`, `ReferenceTransactionNumber`)
- `SalesReturns` & `SalesReturnItems` (`SaleId`, `ReturnNumber`, `RefundAmount`, `IsRestocked`)

### Procurement & Partners (Shop-Scoped)
- `Customers` & `CustomerLedgerEntries` (append-only Udhar credit ledger)
- `Suppliers` & `SupplierLedgerEntries` (append-only payable ledger)
- `Purchases`, `PurchaseItems`, `PurchasePayments`, `PurchaseReturns`, `PurchaseReturnItems`

### Operations, Sync & Governance (Shop-Scoped)
- `ExpenseCategories` & `Expenses`
- `SyncTransactions` (`DeviceId`, `ClientEntityId`, `EntityType`, `Action`, `PayloadJson`, `Status`, `ServerAppliedVersion`)
- `AuditLogs` (`ShopId`, `UserId`, `Action`, `EntityName`, `EntityId`, `OldValuesJson`, `NewValuesJson`, `IpAddress`, `UserAgent`)

---

## 2. Existing Indexes & Identified Gaps

### Existing Key Indexes (`EntityConfigurations.cs`)
- `Sales`: UNIQUE `(ShopId, InvoiceNumber)`, UNIQUE `(ShopId, IdempotencyKey)`, `(ShopId, CreatedAtUtc)`
- `Products`: `(ShopId, Barcode)`, `(ShopId, Sku)`, `(ShopId, Name)`
- `StockMovements`: `(ShopId, ProductId, CreatedAtUtc)`, `(ReferenceId)`
- `CustomerLedgerEntries`: `(ShopId, CustomerId, CreatedAtUtc)`
- `RefreshTokens`: UNIQUE `(TokenHash)`, `(UserId)`, `(TokenFamily)`

### Schema & Integrity Gaps Identified
1. **Fail-Open Tenant Filter (`ApplicationDbContext.cs:73-74`)**: Must be hardened to fail-closed (`_currentTenantService.HasShopContext && e.ShopId == _currentTenantService.ShopId`).
2. **Missing Unique Constraints**:
   - `Users(PhoneNumber)` — currently unindexed/non-unique, allowing duplicate user records under concurrent OTP verifications.
   - `ShopUsers(ShopId, UserId)` — should be unique to prevent duplicate staff memberships.
   - `SyncTransactions(ShopId, DeviceId, ClientEntityId)` — currently non-unique; should be unique for DB-level idempotency.
   - `Purchases(ShopId, SupplierId, PurchaseBillNumber)` — prevents duplicate supplier bill ingestion.
   - `SalesReturns(ShopId, ReturnNumber)` — prevents colliding return numbers.
3. **Missing Precision Configurations**: `Purchase`, `PurchaseItem`, `PurchasePayment`, `PurchaseReturn`, `SalesReturn`, `SalesReturnItem`, `SalePayment`, `SupplierLedger`, and `TaxRate` lack explicit `HasPrecision(18, 2/3)` fluent configurations (falling back to EF defaults).
4. **Concurrency Control**: `Shop.NextInvoiceNumber` and `Product.CurrentStock` require transactional row locking (`SELECT ... FOR UPDATE` on PostgreSQL) or optimistic concurrency tokens (`xmin`) to eliminate race conditions under parallel checkouts.
5. **Transaction Boundaries**: Checkout, Sales Return, Invoice Cancellation, Purchase Ingestion, and Sync Batch must execute inside explicit database transactions (when relational provider is active) with a single atomic commit.

---

## 3. Migration, Backup & Recovery Strategy

- **Migrations**: Additive-only EF Core migrations (`dotnet ef migrations add ...`). Never drop or mutate populated columns without a two-phase expand/contract rollout.
- **Backups (Production Target)**:
  - Daily automated `pg_dump --format=custom --compress=9` snapshots encrypted and stored off-host.
  - PostgreSQL WAL archiving / Point-in-Time Recovery (PITR) for RPO < 5 minutes.
  - Weekly restore verification drill against a staging database.
- **Port Alignment Note**: `docker-compose.yml` exposes PostgreSQL on host port `5433` (to avoid clashing with local Windows PostgreSQL on `5432`). Production deployments should always supply `ConnectionStrings__DefaultConnection` via environment variables / secret manager.

