# TrailFlow Retail — Comprehensive Project Audit

**Audit Date:** 2026-12-02  
**Repository:** `d:\shoperp` (`TrailFlow.slnx`)  
**Stack:** .NET 8 LTS Minimal API + EF Core 8 (PostgreSQL 16/18) + Flutter 3.x (Riverpod, GoRouter, Dio) + Docker / GitHub Actions

---

## 1. Executive Summary

TrailFlow Retail has a solid Clean Architecture skeleton (`TrailFlow.Domain`, `TrailFlow.Application`, `TrailFlow.Infrastructure`, `TrailFlow.Api`) with 20+ well-modeled domain entities, Indian GST calculation logic, ESC/POS thermal receipt formatting, and 44 passing unit tests.

However, a line-by-line source audit reveals **critical security vulnerabilities**, **financial & inventory data-integrity defects**, **broken backend/frontend integrations**, **unbounded in-memory report queries**, and **broken CI/CD workflows** that block production deployment.

---

## 2. Critical & High-Priority Findings by Layer

### 2.1 Backend API & Business Logic
1. **Unconditional OTP Backdoor & Disclosure (`AuthEndpoints.cs:71, 91`)** — `/api/v1/auth/otp/send` returns `DevOtp` in every response regardless of environment, and `/api/v1/auth/otp/verify` accepts hardcoded master OTP `"123456"` in all environments.
2. **Cross-Tenant Quick-PIN Takeover (`StaffEndpoints.cs:285-291`)** — `POST /api/v1/staff/{userId}/quick-pin` queries `dbContext.Users` globally without checking whether `userId` belongs to the caller's shop (`tenantService.ShopId`). Any Manager/Owner of Shop A can overwrite the Quick PIN of Shop B's owner.
3. **Quick PIN Hashing Algorithm Mismatch (`StaffEndpoints.cs:291` vs `PasswordHasher.cs:9,17`)** — `StaffEndpoints` calls `BCrypt.Net.BCrypt.HashPassword(...)` directly while `AuthEndpoints` verifies via `IPasswordHasher.VerifyPassword` (`BCrypt.EnhancedVerify`). Every PIN created via the staff endpoint fails login.
4. **Fail-Open Multi-Tenant Query Filter (`ApplicationDbContext.cs:73-74`)** — `HasQueryFilter(e => !_currentTenantService.HasShopContext || e.ShopId == _currentTenantService.ShopId)` exposes **all tenants' data** whenever an authenticated request lacks a `shop_id` claim (e.g., pre-shop-registration tokens or misconfigured tokens).
5. **Missing Role-Based Authorization Across Business Modules** — Policies (`RequireShopOwner`, `RequireManagerOrAbove`, `RequireBillingAccess`, `RequireInventoryAccess`) are registered in `Program.cs` but only applied to `StaffEndpoints`. `BillingEndpoints`, `ProductEndpoints`, `CustomerEndpoints`, `SupplierAndPurchaseEndpoints`, `ExpenseAndReportEndpoints`, and `SyncEndpoints` only check `.RequireAuthorization()`.
6. **No Centralized Exception Handling Middleware (`Program.cs`)** — Domain exceptions (`InsufficientStockException`, `DomainException`, `EntityNotFoundException`) and database constraint violations bubble up as unhandled `500 Internal Server Error` responses.
7. **Sales Return Over-Refund & Duplicate ReturnNumber (`BillingEndpoints.cs:378-484`)** — Partial returns never aggregate previously returned quantities for an invoice, enabling infinite repeated returns/restocks of the same item. `ReturnNumber` is hardcoded as `RET-{InvoiceNumber}` (collisions on multiple partial returns).
8. **Missing Invoice Cancellation & Purchase Return Endpoints** — `SaleStatus.Cancelled` exists in the domain, and `UpdateSupplierRequest`, `PurchaseReturnItemInput`, and `PurchaseReturnRequest` DTOs are declared in `SupplierAndPurchaseEndpoints.cs`, but the endpoints are unimplemented.
9. **Financial & Accounting Bugs in Reports (`ExpenseAndReportEndpoints.cs`)** —
   - `Cancelled` sales are included in P&L, GST summary, and dashboard totals.
   - P&L subtracts tax-inclusive `SalesReturn.RefundAmount` from tax-exclusive `SubTotal - DiscountAmount`.
   - Purchases overwrite `Product.PurchasePrice` directly instead of computing Weighted Average Cost (WAC).
   - Checkout lacks credit-limit enforcement, negative discount/price/payment validation, and atomic DB transactions across multi-step `SaveChangesAsync()` calls.
