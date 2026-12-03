# TrailFlow Retail — System Architecture

**Pattern:** Clean Architecture Modular Monolith (.NET 8 LTS) + Cross-Platform Flutter Client  
**Database:** PostgreSQL 16+ (EF Core 8) with Shared-Schema Multi-Tenancy (`IShopScopedEntity`)

---

## 1. High-Level Architecture

```
┌────────────────────────────────────────────────────────────────────────┐
│                      Clients (Mobile / Web / POS)                      │
│  Flutter 3.x (trailflow_mobile) — Riverpod + GoRouter + Dio + Storage  │
└───────────────────────────────────┬────────────────────────────────────┘
                                    │ HTTPS / REST JSON (Bearer JWT)
                                    ▼
┌────────────────────────────────────────────────────────────────────────┐
│                       TrailFlow.Api (.NET 8 LTS)                       │
│  GlobalExceptionMiddleware -> SecurityHeaders -> CORS -> RateLimiter   │
│  -> JWT AuthN -> Role Policy AuthZ -> Minimal API Endpoint Modules     │
│  (Auth, Products, Billing, Customers, Suppliers/Purchases, Reports,    │
│   Sync, Staff)                                                         │
└───────────────────────────────────┬────────────────────────────────────┘
                                    │
                                    ▼
┌────────────────────────────────────────────────────────────────────────┐
│                        TrailFlow.Application                           │
│  Interfaces (IApplicationDbContext, ICurrentTenantService,             │
│  ITokenService, IPasswordHasher, ISmsProvider) + Pure Domain Services  │
│  (GstCalculationService, ThermalReceiptFormatter)                      │
└───────────────────────────────────┬────────────────────────────────────┘
                                    │
                                    ▼
┌────────────────────────────────────────────────────────────────────────┐
│                       TrailFlow.Infrastructure                         │
│  ApplicationDbContext (Global Tenant Query Filters + Auto Timestamps)  │
│  EntityConfigurations | TokenService | PasswordHasher (BCrypt WF-11)   │
│  CurrentTenantService | MultiGatewaySmsProvider                        │
└───────────────────────────────────┬────────────────────────────────────┘
                                    │
                                    ▼
┌────────────────────────────────────────────────────────────────────────┐
│                         PostgreSQL 16+ Database                        │
│  28 Normalized Tables | Composite Tenant Indexes | ACID Transactions   │
└────────────────────────────────────────────────────────────────────────┘
```

---

## 2. Architectural Principles & Target Improvements

1. **Fail-Closed Multi-Tenant Isolation**:
   - Every `IShopScopedEntity` is isolated via EF Core Global Query Filter requiring an active `ShopId` context.
   - Endpoints requiring shop scope reject requests lacking a valid `shop_id` claim before executing any query.
   - Identity endpoints (`AuthEndpoints`, `TokenService`) explicitly use `IgnoreQueryFilters()` only on scoped lookups where the user is switching/resolving memberships, paired with explicit `UserId` and `IsActive` predicates.

2. **Defense-in-Depth Security**:
   - Centralized RFC 7807 `ProblemDetails` global exception handler maps `DomainException` / `InsufficientStockException` / `EntityNotFoundException` / `UnauthorizedShopAccessException` cleanly without leaking stack traces.
   - Granular RBAC policies enforced at every endpoint (`Owner`, `Manager`, `Cashier`, `InventoryManager`).
   - Partitioned IP rate limiting + dedicated stricter rate limiting for OTP and Quick PIN auth endpoints.
   - Strict secrets hygiene: no hardcoded production JWT fallback or committed third-party API keys.

3. **Financial & Inventory Correctness**:
   - All monetary values use `decimal` (`NUMERIC(18,2)`) and quantities `NUMERIC(18,3)`.
   - Multi-write financial operations (Checkout, Sales Return, Invoice Cancellation, Purchase Ingestion, Purchase Return) execute inside atomic database transactions with single-commit `ReferenceId` linking.
   - Immutable double-entry `StockMovement`, `CustomerLedger`, and `SupplierLedger` audit trails.
   - Weighted Average Cost (WAC) on purchases for accurate COGS and Gross Profit reporting.

4. **Scalability Path**:
   - Stateless API instances ready for horizontal scaling behind a reverse proxy/load balancer.
   - Database-pushed SQL aggregations for P&L, GST Summary, Inventory Valuation, and Dashboard metrics.
   - Redis 7 provisioned in `docker-compose.yml` for future distributed rate limiting / cache invalidation once multi-instance scaling is needed.

