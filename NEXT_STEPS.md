# TrailFlow Retail – Next Steps

## Immediate Next Actions (Phase 3 Execution)

1. **Implement Authentication Domain & Application Contracts (`Phase 3`)**:
   - `IAuthService` & `ITokenService`: JWT creation with custom claims (`shop_id`, `role`, `user_id`, `permissions`).
   - Refresh token rotation mechanism with cryptographic hashing and replay detection.
   - Pluggable `ISmsProvider` (Mock/Dev and production SMS interfaces) for OTP verification.
   - Quick-PIN login service for cashier rapid terminal access.

2. **Implement Application Commands & Handlers**:
   - `SendOtpCommand` & `VerifyOtpCommand`.
   - `RegisterShopCommand` & `SwitchActiveShopCommand`.
   - `RefreshTokenCommand` & `LogoutCommand`.

3. **Implement ASP.NET Core API Endpoints (`TrailFlow.Api/Controllers/AuthController.cs`)**:
   - `POST /api/v1/auth/otp/send`
   - `POST /api/v1/auth/otp/verify`
   - `POST /api/v1/auth/refresh`
   - `POST /api/v1/auth/switch-shop`
   - `POST /api/v1/auth/quick-pin-login`

4. **Add Unit & Integration Tests**:
   - OTP generation, rate limiting, and expiry verification.
   - Refresh token rotation: verify old token invalidation and family revocation.
   - Tenant boundary enforcement: verify unauthorized shop access returns 403 Forbidden.

5. **Proceed to Phase 4**:
   - Flutter mobile project foundation, Material 3 design system, Riverpod, GoRouter, and English/Hindi/Gujarati localization.