10. **Offline Sync Data Loss (`SyncEndpoints.cs`)** — Offline sales omit `CustomerId`, `SalePayments`, Udhar ledger updates, inter-state customer state codes, `StockMovement.ReferenceId`, and `SaveChangesAsync()` inside `RecordSyncFailure`.
11. **Hardcoded Secrets & Unsafe Endpoints** —
    - Live `Fast2Sms:ApiKey` committed in `appsettings.json`.
    - Hardcoded JWT secret fallback in `Program.cs:17` and `TokenService.cs:29`.
    - Unauthenticated `/download/apk` endpoint with hardcoded Windows path `D:\shoperp\trailflow-app-release.apk`.
    - Plaintext OTP logged in `MultiGatewaySmsProvider.cs:136`.

### 2.2 Frontend (Flutter `trailflow_mobile`)
1. **Broken Stock Adjustment Endpoint (`api_constants.dart:26` vs `ProductEndpoints.cs:317`)** — Flutter calls `POST /api/v1/products/adjust-stock`, whereas the backend exposes `POST /api/v1/inventory/adjust` -> 100% 404 failure.
2. **Broken Credit / Udhar Billing (`billing_repository.dart:67-88`)** — Selecting `CREDIT` sends `payments: [{ paymentMode: 4, amount: totalAmount }]` without `customerId`, causing the backend to mark the sale as `Paid` with zero Udhar balance.
3. **Broken Idempotency Key Lifecycle (`billing_repository.dart:65`)** — A new `idempotencyKey` is generated on every `checkout()` invocation rather than per checkout attempt, defeating double-bill prevention on retries.
4. **Token Refresh Race & Storage Wipe (`api_client.dart:40-77`)** — Concurrent `401` responses trigger parallel `/auth/refresh` calls with the same refresh token, causing backend Token Family Breach Detection to revoke the user's entire session. Error fallback calls `clearAll()`, erasing the user's `custom_base_url`.
5. **No Auth Route Guard & Silent Error Swallowing** — `app_router.dart` has no redirect guard; `ProductRepository`, `DashboardRepository`, and `ReportsRepository` swallow all exceptions and return empty data, masking server/auth failures.
6. **Placeholder Settings & Hardcoded Defaults (`settings_screen.dart`, `api_constants.dart`)** — Dead `() {}` handlers for Printer, Invoice, Language, and Database tiles; hardcoded stale Cloudflare tunnel URL and IP addresses; hardcoded "Shop Owner" role label.

### 2.3 Database & Infrastructure
1. **Broken CI Pipeline (`.github/workflows/ci.yml`)** — References `TrailFlow.sln`, while the repo contains `TrailFlow.slnx`. Flutter analyze uses `|| true` and `flutter test` is absent.
2. **Unbounded In-Memory Reporting Queries** — All report endpoints materialize entire tables via `.ToListAsync()` with no SQL aggregation and no upper-bound date window.
3. **Missing Concurrency Control** — `Shop.NextInvoiceNumber` and `Product.CurrentStock` have no optimistic concurrency token or row-level lock, risking duplicate invoice numbers and lost stock updates under concurrent checkouts.
4. **Unused Redis & Unconfigured Health Probes** — `docker-compose.yml` provisions Redis 7 and maps Postgres to `5433:5432` while `appsettings.json` points to `5432`. `Dockerfile` has no `HEALTHCHECK`, and `/api/health` does not verify database connectivity.

