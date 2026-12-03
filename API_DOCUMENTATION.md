# TrailFlow Retail — API Documentation (v1)

**Base URL (Local Dev):** `http://localhost:5242/api/v1` (Swagger UI: `http://localhost:5242/swagger`)  
**Authentication:** `Authorization: Bearer <access_token>` (JWT HS256, 15-minute expiry; rotating 30-day refresh tokens)  
**Error Format:** RFC 7807 `ProblemDetails` / JSON `{ "error": "..." }`

---

## 1. System & Health
| Method | Endpoint | Auth | Description |
|---|---|---|---|
| `GET` | `/api/health` | Public | Service & PostgreSQL connectivity health status |

## 2. Authentication (`/api/v1/auth`)
| Method | Endpoint | Auth | Description |
|---|---|---|---|
| `POST` | `/api/v1/auth/otp/send` | Public (Strict Rate Limit) | Generate & dispatch 6-digit OTP |
| `POST` | `/api/v1/auth/otp/verify` | Public (Strict Rate Limit) | Verify OTP, issue access & refresh tokens |
| `POST` | `/api/v1/auth/quick-pin-login` | Public (Strict Rate Limit) | 4-digit POS terminal Quick PIN login |
| `POST` | `/api/v1/auth/refresh` | Public | Rotate refresh token (with breach-detection family revocation) |
| `POST` | `/api/v1/auth/logout` | Authenticated | Revoke current refresh token family |
| `POST` | `/api/v1/auth/shop/register` | Authenticated | Register a new shop & become `Owner` |
| `POST` | `/api/v1/auth/shop/switch` | Authenticated | Switch active shop context & issue scoped JWT |
| `GET` | `/api/v1/auth/me` | Authenticated | Current user profile & active shop memberships |

## 3. Products & Inventory (`/api/v1`)
| Method | Endpoint | Policy | Description |
|---|---|---|---|
| `GET` | `/api/v1/products` | Authenticated | Paginated product catalog (`search`, `categoryId`, `isLowStock`, `page`, `pageSize`) |
| `GET` | `/api/v1/products/{id}` | Authenticated | Product detail + 10 most recent stock movements |
| `POST` | `/api/v1/products` | `RequireInventoryAccess` | Create product + optional opening stock movement |
| `PUT` | `/api/v1/products/{id}` | `RequireInventoryAccess` | Update product metadata & pricing |
| `DELETE` | `/api/v1/products/{id}` | `RequireInventoryAccess` | Soft-archive product |
| `POST` | `/api/v1/inventory/adjust` | `RequireInventoryAccess` | Atomic double-entry stock adjustment (`AdjustmentUp`, `AdjustmentDown`, `DamagedGoods`) |
| `GET` | `/api/v1/inventory/movements` | Authenticated | Paginated immutable stock movement ledger |
| `GET` | `/api/v1/categories` | Authenticated | List active product categories |
| `POST` | `/api/v1/categories` | `RequireInventoryAccess` | Create product category |
| `GET` | `/api/v1/units` | Authenticated | List active measurement units |
| `GET` | `/api/v1/tax-rates` | Authenticated | List active GST tax slabs |

## 4. Billing & POS (`/api/v1/sales`)
| Method | Endpoint | Policy | Description |
|---|---|---|---|
| `POST` | `/api/v1/sales/checkout` | `RequireBillingAccess` | Atomic idempotent POS checkout with GST calculation, stock deduction, Udhar ledger, and 58mm/80mm thermal receipts |
| `GET` | `/api/v1/sales` | `RequireBillingAccess` | Paginated invoice history (`search`, `fromDate`, `toDate`, `customerId`) |
| `GET` | `/api/v1/sales/{id}` | `RequireBillingAccess` | Detailed invoice with line items & payments |
| `POST` | `/api/v1/sales/{id}/return` | `RequireBillingAccess` | Partial/full sales return with cumulative quantity validation, restocking, and Udhar credit reduction |
| `POST` | `/api/v1/sales/{id}/cancel` | `RequireManagerOrAbove` | Cancel an invoice, restock items, reverse Udhar balance, and record audit log |

