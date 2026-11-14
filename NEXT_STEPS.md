# TrailFlow Retail – Next Steps

## Immediate Next Actions (Phase 11 Execution)

1. **Implement Staff Management & Permission Endpoints (`TrailFlow.Api/Endpoints/StaffEndpoints.cs`)**:
   - `GET /api/v1/staff`: List active and invited staff members with assigned roles (Owner, Manager, Cashier, InventoryManager).
   - `POST /api/v1/staff`: Invite/add staff member by mobile number, full name, and role.
   - `PUT /api/v1/staff/{userId}/role`: Update role. Restricted by authorization policy to `RequireShopOwner`.
   - `DELETE /api/v1/staff/{userId}`: Revoke staff access to shop. Prevent Owner from revoking their own ownership.
   - `POST /api/v1/staff/{userId}/quick-pin`: Configure/reset quick PIN for cashier fast terminal unlock.

2. **Implement Audit Logging Endpoint (`GET /api/v1/staff/audit-logs`)**:
   - Query audit log trail (price changes, manual stock overrides, sale cancellations) filtered by date and staff member.

3. **Automated Unit & Integration Tests**:
   - Owner can assign roles; Cashier is blocked from assigning roles (403 Forbidden).
   - Owner cannot revoke their own access.
   - Quick PIN setup and verification.

4. **Proceed to Phase 12**:
   - Security Hardening, Audit & Performance Optimization (Input validation, rate limiting, and database index verification).
