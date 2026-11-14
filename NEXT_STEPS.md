# TrailFlow Retail – Next Steps

## Immediate Next Actions (Phase 8 Execution)

1. **Implement Supplier & Purchase Management APIs (`TrailFlow.Api/Endpoints/SupplierAndPurchaseEndpoints.cs`)**:
   - `GET /api/v1/suppliers` & `POST /api/v1/suppliers` (Directory, contact, GSTIN, running payable balance).
   - `GET /api/v1/suppliers/{id}` (Details and recent transactions).
   - `POST /api/v1/purchases`:
     - Records incoming supplier bill.
     - Atomically increases product inventory (`AddStock`).
     - Inserts inbound `StockMovement` of type `Purchase`.
     - Updates product `PurchasePrice` (preserving accurate costs for COGS and gross profit calculations).
     - If unpaid balance remains, increments `supplier.CurrentBalance` and records credit entry in `SupplierLedger`.
   - `GET /api/v1/purchases` & `GET /api/v1/purchases/{id}`.
   - `POST /api/v1/suppliers/{id}/payments`:
     - Records payment disbursement to supplier (Cash, UPI, Bank Transfer).
     - Decrements `supplier.CurrentBalance` and records debit entry in `SupplierLedger`.
   - `POST /api/v1/purchases/{id}/return`:
     - Generates Debit Note.
     - Deducts stock from inventory with `PurchaseReturn` movement type.
     - Reduces supplier payable balance.

2. **Automated Unit & Integration Tests**:
   - Stock increment upon purchase receiving.
   - Purchase price updating.
   - Supplier ledger balance tracking.

3. **Proceed to Phase 9**:
   - Expenses & Financial Reports (P&L, COGS, Tax Reports).