## 5. Customers & Udhar (`/api/v1/customers`)
| Method | Endpoint | Policy | Description |
|---|---|---|---|
| `GET` | `/api/v1/customers` | `RequireBillingAccess` | Paginated customers (`search`, `hasOutstandingBalance`) |
| `GET` | `/api/v1/customers/{id}` | `RequireBillingAccess` | Customer detail + recent Udhar ledger |
| `POST` | `/api/v1/customers` | `RequireBillingAccess` | Create customer profile |
| `PUT` | `/api/v1/customers/{id}` | `RequireBillingAccess` | Update customer profile & credit limit |
| `DELETE` | `/api/v1/customers/{id}` | `RequireManagerOrAbove` | Soft-archive customer (blocked if `CurrentBalance > 0`) |
| `GET` | `/api/v1/customers/{id}/ledger` | `RequireBillingAccess` | Paginated customer Udhar ledger |
| `POST` | `/api/v1/customers/{id}/payments` | `RequireBillingAccess` | Record Udhar repayment |
| `GET` | `/api/v1/customers/{id}/whatsapp-reminder` | `RequireBillingAccess` | Generate pre-filled WhatsApp payment reminder deep link |

## 6. Suppliers & Purchases (`/api/v1`)
| Method | Endpoint | Policy | Description |
|---|---|---|---|
| `GET` | `/api/v1/suppliers` | `RequireInventoryAccess` | Paginated suppliers |
| `GET` | `/api/v1/suppliers/{id}` | `RequireInventoryAccess` | Supplier detail + recent payable ledger |
| `POST` | `/api/v1/suppliers` | `RequireInventoryAccess` | Create supplier |
| `PUT` | `/api/v1/suppliers/{id}` | `RequireInventoryAccess` | Update supplier |
| `DELETE` | `/api/v1/suppliers/{id}` | `RequireManagerOrAbove` | Soft-archive supplier (blocked if payable > 0) |
| `POST` | `/api/v1/purchases` | `RequireInventoryAccess` | Ingest supplier invoice, increment stock, update Weighted Average Cost, record payable ledger |
| `GET` | `/api/v1/purchases` | `RequireInventoryAccess` | Paginated purchase history |
| `GET` | `/api/v1/purchases/{id}` | `RequireInventoryAccess` | Purchase bill detail with line items & payments |
| `POST` | `/api/v1/purchases/{id}/return` | `RequireManagerOrAbove` | Purchase return / debit note with stock deduction & supplier payable reduction |
| `POST` | `/api/v1/suppliers/{id}/payments` | `RequireManagerOrAbove` | Disburse payment to supplier |
| `GET` | `/api/v1/suppliers/{id}/ledger` | `RequireInventoryAccess` | Paginated supplier payable ledger |

## 7. Expenses & Financial Reports (`/api/v1`)
| Method | Endpoint | Policy | Description |
|---|---|---|---|
| `GET` | `/api/v1/expenses/categories` | `RequireManagerOrAbove` | List active expense categories |
| `POST` | `/api/v1/expenses/categories` | `RequireManagerOrAbove` | Create expense category |
| `GET` | `/api/v1/expenses` | `RequireManagerOrAbove` | Paginated expenses |
| `POST` | `/api/v1/expenses` | `RequireManagerOrAbove` | Record operating expense |
| `GET` | `/api/v1/reports/profit-and-loss` | `RequireManagerOrAbove` | Accrual P&L (Gross Sales, Discounts, Returns, COGS, Operating Expenses, Net Profit) |
| `GET` | `/api/v1/reports/gst-summary` | `RequireManagerOrAbove` | GSTR-1 / GSTR-3B outward tax slab summary |
| `GET` | `/api/v1/reports/inventory-valuation` | `RequireInventoryAccess` | Active inventory cost vs retail valuation |
| `GET` | `/api/v1/reports/dashboard-summary` | Authenticated | Period KPI summary (`today`, `yesterday`, `7days`, `month`) |

## 8. Offline Sync (`/api/v1/sync`) & Staff (`/api/v1/staff`)
| Method | Endpoint | Policy | Description |
|---|---|---|---|
| `POST` | `/api/v1/sync/batch` | `RequireBillingAccess` | Idempotent offline transaction batch sync with stock conflict detection |
| `GET` | `/api/v1/sync/pull` | Authenticated | Delta sync pull (`sinceUtc`, `page`, `pageSize`) |
| `GET` | `/api/v1/staff` | `RequireManagerOrAbove` | List shop staff members |
| `POST` | `/api/v1/staff` | `RequireShopOwner` | Invite / activate staff member |
| `PUT` | `/api/v1/staff/{userId}/role` | `RequireShopOwner` | Update staff role/status (enforces sole-owner invariant) |
| `DELETE` | `/api/v1/staff/{userId}` | `RequireShopOwner` | Soft-revoke staff membership (enforces sole-owner invariant) |
| `POST` | `/api/v1/staff/{userId}/quick-pin` | `RequireManagerOrAbove` | Configure 4-digit Quick PIN (tenant-scoped to active shop) |
| `GET` | `/api/v1/staff/audit-logs` | `RequireManagerOrAbove` | Paginated shop audit log trail |

