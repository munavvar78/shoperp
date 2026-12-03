# TrailFlow Retail — Performance & Scalability Audit

**Audit Date:** 2026-12-02

---

## 1. Backend & Database Bottlenecks

| ID | Severity | Location | Issue | Impact at Scale (1,000+ shops / 1M+ rows) | Recommended Fix |
|---|---|---|---|---|---|
| **PERF-01** | **CRITICAL** | `ExpenseAndReportEndpoints.cs:164-343` | `profit-and-loss`, `gst-summary`, `inventory-valuation`, and `dashboard-summary` load full entity graphs (`.Include(s => s.Items).Include(s => s.Payments).ToListAsync()`) into app memory before aggregating with LINQ-to-Objects. | OOM crashes, multi-second GC pauses, massive network I/O from PostgreSQL. | Push aggregations (`SumAsync`, `CountAsync`, `GroupBy`) directly to SQL via EF Core projections; use `AsNoTracking()` on all read-only queries. |
| **PERF-02** | **HIGH** | All `GET` endpoints across `ProductEndpoints`, `BillingEndpoints`, `CustomerEndpoints`, `SupplierAndPurchaseEndpoints`, `ExpenseAndReportEndpoints`, `StaffEndpoints` | Read-only queries omit `.AsNoTracking()`. | Unnecessary EF Core change-tracker memory overhead and snapshot cost on every list/report request. | Add `.AsNoTracking()` to all read-only queries. |
| **PERF-03** | **HIGH** | `BillingEndpoints.cs:235-244`, `ProductEndpoints.cs:232-250`, `SupplierAndPurchaseEndpoints.cs:306-314` | Multiple sequential `SaveChangesAsync()` round trips within a single business write operation without a transaction. | Extra DB round trips, partial writes on crash, and unlinked `ReferenceId` values. | Pre-generate `Guid` primary keys (already initialized in `BaseEntity`) so `ReferenceId = sale.Id` can be set before a **single** transactional `SaveChangesAsync()`. |
| **PERF-04** | **HIGH** | `ProductEndpoints.cs:81-86`, `CustomerEndpoints.cs:54-56`, `SupplierAndPurchaseEndpoints.cs:76-78` | Case-insensitive search uses `.ToLower().Contains(s)`, which prevents PostgreSQL B-tree index usage and causes sequential scans. | Degrades linearly with product/customer count. | Use PostgreSQL `EF.Functions.ILike` (with trigram/GIN index migration planned) or exact-match fast path for barcode scans (`p.Barcode == s`). |
| **PERF-05** | **HIGH** | `SyncEndpoints.cs:64-294` | Executes per-item `FirstOrDefaultAsync` and `SaveChangesAsync` inside loop (N+1 queries per batch). | High latency on offline sync batches with 50–200 transactions. | Pre-load existing `SyncTransactions` for the batch's `ClientEntityId` set in one query; pre-load referenced products/customers where possible. |
| **PERF-06** | **MEDIUM** | `SyncEndpoints.cs:307-353` | `/sync/pull` returns all modified products and customers without pagination or `limit`. | Huge JSON payloads for shops with 10,000+ SKUs. | Add `limit` / cursor pagination (`page`, `pageSize`, `hasMore`). |
| **PERF-07** | **MEDIUM** | `BillingEndpoints.cs:423` | `POST /sales/{id}/return` queries `context.Products.FindAsync(rItem.ProductId)` inside a `foreach` loop (N+1 DB round trips). | Slow multi-line returns. | Batch-load products with `Where(p => productIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id)`. |
| **PERF-08** | **MEDIUM** | `EntityConfigurations.cs` | Missing composite indexes for common filter patterns: `(ShopId, IsActive, CurrentStock)`, `(ShopId, Status, CreatedAtUtc)` on `Sales`, `(ShopId, SaleId)` on `SalesReturns`, `(ShopId, SupplierId)` on `Purchases`, `(ShopId, UserId)` unique index on `ShopUsers`. | Slower low-stock alerts, active-sale reporting, and return lookups. | Add missing composite indexes in `EntityConfigurations.cs` and a clean additive EF Core migration. |

---

## 2. Frontend Performance Bottlenecks (`trailflow_mobile`)

| ID | Severity | Location | Issue | Recommended Fix |
|---|---|---|---|---|
| **FE-PERF-01** | **MEDIUM** | `inventory_screen.dart:350-368` | Search triggers only on `onSubmitted` with no debounced live search; no pagination beyond first 100 items. | Add 300ms debounced search and load-more pagination. |
| **FE-PERF-02** | **MEDIUM** | `billing_screen.dart:28-47, 55-58` | Calls `getProducts()` on screen init AND again every time "Add Item" sheet opens, AND auto-adds top 2 products into every empty cart unexpectedly. | Cache product catalog in screen/provider with explicit refresh; start with an empty cart unless user adds items. |
| **FE-PERF-03** | **MEDIUM** | `api_client.dart:27-39` | Reads `secureStorage.getBaseUrl()` and `getAccessToken()` on every HTTP request without in-memory caching, and lacks refresh mutex. | Add single-flight refresh lock (Completer) so concurrent 401s share one refresh call. |

