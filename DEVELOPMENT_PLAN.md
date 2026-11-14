# TrailFlow Retail – Complete Development Plan & Execution Roadmap

This document outlines the 14-phase engineering roadmap for TrailFlow Retail. Development progresses sequentially through these phases with strict verification, test coverage, and documentation at every milestone.

---

## Phase Breakdown

### Phase 1: Product Architecture, Specifications & Requirements
- **Goal:** Establish system architecture, database models, API contracts, sync protocol, and tracking files.
- **Deliverables:**
  - `ARCHITECTURE.md`
  - `DEVELOPMENT_PLAN.md`
  - `TASK_TRACKER.md`
  - `DEVELOPMENT_LOG.md`
  - `CURRENT_PROGRESS.md`
  - `NEXT_STEPS.md`
  - `KNOWN_ISSUES.md`
  - Project directory structure & initial git commit.

---

### Phase 2: Database Schema & Backend Foundation
- **Goal:** Set up ASP.NET Core Clean Architecture solution, Entity Framework Core with PostgreSQL, entities, configurations, global query filters for multi-tenancy, and initial EF migration.
- **Deliverables:**
  - Solution structure: `TrailFlow.Domain`, `TrailFlow.Application`, `TrailFlow.Infrastructure`, `TrailFlow.Api`, `TrailFlow.Tests`.
  - Core domain entities: `Shop`, `User`, `ShopUser`, `Product`, `Category`, `Unit`, `TaxRate`, `Inventory`, `StockMovement`, `Customer`, `Supplier`, `Sale`, `SaleItem`, `SalePayment`, `CustomerLedger`, `Expense`, `SyncTransaction`, etc.
  - EF Core `ApplicationDbContext` with `ShopId` tenant filtering and audited base entities.
  - Docker Compose for PostgreSQL 16 and Redis.
  - Initial database migration scripts.
  - Automated tests for tenant isolation and database invariants.

---

### Phase 3: Authentication, Authorization & Multi-Shop Architecture
- **Goal:** Secure multi-tenant authentication system with OTP verification, JWT access tokens, refresh token rotation, and RBAC/PBAC.
- **Deliverables:**
  - Phone + OTP registration & login service (with pluggable SMS provider interface: Mock/Dev and Production SMS).
  - Quick-PIN login for cashier fast-switching.
  - JWT generation with embedded claims (`userId`, `shopId`, `role`, `permissions`).
  - Refresh token rotation with breach detection (family invalidation).
  - Shop onboarding workflow (Shop name, business type, GSTIN, invoice prefix).
  - Role-based and Permission-based authorization middleware/handlers.
  - Unit and integration tests for auth, token refresh, and tenant isolation.

---

### Phase 4: Flutter Project Foundation & Design System
- **Goal:** Initialize Flutter clean-architecture app with Material 3 design system, Riverpod state management, GoRouter navigation, theme switching, and localization foundation.
- **Deliverables:**
  - Flutter app structure with feature-first organization: `core/`, `features/auth/`, `features/dashboard/`, `features/billing/`, `features/products/`, `features/inventory/`, `features/customers/`, `features/reports/`, `features/settings/`.
  - Design tokens: Colors (Indian retail friendly, accessible contrast), typography, elevation, spacing.
  - Light and Dark Material 3 themes.
  - Bottom navigation bar: Home, Billing (prominent), Inventory, Reports, More.
  - Localization setup: English (en), Hindi (hi), Gujarati (gu).
  - Secure storage wrapper, Dio HTTP client with JWT interceptor and retry handler.
  - Widget & navigation tests.

---

### Phase 5: Product & Inventory Management
- **Goal:** Complete catalog and double-entry stock movement tracking on both backend and mobile.
- **Deliverables:**
  - Product CRUD APIs with barcode, SKU, category, brand, HSN code, tax rate, and pricing tiers (Purchase price, Selling price, MRP).
  - Barcode scanning integration (camera-based barcode scanner & manual entry).
  - Duplicate barcode prevention per shop.
  - Stock movement ledger: strict double-entry tracking (SALE, PURCHASE, SALE_RETURN, PURCHASE_RETURN, ADJUSTMENT, DAMAGE).
  - Low-stock alerts and expiry monitoring.
  - Bulk product import via CSV/Excel parser.
  - Unit and integration tests for stock transactions, locking, and concurrency.

---

### Phase 6: Billing & POS Engine (Sub-Second Invoicing)
- **Goal:** Ultra-fast POS billing workflow, automated GST computation, thermal printing, and PDF export.
- **Deliverables:**
  - Rapid cart interface (quick product search, camera barcode scan, quantity tap adjustments).
  - Automatic GST calculation engine: Intra-state (CGST + SGST) vs. Inter-state (IGST).
  - Item-level and bill-level discounts, round-off calculation.
  - Multi-mode payment support: Cash, UPI (with on-screen dynamic QR code), Card, Split, and Udhar (Credit).
  - Atomic sale finalization (idempotent submission, product stock decrement, ledger entry).
  - Professional invoice generation: GST Tax Invoice, Bill of Supply, Non-GST Retail Receipt.
  - Bluetooth & Network Thermal Printer engine (ESC/POS 58mm & 80mm).
  - Direct PDF sharing via WhatsApp / Android share sheet.
  - Automated tests for edge cases: duplicate taps, double payments, race conditions.

