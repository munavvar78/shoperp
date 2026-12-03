# TrailFlow Retail — Autonomous Engineering Progress Tracker

**Last Updated:** 2026-12-02  
**Current Verification State:**
- **Backend Automated Tests:** `53 / 53` passing (`0` failed, `0` skipped)
- **Flutter Automated Tests:** `4 / 4` passing (`0` failed)
- **Flutter Static Analysis:** `0` errors, `0` warnings
- **Live Backend API + PostgreSQL 18:** Running & Verified Healthy (`http://localhost:5242/api/health`)

---

## Audit & Documentation Phase (COMPLETE)
- [x] Full repository inspection (Backend Domain/Application/Infrastructure/Api, Database, Flutter Mobile/Web, Docker, CI/CD)
- [x] `PROJECT_AUDIT.md`
- [x] `SYSTEM_ARCHITECTURE.md`
- [x] `DEVELOPMENT_ROADMAP.md`
- [x] `SECURITY_AUDIT.md`
- [x] `PERFORMANCE_AUDIT.md`
- [x] `API_DOCUMENTATION.md`
- [x] `DATABASE_ARCHITECTURE.md`
- [x] `PROGRESS_TRACKER.md`
- [x] `AUTONOMOUS_HANDOFF.md`

---

## Completed Implementation Tasks

### Phase A: Critical Security Hardening (COMPLETE)
- [x] **A1**: Hardened `ApplicationDbContext` global tenant query filter to fail-closed (`HasShopContext && e.ShopId == ShopId`) + added `RequireShopContextEndpointFilter` to all shop-scoped route groups + updated auth/token queries with explicit `IgnoreQueryFilters()` and strict `UserId` predicates.
- [x] **A2**: Gated `DevOtp` disclosure and master OTP `"123456"` strictly to `Development` + `Auth:EnableDevOtpBypass=true`; fixed RNG upper bound (`1000000`); masked OTP in `MultiGatewaySmsProvider` logs outside Development.
- [x] **A3**: Fixed Cross-Tenant Quick-PIN IDOR in `StaffEndpoints.cs` (`POST /api/v1/staff/{userId}/quick-pin`) by verifying active `ShopUsers` membership in caller's `ShopId`; unified BCrypt hashing via `IPasswordHasher` so Quick PIN login works end-to-end.
- [x] **A4**: Enforced granular RBAC policies (`RequireBillingAccess`, `RequireInventoryAccess`, `RequireManagerOrAbove`, `RequireShopOwner`) across all 8 endpoint modules.
- [x] **A5**: Added sole-owner protection to `PUT /api/v1/staff/{userId}/role`, recorded acting user (`tenantService.UserId`) in `AuditLog`, and serialized audit payloads with `JsonSerializer.Serialize`.
- [x] **A6**: Removed committed live `Fast2Sms:ApiKey` from `appsettings.json`, enforced fail-fast JWT secret validation (>= 32 chars) in `Program.cs` & `TokenService.cs`, protected `/download/apk` with authorization & config path, and added strict `"auth-strict"` rate-limiting policy (10 req/min/IP) + Quick PIN lockout.
- [x] **A7**: Hardened `TokenService.RotateRefreshTokenAsync` (`User.IsActive`, `DeviceId` validation, null checks) and added `POST /api/v1/auth/logout`.
- [x] **A8**: Added `GlobalExceptionMiddleware` returning RFC 7807 `ProblemDetails` for domain, concurrency, and database exceptions without leaking production stack traces.

### Phase B: Data Integrity & Business Logic (COMPLETE)
- [x] **B1**: `BillingEndpoints` — validated prices/discounts/payments, enforced customer credit limit on Udhar sales, consolidated checkout to a single atomic transactional commit with pre-linked `ReferenceId`, fixed cumulative partial returns & unique return numbering (`RET-{Invoice}-{Seq}`), eliminated return N+1 query, and implemented `POST /api/v1/sales/{id}/cancel`.
- [x] **B2**: `ProductEndpoints` & `CustomerEndpoints` — validated non-negative monetary/stock fields, verified shop-scoped foreign keys (`CategoryId`, `UnitId`, `TaxRateId`), added `GET /api/v1/units` and `GET /api/v1/tax-rates`, enforced exact double-entry Udhar repayment reconciliation, and normalized Indian WhatsApp numbers.
- [x] **B3**: `SupplierAndPurchaseEndpoints` — implemented Weighted Average Cost (WAC), duplicate bill prevention, atomic transactional commit, `PUT /api/v1/suppliers/{id}`, `DELETE /api/v1/suppliers/{id}`, `GET /api/v1/purchases/{id}`, `POST /api/v1/purchases/{id}/return`, and payable disbursement reconciliation.
- [x] **B4**: `ExpenseAndReportEndpoints` — excluded `SaleStatus.Cancelled` from P&L, GST Summary, and Dashboard metrics; replaced `FindAsync` with shop-scoped active lookup; added `CategoryName` to `ExpensesByCategory`.
- [x] **B5**: `SyncEndpoints` — fixed offline sale customer/state-code/payment/Udhar ledger/ReferenceId parity, validated missing products & negative values, persisted `RecordSyncFailureAsync`, and rejected unknown `EntityType`.

