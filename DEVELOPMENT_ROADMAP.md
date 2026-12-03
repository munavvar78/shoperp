# TrailFlow Retail — Production Transformation Roadmap

Prioritized strictly by risk: **Security -> Data Integrity & Business Logic -> Integration -> Performance -> Testing -> DevOps**.

---

## Phase A: Critical Security Hardening (P0 — Immediate)
- [ ] **A1**: Harden `ApplicationDbContext` global tenant query filter to fail-closed (`HasShopContext && e.ShopId == ShopId`) and update auth/token queries to safely use explicit filters where no shop context exists yet.
- [ ] **A2**: Remove unconditional `DevOtp` disclosure and hardcoded `"123456"` master OTP in `AuthEndpoints.cs`; gate strictly behind Development environment + explicit config flag; mask OTP in `MultiGatewaySmsProvider` logs outside Development.
- [ ] **A3**: Fix Cross-Tenant Quick-PIN IDOR in `StaffEndpoints.cs` (`POST /api/v1/staff/{userId}/quick-pin`) by verifying active `ShopUsers` membership in `tenantService.ShopId`; replace raw `BCrypt.HashPassword` with injected `IPasswordHasher` so Quick PIN login actually works.
- [ ] **A4**: Enforce RBAC authorization policies (`RequireBillingAccess`, `RequireInventoryAccess`, `RequireManagerOrAbove`, `RequireShopOwner`) across all endpoint groups (`Billing`, `Products`, `Customers`, `Suppliers/Purchases`, `Expenses/Reports`, `Sync`).
- [ ] **A5**: Add sole-owner protection to `PUT /api/v1/staff/{userId}/role`, fix `AuditLog.UserId` to record acting user, and use `JsonSerializer.Serialize` for valid, injection-safe audit JSON.
- [ ] **A6**: Remove hardcoded live `Fast2Sms:ApiKey` from `appsettings.json`, enforce non-Development JWT secret validation (min 32 chars) in `Program.cs` & `TokenService.cs`, restrict `/download/apk` to Development/authenticated config path, and add strict rate-limiting policy on auth endpoints.
- [ ] **A7**: Harden `TokenService` (`User.IsActive` check, `DeviceId` validation, active-shop preservation via `RefreshToken` or membership check) and expose `POST /api/v1/auth/logout`.
- [ ] **A8**: Add centralized `GlobalExceptionMiddleware` returning RFC 7807 `ProblemDetails` for `DomainException`, `InsufficientStockException`, `EntityNotFoundException`, `UnauthorizedShopAccessException`, `BadHttpRequestException`, and unexpected errors.

## Phase B: Data Integrity & Core ERP Business Logic (P1)
- [ ] **B1**: Fix `BillingEndpoints`:
  - Validate non-negative prices, discounts, bill discount, positive payment amounts, and credit limit enforcement on Udhar sales.
  - Link `StockMovement.ReferenceId = sale.Id` before a single atomic transactional commit (eliminating double `SaveChangesAsync()`).
  - Fix `POST /api/v1/sales/{id}/return` to track cumulative previously returned quantities per product, generate unique return numbers (`RET-{Invoice}-{Seq}`), batch-load products (fix N+1), validate non-empty return items, and handle credit/payment status accurately.
  - Add `POST /api/v1/sales/{id}/cancel` (Manager/Owner only) to atomically cancel invoices, restock items with `StockMovement`, reverse customer Udhar ledger balance, and log an `AuditLog` entry.
- [ ] **B2**: Fix `ProductEndpoints` & `CustomerEndpoints`:
  - Validate non-negative prices/stock/credit limits and null-safe strings; verify shop-scoped foreign keys (`CategoryId`, `UnitId`, `TaxRateId`).
  - Reject null `ShopId` in `POST /categories`.
  - Add `GET /api/v1/units` and `GET /api/v1/tax-rates` (referenced by mobile client).
  - Reconcile `Customer` repayment ledger arithmetic so `CreditAmount` never exceeds actual balance reduction (or explicitly reject overpayment).
