# TrailFlow Retail – Complete Retail Management & Billing System

[![CI/CD Pipeline](https://github.com/trailflow/trailflow-retail/actions/workflows/ci.yml/badge.svg)](https://github.com/trailflow/trailflow-retail/actions/workflows/ci.yml)
[![Target Platform](https://img.shields.io/badge/.NET-8.0%20LTS-blue.svg)](https://dotnet.microsoft.com/)
[![Mobile](https://img.shields.io/badge/Flutter-3.x-02569B.svg)](https://flutter.dev/)
[![Database](https://img.shields.io/badge/PostgreSQL-16-336791.svg)](https://www.postgresql.org/)
[![License](https://img.shields.io/badge/License-Proprietary-red.svg)](#)

A production-grade, offline-first retail billing, inventory management, and Khata (Udhar ledger) platform specifically engineered for small and medium-sized Indian shopkeepers (Kirana stores, medical shops, supermarkets, electronics, and apparel retailers).

---

## 🌟 Key Features

1. **Sub-Second Point-of-Sale (POS) Billing**:
   - Ultra-fast product search via Barcode scan, SKU, or Name.
   - Dual receipt formats: A4 GST Invoices and ESC/POS Thermal Receipts (58mm 32-col & 80mm 48-col).
   - Atomic checkout with idempotency key deduplication to prevent double charges on connection dropouts or double taps.

2. **Indian GST Tax Engine**:
   - Automated Intra-state (CGST 50% + SGST 50%) vs. Inter-state (IGST 100%) calculation based on Shop and Customer State Code.
   - Per-slab aggregation (0%, 5%, 12%, 18%, 28%) and Indian rupee round-off rounding logic.
   - GSTR-1 preparation summary endpoints.

3. **Strict Double-Entry Stock Movement Ledger**:
   - Inventory quantities are never mutated directly without writing an immutable `StockMovement` ledger entry.
   - Full movement auditing for Sales, Purchases, Sales Returns, Purchase Returns, Damaged Goods, and Adjustments.

4. **Customer Udhar (Credit) & Khata Management**:
   - Append-only balance tracking with credit limit safeguards.
   - One-tap WhatsApp payment reminder generation with deep-link payment URL formats.
   - Positive balance safeguards preventing deletion of debtors.

5. **Supplier Procurement & Cost Accounting**:
   - Purchase invoice ingestion updating inventory and weighted purchase costs.
   - True Cost of Goods Sold (COGS) vs Gross Profit vs Operating Expenses vs Estimated Net Profit calculation.

6. **Offline-First Synchronization Engine**:
   - Local Drift/SQLite schema on mobile with durable outbox queue.
   - Conflict detection and stock exhaustion reconciliation for multi-cashier offline scenarios.

7. **Multi-Tenant Security & Granular Staff Roles**:
   - EF Core Global Query Filter on all `IShopScopedEntity` types isolating tenant data at the query level.
   - Role-Based Access Control (Owner, Manager, Cashier, InventoryManager) with 4-digit POS terminal Quick PIN switching.
   - Token family breach detection on JWT refresh tokens.
   - IP-based rate limiting and enterprise security headers (CSP, HSTS, X-Content-Type-Options).

8. **Trilingual Indian Retail Localization**:
   - First-class localization support for **English**, **Hindi (हिन्दी)**, and **Gujarati (ગુજરાતી)**.

---

## 🏗️ System Architecture

```
d:/shoperp/
├── .github/workflows/ci.yml       # Automated GitHub Actions CI/CD pipeline
├── Dockerfile                     # Multi-stage production container build (.NET 8 LTS)
├── docker-compose.yml             # PostgreSQL 16 + Redis 7 local stack
├── src/
│   ├── backend/
│   │   ├── TrailFlow.Domain/      # 20+ Domain entities, Enums, and Value Objects
│   │   ├── TrailFlow.Application/ # Core interfaces, DTOs, and Business Services
│   │   ├── TrailFlow.Infrastructure/ # EF Core DbContext, PostgreSQL configs, Redis, Security
│   │   └── TrailFlow.Api/         # Minimal API Endpoints, Rate Limiter, Security Headers
│   └── mobile/
│       └── trailflow_mobile/      # Clean Architecture Flutter application with Riverpod & GoRouter
└── tests/
    └── backend/
        └── TrailFlow.UnitTests/   # Automated xUnit test suite (44/44 tests passing)
```

---

## 🚀 Getting Started

### Prerequisites
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- [Docker & Docker Compose](https://www.docker.com/)
- [Flutter SDK](https://docs.flutter.dev/get-started/install)

### 1. Run Backend Services (Docker Compose)
Start PostgreSQL and Redis locally:
```bash
docker compose up -d
```

### 2. Run Backend API
```bash
dotnet run --project src/backend/TrailFlow.Api/TrailFlow.Api.csproj
```
API Swagger documentation is accessible at: `https://localhost:7142/swagger` or `http://localhost:5242/swagger`.

### 3. Run Automated Tests
Execute the comprehensive automated test suite (44 tests covering GST, Idempotency, Udhar, Ledgers, Offline Sync, and Tenant Isolation):
```bash
dotnet test tests/backend/TrailFlow.UnitTests/TrailFlow.UnitTests.csproj
```

### 4. Run Mobile Client
```bash
cd src/mobile/trailflow_mobile
flutter pub get
flutter run
```

---

## 🔒 Security & Compliance
- **Tenant Isolation**: Handled via EF Core query filters guaranteeing zero cross-tenant query leaks.
- **PIN & Password Security**: Salted BCrypt hashing with work factor 11.
- **Refresh Token Invalidation**: Automatic token family invalidation if a revoked refresh token is presented.
- **HTTP Protection**: Strict Content-Security-Policy, HSTS, frame-ancestors deny, and IP rate limiting.

