# TrailFlow Retail – Next Steps

## Immediate Next Actions (Phase 2 Execution)

1. **Initialize ASP.NET Core Clean Architecture Solution (`src/backend`)**:
   - Create solution file `TrailFlow.sln`.
   - Create project `src/backend/TrailFlow.Domain` (Class Library, C#).
   - Create project `src/backend/TrailFlow.Application` (Class Library, C#).
   - Create project `src/backend/TrailFlow.Infrastructure` (Class Library, C#).
   - Create project `src/backend/TrailFlow.Api` (Web API, C#).
   - Create project `tests/backend/TrailFlow.UnitTests` (xUnit test project).
   - Link project references according to Clean Architecture dependency rules:
     - `Api` -> `Application`, `Infrastructure`
     - `Infrastructure` -> `Application`, `Domain`
     - `Application` -> `Domain`
     - `UnitTests` -> `Domain`, `Application`, `Infrastructure`

2. **Define Domain Entities & Interfaces (`TrailFlow.Domain`)**:
   - `Common`: `BaseEntity`, `IShopScopedEntity`, `IAuditableEntity`, `Result<T>`.
   - `Enums`: `RoleType`, `BusinessType`, `InvoiceType`, `PaymentMode`, `PaymentStatus`, `StockMovementType`, `UnitOfMeasurement`.
   - `Entities`: `User`, `Shop`, `ShopUser`, `Category`, `Product`, `ProductVariant`, `Unit`, `TaxRate`, `Inventory`, `StockMovement`, `Customer`, `Supplier`, `Sale`, `SaleItem`, `SalePayment`, `CustomerLedger`, `Expense`, `ExpenseCategory`, `SyncTransaction`, `AuditLog`.

3. **Implement Infrastructure & EF Core DbContext (`TrailFlow.Infrastructure`)**:
   - Install EF Core, Npgsql.EntityFrameworkCore.PostgreSQL, Microsoft.EntityFrameworkCore.Design.
   - Configure Entity Configurations with proper decimal precisions, string max lengths, indexes, and unique constraints.
   - Implement `TenantService` interface and EF Core Global Query Filter on all `IShopScopedEntity` types.
   - Implement interceptors for automatic `CreatedAtUtc` and `UpdatedAtUtc`.

4. **Add Unit & Integration Tests**:
   - Test tenant isolation filter: ensure queries strictly filter by `ShopId`.
   - Test stock movement invariants: verify stock balances match ledger records.

5. **Create Docker Compose for Local Services**:
   - `docker-compose.yml` with PostgreSQL 16 (port 5432) and Redis 7 (port 6379).

6. **Generate and Apply Initial EF Core Migration**:
   - Verify schema generation and update `TASK_TRACKER.md` and `CURRENT_PROGRESS.md`.