- [ ] **B3**: Fix `SupplierAndPurchaseEndpoints`:
  - Compute Weighted Average Cost (WAC) on purchase ingestion; validate non-negative costs/tax/payments; prevent duplicate `(SupplierId, PurchaseBillNumber)` per shop; commit atomically in one save/transaction.
  - Implement missing `PUT /api/v1/suppliers/{id}`, `DELETE /api/v1/suppliers/{id}`, `GET /api/v1/purchases/{id}`, and `POST /api/v1/purchases/{id}/return` endpoints.
- [ ] **B4**: Fix `ExpenseAndReportEndpoints`:
  - Exclude `SaleStatus.Cancelled` from P&L, GST Summary, and Dashboard metrics.
  - Fix P&L return deduction (separate tax-exclusive return amount & restocked COGS reversal) and include `CategoryName` in `ExpensesByCategory`.
  - Replace `FindAsync` with shop-scoped active lookup on `ExpenseCategories`.
- [ ] **B5**: Fix `SyncEndpoints`:
  - Set `Sale.CustomerId`, `Sale.Payments`, inter-state `customer.StateCode`, `CustomerLedger` updates, `StockMovement.ReferenceId`, and `PaymentStatus.Unpaid` on offline sales.
  - Handle missing products gracefully and persist `RecordSyncFailure` with clean change-tracker recovery.

## Phase C: Performance & Scalability Optimization (P1/P2)
- [ ] **C1**: Rewrite `profit-and-loss`, `gst-summary`, `inventory-valuation`, and `dashboard-summary` to use SQL-pushed aggregations (`SumAsync`, `CountAsync`, `GroupBy`) + `.AsNoTracking()` instead of materializing full tables into memory.
- [ ] **C2**: Add `.AsNoTracking()` across all read-only `GET` endpoints and batch-load existing `SyncTransactions` in `/sync/batch`.
- [ ] **C3**: Add pagination limits to `/sync/pull`.
- [ ] **C4**: Add missing database indexes & decimal precisions in `EntityConfigurations.cs`.

## Phase D: Frontend Integration & Quality Fixes (`trailflow_mobile`) (P1/P2)
- [ ] **D1**: Fix `CurrencyFormatter.formatQuantity` bug (currently failing `flutter test` with `'2.50 kg'` instead of `'2.5 kg'`).
- [ ] **D2**: Fix broken `ApiConstants.adjustStock` path (`/products/adjust-stock` -> `/inventory/adjust`) and default local URL handling.
- [ ] **D3**: Fix `ApiClient` 401 refresh concurrency race (single-flight lock + retry guard) and preserve `custom_base_url` on logout / token clear (`SecureStorageService.clearSession()`).
- [ ] **D4**: Fix `BillingRepository` Udhar/Credit checkout payload (pass `customerId` & omit cash payment for credit sales) and preserve caller-provided `idempotencyKey` for safe retries.
- [ ] **D5**: Fix `AuthRepository.logout()` to call backend `/auth/logout` before clearing local tokens; add auth route redirect guard in `app_router.dart`; fix `use_build_context_synchronously` warnings in `inventory_screen.dart`.

## Phase E: Automated Testing & DevOps Readiness (P1/P2)
- [ ] **E1**: Add comprehensive regression unit & security tests covering every critical bug fixed (fail-closed tenant filter, cross-tenant Quick PIN IDOR, Quick PIN hash compatibility, OTP bypass protection, cumulative sales returns, invoice cancellation, weighted average cost, cancelled sales excluded from reports, RBAC policies).
- [ ] **E2**: Fix `.github/workflows/ci.yml` (`TrailFlow.slnx`, strict `flutter analyze`, `flutter test`).
- [ ] **E3**: Enhance `/api/health` with real DB connectivity probe and add `HEALTHCHECK` to `Dockerfile`.