---

### Phase 7: Customer & Udhar (Credit Ledger) Management
- **Goal:** Customer database, credit limits, Udhar ledger, payment recording, and WhatsApp payment reminders.
- **Deliverables:**
  - Customer directory with search, contact details, and optional GSTIN.
  - Udhar ledger: Append-only balance tracking for credit sales and partial/full repayments.
  - Credit limit alerts when billing.
  - WhatsApp payment reminder message generator with invoice summary and UPI payment link.
  - Customer statement export (PDF).
  - Unit & integration tests for ledger balance integrity.

---

### Phase 8: Supplier & Purchase Management
- **Goal:** Supplier directory, purchase orders, purchase bills, and inventory cost tracking.
- **Deliverables:**
  - Supplier CRUD and supplier ledger.
  - Purchase bill recording (updating stock and updating purchase unit costs).
  - Purchase returns (adjusting stock downwards and generating supplier debit note).
  - Supplier outstanding balance tracking and payment disbursement logging.
  - Tests for purchase receiving and stock cost preservation.

---

### Phase 9: Expenses & Financial Reports (P&L, COGS, Tax Reports)
- **Goal:** Operating expense logging and financial accounting analytics.
- **Deliverables:**
  - Expense tracker with categories (Rent, Electricity, Salary, Transport, Maintenance, Packaging, Miscellaneous).
  - Profit and Loss report:
    - Net Revenue (Gross sales minus discounts minus returns)
    - Cost of Goods Sold (COGS based on purchase costs)
    - Gross Profit = Net Revenue - COGS
    - Operating Expenses
    - Estimated Net Profit = Gross Profit - Operating Expenses
  - Sales summary reports (Daily, Weekly, Monthly, Annual, Product-wise, Category-wise).
  - GST summary report (Taxable turnover, CGST, SGST, IGST collected for GSTR-1/GSTR-3B preparation).
  - Export to PDF and Excel/CSV.

---

### Phase 10: Offline-First Functionality & Synchronization Engine
- **Goal:** Robust local SQLite/Drift database, durable outbox sync queue, and conflict resolution.
- **Deliverables:**
  - Drift SQLite database on mobile containing products, customers, tax rates, sales outbox, and stock snapshots.
  - Offline billing: Instant invoice creation and local stock adjustment without internet.
  - Durable Outbox Sync Queue: FIFO batching with exponential backoff on network reconnect.
  - Backend idempotent sync endpoint (`/api/v1/sync/batch`) verifying unique transaction UUIDs.
  - Multi-cashier conflict resolution strategy and offline out-of-sync warnings.
  - Automated tests simulating network loss during checkout and sync retries.

---

### Phase 11: Staff Management & Granular Permissions
- **Goal:** Multi-user staff access control per shop with audit logging.
- **Deliverables:**
  - Staff invitation and management (Owner, Manager, Cashier, Inventory Manager).
  - Granular permission enforcement on both backend APIs and mobile UI components (hiding purchase prices and profit metrics from Cashiers).
  - Centralized audit log tracking all sensitive actions (price adjustments, cancellations, manual stock overrides).
  - Security and authorization test suite.

---

### Phase 12: Security Hardening, Audit & Performance Optimization
- **Goal:** Production-grade security verification, vulnerability scanning, and performance benchmarking.
- **Deliverables:**
  - SQL injection prevention, strict DTO model binding, and FluentValidation.
  - API rate-limiting via Redis / ASP.NET Core rate limiter.
  - Secure storage validation for mobile credentials.
  - Database indexing optimization (composite indexes on `(ShopId, CreatedAtUtc)`, `(ShopId, Barcode)`, etc.).
  - Benchmark sub-second billing response times.

---

### Phase 13: UI/UX Polishing & Localization (English, Hindi, Gujarati)
- **Goal:** Flawless visual finish, accessibility, touch-friendly UI for shopkeepers, and full translation.
- **Deliverables:**
  - Gujarati and Hindi localization strings (`arb` files and localization delegates).
  - Number & Currency formatters (Indian Numbering System: e.g. ₹1,23,456.78).
  - High-contrast touch buttons, clear feedback dialogs, empty states, and shimmer loading skeletons.
  - UI regression and accessibility testing.

---

### Phase 14: Deployment Readiness, Docker, CI/CD & Final Verification
- **Goal:** Production containerization, AWS/cloud deployment configs, CI/CD workflows, and comprehensive documentation.
- **Deliverables:**
  - Multi-stage Dockerfile for ASP.NET Core Web API.
  - `docker-compose.yml` with API, PostgreSQL, Redis, and health checks.
  - GitHub Actions CI/CD pipeline for backend tests, builds, and Flutter test checks.
  - Comprehensive user and developer documentation (`README.md`, API specs, operational runbooks).
  - Verification checkpoint report.

