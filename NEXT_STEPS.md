# TrailFlow Retail – Next Steps

## Immediate Next Actions (Phase 10 Execution)

1. **Implement Backend Synchronization Endpoint (`POST /api/v1/sync/batch`)**:
   - Accepts durable outbox transaction batch from mobile devices.
   - Idempotent processing: Uses `ClientEntityId` and `SyncTransaction` tracking. If transaction was already applied, returns existing server status.
   - Handles transactions sequentially:
     - `Sale`: Verifies product availability, creates invoice, updates stock.
     - `Customer`: Syncs new/updated offline customers.
     - `StockAdjustment`: Records offline adjustments.
   - Detects multi-cashier stock exhaustion conflict:
     - If two cashiers work offline and sell the last item, checks shop setting `AllowNegativeStock`.
     - If allowed, applies sale, dips stock negative, and raises `OUT_OF_SYNC_RECONCILIATION_REQUIRED` warning.
     - If disallowed, returns `CONFLICT_STOCK_EXHAUSTED` requiring manager review without silently overwriting.
   - Returns list of applied transaction IDs, server timestamps, and server entity version maps.

2. **Implement Pull Sync Endpoint (`GET /api/v1/sync/pull`)**:
   - Accepts `sinceVersion` or `sinceUtc`.
   - Returns delta updates for Products, Categories, TaxRates, and Customers updated since the client's last sync checkpoint.

3. **Implement Mobile Local SQLite / Drift Sync Outbox Structure (`src/mobile/trailflow_mobile/lib/core/local_db/`)**:
   - Outbox table definition with `clientEntityId`, `entityType`, `action`, `payloadJson`, `status`, `retryCount`, `createdAt`.
   - Durable sync worker logic with exponential backoff on reconnect.

4. **Automated Unit & Integration Tests**:
   - Idempotent batch retry: Resubmitting identical batch returns successful applied status without duplicating transactions.
   - Multi-device offline conflict scenario: Two devices sell items offline concurrently.

5. **Proceed to Phase 11**:
   - Staff Management & Granular Permissions (Owner, Manager, Cashier, Inventory Manager) and audit logs.