### Phase C: Performance & Scalability (COMPLETE — Migration Pending Approval/Apply)
- [x] **C1**: Rewrote P&L, GST Summary, Inventory Valuation, and Dashboard Summary to execute SQL-pushed aggregations (`SumAsync`, `CountAsync`, `GroupBy`) instead of full-table `.ToListAsync()` materialization.
- [x] **C2**: Added `.AsNoTracking()` across read-only queries and batch-loaded `SyncTransactions` in `/sync/batch`.
- [x] **C3**: Added pagination (`page`, `pageSize`, `hasMore`) to `/sync/pull`.
- [x] **C4**: Added missing unique indexes & decimal precisions in `EntityConfigurations.cs`. *(Note: Additive EF Core migration should be generated & reviewed before applying to production DB — see `AUTONOMOUS_HANDOFF.md`.)*

### Phase D: Frontend Integration & Quality (`trailflow_mobile`) (COMPLETE — Core Fixes)
- [x] **D1**: Fixed `CurrencyFormatter.formatQuantity` regex (`2.5 kg` vs `2.50 kg` — all 4 Flutter tests now pass).
- [x] **D2**: Fixed `ApiConstants.adjustStock` (`/products/adjust-stock` -> `/inventory/adjust`), added `logout`, replaced stale Cloudflare URL with `localDesktopBaseUrl`.
- [x] **D3**: Fixed `ApiClient` concurrent 401 refresh race (single-flight `Completer` lock + retry guard) and preserved `custom_base_url` via `SecureStorageService.clearSession()`.
- [x] **D4**: Fixed `BillingRepository` Udhar/Credit checkout payload (`payments: []` + `customerId`) and stable per-checkout `idempotencyKey` in `BillingScreen`.
- [x] **D5**: Wired `AuthRepository.logout()` to backend `/api/v1/auth/logout`, fixed `SettingsScreen` dynamic role & dead tiles, and resolved `use_build_context_synchronously` warnings in `InventoryScreen`.

### Phase E: Testing & DevOps (COMPLETE)
- [x] **E1**: Added 9 new security, financial, and middleware regression tests in `ProductionHardeningRegressionTests.cs` (53/53 passing).
- [x] **E2**: Fixed `.github/workflows/ci.yml` (`TrailFlow.slnx`, strict `flutter analyze`, added `flutter test`).
- [x] **E3**: Upgraded `/api/health` with live PostgreSQL `CanConnectAsync()` check and added `HEALTHCHECK` to `Dockerfile`.

---

## Remaining / Next-Phase Backlog (P2/P3)
- [ ] Generate & apply additive EF Core migration for new `EntityConfigurations.cs` indexes (`Users(PhoneNumber)`, `ShopUsers(ShopId, UserId)`, `Purchases(ShopId, SupplierId, PurchaseBillNumber)`, `SalesReturns(ShopId, ReturnNumber)`) after verifying existing database has no duplicate rows.
- [ ] Add PostgreSQL optimistic concurrency (`xmin` / row-level `FOR UPDATE`) on `Shop.NextInvoiceNumber` and `Product.CurrentStock` for high-concurrency multi-cashier billing.
- [ ] Add `WebApplicationFactory<Program>` HTTP integration tests covering end-to-end RBAC 403 enforcement across roles (`Cashier` vs `InventoryManager` vs `Manager` vs `Owner`).
- [ ] Add Customer Khata / Udhar selection UI & Suppliers/Purchases screens in `trailflow_mobile`, plus auth redirect guard in `app_router.dart` with test-friendly mockable storage.
- [ ] Replace `withOpacity` deprecation infos and `package:flutter/material.dart` Flutter 3.47+ deprecation infos across Flutter screens.
- [ ] Rotate the previously committed `Fast2Sms:ApiKey` in the Fast2SMS dashboard (was present in prior git history).
