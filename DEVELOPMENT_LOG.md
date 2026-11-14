# TrailFlow Retail – Development Log

## Session: 2026-11-14 (Session 1)

### [2026-11-14 11:02 UTC+5:30] Environment Inspection & Toolchain Verification
- Workdir: `D:\shoperp`
- Checked toolchain:
  - Dotnet SDK: `10.0.400` / `10.0.300` present on host.
  - Docker: `28.3.2` present.
  - Git: `2.52.0.windows.1` present.
- Initialized empty Git repository in `D:\shoperp`.
- Created `.gitignore` for .NET, Flutter, Docker, SQLite, and IDE files.

### [2026-11-14 11:07 UTC+5:30] Phase 1: Architecture & Planning
- Formulated technical architecture in `ARCHITECTURE.md`.
- Established `DEVELOPMENT_PLAN.md` covering 14 sequential engineering phases.
- Created `TASK_TRACKER.md` with granular task status indicators and verification details.
- Established session persistence files: `DEVELOPMENT_LOG.md`, `CURRENT_PROGRESS.md`, `NEXT_STEPS.md`, `KNOWN_ISSUES.md`.
- Initial Git baseline commit created (`cf21dde`).

### [2026-11-14 11:28 UTC+5:30] Phase 2: Database Schema & Backend Foundation
- Scaffolded ASP.NET Core Clean Architecture projects in `src/backend` and `tests/backend`:
  - `TrailFlow.Domain` (.NET 8 LTS)
  - `TrailFlow.Application` (.NET 8 LTS)
  - `TrailFlow.Infrastructure` (.NET 8 LTS)
  - `TrailFlow.Api` (.NET 8 LTS)
  - `TrailFlow.UnitTests` (.NET 8 LTS)
- Linked solution `TrailFlow.sln` and dependencies with Clean Architecture unidirectional flow.
- Added production packages: `Microsoft.EntityFrameworkCore 8.0.11`, `Npgsql.EntityFrameworkCore.PostgreSQL 8.0.11`, `FluentValidation 11.11.0`, `MediatR 12.4.1`, `StackExchange.Redis 2.8.24`, `BCrypt.Net-Next 4.0.3`, `FluentAssertions 6.12.2`, `Moq 4.20.72`.
- Implemented core domain models: `User`, `Shop`, `ShopUser`, `Category`, `Unit`, `TaxRate`, `Product`, `ProductVariant`, `StockMovement`, `Customer`, `CustomerLedger`, `Supplier`, `SupplierLedger`, `Sale`, `SaleItem`, `SalePayment`, `SalesReturn`, `SalesReturnItem`, `Purchase`, `PurchaseItem`, `PurchasePayment`, `PurchaseReturn`, `PurchaseReturnItem`, `ExpenseCategory`, `Expense`, `SyncTransaction`, `AuditLog`.
- Implemented `ApplicationDbContext` with EF Core Global Query Filter on all `IShopScopedEntity` types (`e.ShopId == _currentTenantService.ShopId`) and automatic `ShopId`/audit tagging on `SaveChangesAsync`.
- Implemented `GstCalculationService` handling intra-state (CGST + SGST) vs inter-state (IGST), item discounts, proportional bill discounts, and round-off to nearest rupee.
- Configured `docker-compose.yml` with PostgreSQL 16 Alpine and Redis 7 Alpine containers with health checks.
- Implemented and executed automated test suites in `TrailFlow.UnitTests`:
  - `ProductStockInvariantsTests` (stock additions, deductions, low-stock threshold triggers, negative-stock exceptions).
  - `MultiTenantIsolationTests` (cross-tenant query isolation and automatic tenant tagging).
  - `GstCalculationServiceTests` (CGST/SGST 50-50 splits, IGST inter-state, proportional discounts, and round-offs).
- Result: **10 passed, 0 failed, 0 skipped**.
- Generated initial database migration: `20261114055707_InitialCreate.cs`.
