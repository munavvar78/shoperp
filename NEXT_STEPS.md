# TrailFlow Retail – Next Steps

## Immediate Next Actions (Phase 5 Execution)

1. **Implement Product & Category Backend APIs (`TrailFlow.Api/Endpoints/ProductEndpoints.cs`)**:
   - `GET /api/v1/products` - paginated product list with search by name, SKU, or barcode, category filter, and low-stock filter.
   - `POST /api/v1/products` - create new product with barcode duplicate check per shop.
   - `PUT /api/v1/products/{id}` - update product details and prices.
   - `DELETE /api/v1/products/{id}` - archive product (soft delete).
   - `GET /api/v1/categories` & `POST /api/v1/categories`.

2. **Implement Double-Entry Inventory Adjustment API (`/api/v1/inventory/adjust`)**:
   - Record manual stock adjustment (AdjustmentUp, AdjustmentDown, DamagedGoods).
   - Require reason/notes.
   - Atomically insert record into `stock_movements` and update `products.current_stock`.
   - Never allow stock modification without an immutable stock movement entry.

3. **Bulk Product Import (CSV/Excel)**:
   - CSV parsing endpoint `POST /api/v1/products/import-csv` for rapid Kirana onboarding.

4. **Automated Unit & Integration Tests**:
   - Barcode duplication prevention within the same shop.
   - Cross-shop barcode allowance (Shop B can have the same manufacturer barcode as Shop A).
   - Concurrency tests on inventory adjustments.

5. **Proceed to Phase 6**:
   - Full POS Billing Engine, atomic checkout, idempotency locks, ESC/POS thermal printing, and WhatsApp PDF sharing.
