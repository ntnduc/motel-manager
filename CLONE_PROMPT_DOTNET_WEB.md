# PROMPT — Build "Home Tour Web" (.NET backend + Web frontend) — Demo v1

> Paste this whole file to an AI coding agent as the project brief.
> Source of truth: the existing NestJS + React Native project "Home Tour" (rental / boarding-house management).
> Goal: a NEW project with the SAME business domain and rules, rebuilt on **.NET** with a **web-only** client (no mobile).
> **v1 scope = single-landlord demo**: each user manages only the buildings they created. No staff, no roles/permission matrix, no OTP.
> All user-facing text and error messages are **Vietnamese**. Code comments in English.

---

## 0. Instructions to the agent

1. Read the whole brief before generating code. Build in the phase order of §12. How to split the work across models: §13.
2. Business rules in §5–§8 are **mandatory**: reproduce them exactly (status machines, money math, validation messages).
3. §11 lists gaps/bugs of the original system. **Do NOT copy them**; implement the "Fix in clone" column.
4. Keep field names identical between backend DTOs and frontend types (camelCase JSON).
5. Every multi-entity write runs in **one DB transaction**. Status-changing writes on an invoice/contract take a **row lock** (`SELECT … FOR UPDATE`) to stop double submits.
6. Money: `decimal(15,2)`, round with a single helper `RoundMoney(x) = Math.Round(x, 0, MidpointRounding.AwayFromZero)` (VND, no decimals shown). Dates: business dates are `DateOnly` (date columns); compare by **day** in timezone `Asia/Ho_Chi_Minh`. Inject an `IClock` so rules and jobs are testable.
7. This is a **demo**: unit-test only the pure rule functions listed in §12. No integration-test suite required.

---

## 1. Tech stack

### Backend
- .NET 8, ASP.NET Core Web API (controllers). Layers: `Domain` (entities, enums, pure rules) · `Application` (services, DTOs, validators) · `Infrastructure` (EF Core, PostgreSQL, file storage, jobs) · `Api` (controllers, middleware, auth).
- EF Core 8 + Npgsql (PostgreSQL), code-first migrations. UUID PKs.
- FluentValidation, Swagger at `/swagger`, Serilog.
- Auth: username + password, JWT bearer (access + refresh). Password hashing: ASP.NET Core `PasswordHasher<T>` (PBKDF2) or BCrypt.
- Background job: `BackgroundService` + Cronos (§8.4). No Hangfire needed for the demo.
- Tests: xUnit + FluentAssertions (pure functions only).

### Frontend (web)
- React 18 + TypeScript + Vite, React Router, TanStack Query, React Hook Form + Zod, **shadcn/ui + Tailwind CSS**. Vietnamese locale, VND format `1.234.567 đ`, date `dd/MM/yyyy`.
- Responsive desktop-first layout: sidebar (Trang chủ, Tài sản, Phòng, Hợp đồng, Hóa đơn, Khách thuê, Báo cáo, Hồ sơ), top bar with a **property selector** (global filter).

---

## 2. Cross-cutting API conventions

- Base path `/api/...`. All endpoints require auth unless marked **[Anonymous]**.
- **Response envelope** for every response (success and error):
  ```json
  { "code": 0, "success": true, "message": "Success", "data": { ... }, "errors": null }
  ```
  Error codes: `0 SUCCESS, 1001 VALIDATION_ERROR, 1002 BUSINESS_ERROR, 1003 UNAUTHORIZED, 1004 FORBIDDEN, 1005 NOT_FOUND, 1500 SERVER_ERROR`. Implement with a result filter plus a global exception middleware that maps domain exceptions to HTTP status (400/401/403/404/409/500) and the envelope. `errors` may carry structured data (e.g. the unpaid-invoice list in §6.5).
- **Paging**: `GET` list endpoints accept `limit`, `offset`, `globalKey` (free-text search), `filters[<field>]=value` (equality), `sort[<field>]=ASC|DESC`. Return `{ items, total, limit, offset }`.
- **Generic update** `PUT /api/<resource>` takes `id` in the **body**.
- **Combo** endpoints return `[{ label, value, extra? }]` for dropdowns.
- **Audit**: every entity has `id, createdBy, updatedBy, createdAt, updatedAt`, auto-filled from the current user (EF `SaveChanges` interceptor).
- **Ownership scoping (the only authorization rule in v1)**: a user can read and write only data under properties where `properties.ownerId = currentUserId`. Apply it as an EF Core **global query filter** on Property, Room, Contract, ContractClient, ContractService, Invoice, InvoiceItem, Payment, Client and FileCollection (child tables carry `propertyId` or `ownerId`). Any id outside the user's scope returns 404 `"Không tìm thấy dữ liệu!"`; an explicit foreign `propertyId` filter returns 403 `"Bạn không có quyền truy cập tài sản này"`.
- Tenant phone normalization (Client only): strip non-digits; `0xxxxxxxxx` becomes `+84xxxxxxxxx`; `84…` becomes `+84…`; otherwise prefix `+84`.

---

## 3. Domain model (tables)

Base columns on all tables: `id uuid, createdBy, updatedBy, createdAt, updatedAt`.

| Entity | Key fields |
|---|---|
| **User** `users` | username (unique, 4–50 chars, `^[a-zA-Z0-9._-]+$`), passwordHash, fullName, email? (unique if set), phone? (unique if set), isActive (default true), avatarFileId? |
| **RefreshToken** `refresh_tokens` | userId, tokenHash, expiresAt, revokedAt?, replacedByTokenId? |
| **Property** `properties` | ownerId → User, name, address, provinceCode, districtCode, wardCode, latitude?, longitude?, defaultRoomRent (default 0), numberFloor?, totalRoom, paymentDate (1..31, default 5) |
| **Service** `services` (catalog) | name, nameSlug (accent-stripped, auto), calculationMethod, icon, defaultUnitName, isDefaultSelected, isActive, price, ownerId? (null = system default, set = custom service of a user) |
| **PropertyService** | propertyId, serviceId, name, price, calculationMethod; unique(propertyId, serviceId) |
| **Room** `rooms` | propertyId, name, area?, rentAmount, maxOccupancy?, status (RoomStatus), floor?, defaultDepositAmount, defaultPaymentDueDay, description?, isPrepaidRoom (default true), imageCollectionId? |
| **Client** `clients` (tenant person) | ownerId, fullName, phoneNumber, email?, idCardNumber?, permanentAddress?, dateOfBirth?, profilePictureURL?, isActive, notes?; unique(ownerId, phoneNumber) |
| **Contract** `contracts` | propertyId, code (auto, unique per property), roomId, partnerClientCount, startDate, endDate? (null = open-ended), rentAmountAgreed, depositAmountPaid (default 0), paymentDueDay (1..31), contractScanURL?, isPrepaidRoom (default true), status (ContractStatus), notes?, carryDebtToNextInvoice (default false) |
| **ContractClient** | contractId, clientId, name, isLandlordClient (= primary tenant), moveInDate?, moveOutDate?, isActiveInContract (default true); unique(contractId, clientId) |
| **ContractService** | contractId, name, price, calculationMethod, isEnabled (default true), helperValue (last meter reading / quantity), notes? |
| **ContractChangeLog** | contractId, propertyId, changeType (`CREATE/UPDATE/STATUS_CHANGE/TERMINATE/EXTEND/INVOICE_CANCEL`), changeReason, metadata jsonb, actor (`USER` or `SYSTEM`) |
| **ContractChangeDetail** | changeLogId, contractId, propertyId, field, oldValue jsonb, newValue jsonb; tracked field: `status` |
| **Invoice** `invoices` | contractId, roomId, propertyId, code (auto), billingPeriodStart, billingPeriodEnd, dueDate, totalAmount, paidAmount, remainingAmount, carriedOverAmount (default 0), status (InvoiceStatus, default DRAFT), notes?, preInvoiceId? (previous invoice whose debt was rolled in) |
| **InvoiceItem** | invoiceId, propertyId, name, amount, type (InvoiceItemType), helperValue?, oldHelperValue?, contractServiceId?, calculationMethod?, metadata jsonb (e.g. `{ reason: "CARRY_OVER_DEBT", preInvoiceId }`) |
| **Payment** `payments` | invoiceId, propertyId, paymentDate, amount, type `IN/OUT`, paymentMethod (default `CASH`), notes?; **immutable** |
| **CodeConfig** | code (`CONTRACT`/`INVOICE`), propertyId? (null = default), prefix, suffix, format (e.g. `{prefix}{date}{counter}{suffix}`), formatDatePattern (default `MMyy`), length (zero-pad), resetType `NONE/MONTHLY/YEARLY/WEEKLY` |
| **CodeSequence** | code, propertyId, currentValue, counter, lastResetDate |
| **FileCollection / FileEntry** | collection: name, category, relatedEntityType/Id, isPublic, propertyId?, ownerId, soft delete. entry: originalName, fileName (uuid), mimeType, fileSize, extension, filePath, order, isPublic, collectionId?, category, soft delete |
| **Location** | provinces / districts / wards (code PK, name, full_name, …), seeded with Vietnam data |
| **JobRun** `job_runs` | jobName, startedAt, finishedAt, status (`SUCCESS/FAILED`), summary jsonb (counts per transition), error? |

### Enums
- **RoomStatus**: `AVAILABLE` (trống), `OCCUPIED` (đã thuê), `MAINTENANCE` (bảo trì), `PENDING_DEPOSIT` (chờ cọc/thanh toán), `UNAVAILABLE`.
- **ContractStatus**: `DRAFT`, `WAITING_PAYMENT_INVOICE` (chờ thanh toán hóa đơn đầu), `PENDING_START` (chờ bắt đầu), `ACTIVE`, `ENDED`, `TERMINATED_EARLY`, `EXPIRED` (hết hạn nhưng chưa thanh toán hết).
- **InvoiceStatus**: `DRAFT`, `PENDING`, `PARTIALLY_PAID`, `PAID`, `OVERDUE`, `CANCELLED`.
- **InvoiceItemType**: `ROOM_RENT`, `DEPOSIT_CONTRACT`, `SERVICE_FEE`, `OTHER`.
- **ServiceCalculationMethod**: `FIXED_PER_ROOM`, `FIXED_PER_PERSON`, `FIXED_PER_NUMBER`, `PER_UNIT_SIMPLE`, `FREE` (`PER_UNIT_TIERED` reserved, hidden).
- **PropertyRoomsStatus** (computed): `EMPTY` (no rooms), `FULL` (all OCCUPIED), `PARTIAL`.
- **PaymentType**: `IN`, `OUT`.

### Status groups (constants)
- `RENTABLE_ROOM_STATUSES = [AVAILABLE, OCCUPIED, PENDING_DEPOSIT]`
- `SLOT_BLOCKING_CONTRACT_STATUSES = [DRAFT, PENDING_START, WAITING_PAYMENT_INVOICE, ACTIVE]`
- `DEACTIVATABLE_CONTRACT_STATUSES = [ACTIVE, PENDING_START, WAITING_PAYMENT_INVOICE, EXPIRED]`
- `DEBT_INVOICE_STATUSES = [PENDING, PARTIALLY_PAID, OVERDUE]`
- `PAYABLE_INVOICE_STATUSES = [PENDING, PARTIALLY_PAID, OVERDUE]` (+ `DRAFT` only inside the contract confirm-payment flow)
- `CANCELLABLE_INVOICE_STATUSES = [DRAFT, PENDING]`
- `DATE_ALERT_THRESHOLD = 5` days, `CONTRACT_EXPIRING_DAYS = 30`.

---

## 4. Authentication (username + password, no OTP)

- `POST /api/auth/register` **[Anonymous]** `{ username, password, confirmPassword, fullName, email?, phone? }`
  - username: required, unique (`"Tên đăng nhập đã tồn tại"`), pattern above (`"Tên đăng nhập không hợp lệ"`).
  - password: at least 8 chars with a letter and a digit (`"Mật khẩu tối thiểu 8 ký tự, gồm chữ và số"`); must equal confirmPassword (`"Mật khẩu xác nhận không khớp"`).
  - email optional, valid format, unique if set (`"Email đã được sử dụng!"`); phone optional, unique if set (`"Số điện thoại đã được sử dụng!"`).
  - Returns tokens + user (auto-login).
- `POST /api/auth/login` **[Anonymous]** `{ username, password }`: wrong credentials give 401 `"Tên đăng nhập hoặc mật khẩu không đúng"` (same message for both cases); inactive user gives `"Tài khoản đã bị khóa"`. Lock the account for 5 minutes after 5 failed attempts.
- `POST /api/auth/refresh-token` **[Anonymous]** `{ refreshToken }`: rotate (revoke old, issue new). Reusing a revoked token revokes the whole chain.
- `POST /api/auth/logout`: revoke the refresh token. `GET /api/auth/me`: current user.
- `POST /api/auth/change-password` `{ currentPassword, newPassword, confirmPassword }` (`"Mật khẩu hiện tại không đúng"`).
- Tokens: access 60 min (claims `sub`, `username`), refresh 7 days, stored hashed. Web: access token in memory, refresh token in an httpOnly secure cookie; auto-refresh on 401.
- **Authorization model v1**: every registered user is the sole manager ("admin") of the properties they create. No roles, no permission tree, no staff, no invitations. The only check is ownership (§2). Keep `ownerId` on Property so roles/staff can be added in a later version.

---

## 5. Property, rooms, services

### 5.1 Property (`/api/property`)
- **Create**: in one transaction, save the property with `ownerId = me`, save the selected services (§5.3), and **auto-generate rooms** from `totalRoom` / `numberFloor`:
  - With floors: `base = totalRoom / numberFloor`, `remainder = totalRoom % numberFloor`; floors 1..n, the first `remainder` floors get one extra room; names `Phòng 1..N` numbered continuously; `floor = "<n>"`.
  - Without floors: `Phòng 1..totalRoom`, floor null.
  - Each room: status AVAILABLE, rentAmount = defaultRoomRent, defaultDepositAmount = defaultRoomRent, defaultPaymentDueDay = paymentDate ?? 5.
- **Update** (`PUT`, id in body): fields + services (create / update / remove via `removeServiceIds`) in one transaction.
- **Get**: with services. **List**: each item has `statusRooms` (EMPTY/FULL/PARTIAL) and the full address `"{address} - {ward} - {district} - {province}"` (full names).
- **Delete**: blocked while any contract is in SLOT_BLOCKING/EXPIRED status or any invoice is unpaid (`"Tài sản còn hợp đồng hoặc hóa đơn chưa xử lý, không thể xóa"`).
- **Combo** `GET /api/property/combo` → `{ label: name, value: id, extra: detail }`.
- Validation: paymentDate integer 1..31 (`"Ngày thanh toán phải là số nguyên!"`, `"Ngày thanh toán không hợp lệ!"`).

### 5.2 Room (`/api/rooms`)
- CRUD; list sorted by property name then room name; **each list item includes computed actions** (§8.1): `actions[]`, `pendingTaskCount`, `hasOverdueAlert`, `overdueAlertMessage`.
- Delete blocked like property delete (`"Phòng còn hợp đồng hoặc hóa đơn chưa xử lý, không thể xóa"`).
- `GET /api/rooms/{id}/services` → room + property + the services to use for a new contract: services of the room's latest contract if any, else the property's services.
- `GET /api/rooms/combo-contractable?propertyId=` → rooms whose status is RENTABLE and that have **no open-ended (endDate null) slot-blocking contract**; option extra `{ propertyId, propertyName, rentAmount, status }`.
- Room images: a file collection linked via `imageCollectionId` (category `room`).

### 5.3 Services
- Catalog `GET /api/services` (system defaults + own custom services, `isActive = true`), search by accent-insensitive slug. `GET /api/services/default-selected`.
- Property services `createOrUpdate(items, propertyId, removeIds)`:
  - item with `id` and not `isNew`: update price/method/name;
  - new with `serviceId`: upsert the mapping (update if the property+service mapping exists);
  - new without `serviceId`: create a custom catalog Service (`ownerId = me`, `isDefaultSelected=false`) plus the mapping.
- Contract services (`/api/contract-services`): list by contract (all / enabled), update, delete, `PATCH {id}/toggle {isEnabled}`, `PATCH {id}/price {price}`, `POST contract/{contractId}/clone-from-property/{propertyId}` (copy missing property services, enabled = true).

### 5.4 Service amount calculation (per SERVICE_FEE invoice line), computed on the **backend**
| Method | Formula | helperValue meaning |
|---|---|---|
| FIXED_PER_ROOM | `price` | — |
| FIXED_PER_PERSON | `price × helperValue` | number of people (default: active tenants in contract) |
| FIXED_PER_NUMBER | `price × helperValue` | quantity |
| PER_UNIT_SIMPLE | `price × (newReading − oldReading)`; new must be ≥ old (`"Chỉ số mới phải lớn hơn hoặc bằng chỉ số cũ"`) | meter reading; old = `ContractService.helperValue` |
| FREE | 0 | — |

The backend recomputes every line and the total; the client total is only a preview. When the invoice leaves DRAFT, write the new meter reading back to `ContractService.helperValue`.

---

## 6. Contracts (`/api/contract`)

### 6.1 Create: `POST /api/contract` (one transaction)
Input: `propertyId, roomId, startDate, endDate?, rentAmountAgreed ≥0, depositAmountPaid? ≥0, partnerClientCount?, paymentDueDay 1..31, contractScanURL?, notes?, isPrepaidRoom?, carryDebtToNextInvoice? (default false), contractClient[], contractServices[]`.
1. The room must exist (`"Phòng không tồn tại"`) and be in a RENTABLE status (`"Phòng đang không sẵn sàng để cho thuê!"`). `endDate`, if set, must be ≥ startDate.
2. **No overlap** with any contract of the room in SLOT_BLOCKING statuses. Ranges overlap when `aStart ≤ bEnd AND bStart ≤ aEnd` (inclusive, by day); a null endDate is open-ended (blocks everything after its start). Error: `"Phòng đã có hợp đồng trong khoảng thời gian này"`.
3. At least 1 tenant (`"Phải có ít nhất 1 người thuê"`) and exactly one primary tenant `isLandlordClient` (`"Phải có ít nhất 1 người thuê chính"`).
4. Tenants: normalize the phone; reuse the existing Client of this owner with that phone, else create Client `{ ownerId: me, fullName, phoneNumber, isActive: true }`; create ContractClient rows.
5. Save the contract services.
6. Generate the contract code (§10). Insert with status DRAFT, then compute the **pre-invoice** (§7.1) and the **creation outcome**:
   - pre-invoice required: contract `WAITING_PAYMENT_INVOICE`; room becomes `PENDING_DEPOSIT` **only if started** (`startDate ≤ today`).
   - no pre-invoice: if started, contract `ACTIVE` + room `OCCUPIED`; else `PENDING_START` (room untouched).
7. Write change log `CREATE`. Response = contract detail + `preInvoiceId`.

### 6.2 Confirm first payment: `POST /api/contract/{id}/confirm-payment` `{ paidAmount?, isCarryOver?, paymentMethod? (default CASH), notes? }`
- The contract must be `WAITING_PAYMENT_INVOICE` (`"Hợp đồng không ở trạng thái chờ xác nhận thanh toán"`).
- Target = oldest invoice of the contract in DRAFT/PENDING/PARTIALLY_PAID/OVERDUE (`"Không tìm thấy hóa đơn cần thanh toán"`).
- If remaining > 0: DRAFT becomes PENDING, then apply the payment (§7.4) with `paidAmount ?? remaining`. If the invoice is not PAID afterwards, commit and return (the contract keeps waiting).
- If remaining == 0: mark PAID.
- Then **move the contract after the pre-invoice**: if started, `ACTIVE` + room OCCUPIED (fail if another ACTIVE contract is on the room: `"Không thể kích hoạt hợp đồng vì đã có hợp đồng đang hoạt động cho phòng này"`); else `PENDING_START`. Change log `STATUS_CHANGE`, reason `"Xác nhận thanh toán hóa đơn đầu tiên"`.

### 6.3 Cancel pre-invoice: `POST /api/contract/{id}/cancel-pre-invoice` `{ reason }`
- Reason required (`"Vui lòng nhập lý do hủy hóa đơn"`). Lock the contract; it must be WAITING_PAYMENT_INVOICE. Oldest DRAFT invoice of the contract (`"Không tìm thấy hóa đơn nháp để hủy"`) → cancel it (§7.5, same transaction) → move the contract as in §6.2 → change log `INVOICE_CANCEL` with reason + metadata.

### 6.4 Activate: `POST /api/contract/{id}/activate` `{ reason? }`
- Allowed from PENDING_START only. Set ACTIVE + change log; room becomes OCCUPIED; fail if another ACTIVE contract is on the room.

### 6.5 Terminate: `POST /api/contract/{id}/deactivate` `{ reason, status?, terminationDate? }`
- Reason required (`"Lý do hủy hợp đồng không được để trống"`); target status ∈ {TERMINATED_EARLY (default), ENDED} (`"Trạng thái hợp đồng không hợp lệ"`).
- The contract must be in DEACTIVATABLE statuses (`"Hợp đồng không tồn tại"` otherwise).
- **Blocked by unpaid invoices**: any invoice in PENDING/PARTIALLY_PAID/OVERDUE (+ DRAFT if the contract is WAITING_PAYMENT_INVOICE) returns 409 with
  `message: "Hợp đồng còn hóa đơn chưa thanh toán, vui lòng xử lý trước khi kết thúc"`,
  `errors: { code: "CONTRACT_HAS_UNPAID_INVOICES", contractId, invoices: [{ id, code, status, dueDate, totalAmount }] }` (the UI lists them with links).
- **Room release rule** (shared helper, also used by the job): free the room (AVAILABLE) only if the contract has started AND no other ACTIVE contract is on the room AND the room is OCCUPIED or PENDING_DEPOSIT. Never touch MAINTENANCE/UNAVAILABLE.
- Optional `terminationDate` sets endDate. Change log `TERMINATE` with reason.

### 6.6 Renew: `POST /api/contract/{id}/renew` `{ newEndDate?, rentAmountAgreed? }` (new in clone)
- Allowed from ACTIVE or EXPIRED. Creates a new contract for the same room and tenants starting the day after the old endDate (copying services and terms; deposit 0 because it carries over), and ends the old contract (ENDED if it has no debt, otherwise it stays EXPIRED). Overlap rule §6.1 applies.

### 6.7 Other contract endpoints
- `GET /api/contract` list (filters: roomId, status, propertyId; search on code / tenant name / room name; newest first) · `GET /{id}` (services, tenants, room, invoices) · `GET /room/{roomId}` · `GET /{id}/history` (change logs + details).
- `PUT /api/contract`: edit `notes`, `contractScanURL` any time before ENDED/TERMINATED_EARLY; financial fields (`rentAmountAgreed`, `depositAmountPaid`, `paymentDueDay`, dates) only while DRAFT/WAITING_PAYMENT_INVOICE with no payment yet (`"Không thể sửa điều khoản tài chính của hợp đồng đã có thanh toán"`).
- Contract tenants (`/api/contract-clients`): add (`"Người này đã được thêm vào hợp đồng"` if duplicate), list by contract (all/active), update, delete, `PATCH {id}/move-out {moveOutDate}` sets isActiveInContract=false; `PATCH {id}/move-in {moveInDate}` sets it active and clears moveOutDate. The primary tenant cannot be removed.

### 6.8 Contract status machine
```
create ─┬─(needs pre-invoice)─► WAITING_PAYMENT_INVOICE ─pay / cancel pre-invoice─┬─(started)─► ACTIVE
        ├─(no invoice, started)─► ACTIVE                                          └─(future)──► PENDING_START
        └─(no invoice, future)──► PENDING_START ─[JOB] start date reached / activate─────────► ACTIVE
ACTIVE ─[JOB] endDate passed─┬─ no unpaid invoice ─► ENDED (room released)
                             └─ has unpaid invoice ─► EXPIRED ─[JOB] all paid─► ENDED (room released)
ACTIVE / PENDING_START / WAITING_PAYMENT_INVOICE / EXPIRED ─terminate(reason, no unpaid)─► TERMINATED_EARLY | ENDED
ACTIVE / EXPIRED ─renew─► new contract (old → ENDED or stays EXPIRED)
```

---

## 7. Invoices & payments

### 7.1 Pre-invoice (first invoice, generated when the contract is created)
- If `isPrepaidRoom && depositAmountPaid == 0`: no pre-invoice (original behaviour, keep).
- Period: `startDate` to the end of that month; dueDate = today + 1; status DRAFT.
- Items: if `isPrepaidRoom`, `ROOM_RENT "Tiền thuê"` = **prorated rent** = full rent if the period is a full month, else `RoundMoney(rent / daysInMonth × occupiedDays)` (≥0); if `depositAmountPaid > 0`, `DEPOSIT_CONTRACT "Tiền cọc"` = deposit.
- No items: no invoice. Total = RoundMoney(sum of items).

### 7.2 Create periodic invoice: `POST /api/invoice`
Input: `contractId, roomId, propertyId, billingPeriodStart, billingPeriodEnd, dueDate, invoiceItems[], notes?, isPassPreInvoice?, saveAsDraft?`.
- The contract (matching room) must exist (`"Hợp đồng không tồn tại"`) and be ACTIVE (`"Hợp đồng không hoạt động"`).
- Only one non-cancelled invoice per contract per billing month (`"Hợp đồng đã có hóa đơn cho kỳ này"`).
- Server computes every line (§5.4) and the total; status PENDING (or DRAFT if `saveAsDraft`).
- Default form values (UI, from `GET /api/invoice/draft-for-contract/{contractId}`): ROOM_RENT `"Tiền phòng"` = rentAmountAgreed; one SERVICE_FEE line per enabled contract service (old reading prefilled); dueDate = this month's `paymentDueDay` (clamped to the month length, not before today); period = today to +1 month.
- **Debt carry-over** (unless `isPassPreInvoice`): previous invoice = latest invoice of the same contract+room in PENDING/OVERDUE/PARTIALLY_PAID/PAID; set `preInvoiceId`.
  - If the previous `carriedOverAmount > 0`: always add item `OTHER "Nợ hóa đơn: {prevCode}"` = carriedOverAmount (metadata `CARRY_OVER_DEBT`).
  - Else if contract `carryDebtToNextInvoice` AND the previous invoice is in DEBT statuses AND remaining > 0: add the previous remaining the same way.
  - Add it to totalAmount and remainingAmount.

### 7.3 Invoice lifecycle
- `PATCH /api/invoice/confirm/{id}`: DRAFT to PENDING (already PENDING = no-op; other statuses `"Chỉ hóa đơn ở trạng thái nháp mới có thể xác nhận"`).
- `PATCH /api/invoice/items` `{ id, invoiceItems:[{id, amount | helperValue}] }`: DRAFT only (`"Chỉ hóa đơn ở trạng thái nháp mới có thể cập nhật khoản mục"`); every line except carried-debt lines is editable; recompute total/remaining.
- `GET /api/invoice` list filters: contractId, roomId, propertyId, status, `statuses[]`, `createdFrom`, `createdTo` (inclusive day), `overdue=true`; search on invoice code / room name / contract code / tenant name; default sort createdAt DESC.
- `GET /api/invoice/{id}`: with contract, tenants, room, property, items, payments.

### 7.4 Record payment: `PATCH /api/invoice/payment` `{ id, paidAmount, isCarryOver?, paymentMethod?, notes? }`
- Status validation: PAID gives `"Hóa đơn đã được thanh toán"`; CANCELLED gives `"Hóa đơn đã bị hủy"`; DRAFT is published to PENDING in the same transaction (with lock; if it changed meanwhile, `"Trạng thái hóa đơn đã thay đổi, vui lòng thử lại"`).
- Amount: `> 0` (`"Số tiền thanh toán phải lớn hơn 0"`), `≤ remaining` (`"Số tiền thanh toán vượt quá số tiền cần thanh toán"`). Exception: `paidAmount = 0` is allowed when `isCarryOver = true` (carry the whole balance).
- Calculation (pure function `CalculateInvoicePayment`):
  - `paid' = RoundMoney(paid + amount)`, `remaining' = max(0, RoundMoney(remaining − amount))`.
  - If `remaining' > 0 && isCarryOver`: invoice **PAID**, remaining 0, `carriedOverAmount = remaining'` (the debt moves to the next invoice).
  - Else status (pure function `ResolveInvoiceStatus`): `remaining' ≤ 0` → PAID; `paid' > 0` → PARTIALLY_PAID; `today > dueDate` → OVERDUE; else PENDING.
- Write a Payment row (type IN, method, notes, paymentDate now) when amount > 0. If the invoice has `preInvoiceId` and the previous invoice is in DEBT statuses, set the previous one to PAID with remaining 0 (its debt was rolled in).
- If the invoice becomes PAID and its contract is WAITING_PAYMENT_INVOICE, move the contract (same as §6.2).

### 7.5 Cancel invoice: `PATCH /api/invoice/cancel` `{ id, reason }`
- Reason required; lock; status must be DRAFT or PENDING (`"Chỉ hóa đơn nháp hoặc chờ thanh toán mới có thể hủy"`); `paidAmount == 0` (`"Hóa đơn đã có thanh toán, không thể hủy"`). The first invoice of a WAITING_PAYMENT_INVOICE contract can only be cancelled via §6.3 (`"Hóa đơn đầu tiên của hợp đồng đang chờ thanh toán chỉ có thể hủy trong luồng hợp đồng"`). Set CANCELLED, append `"Lý do hủy: {reason}"` to notes.

### 7.6 Invoice status machine
```
DRAFT ─confirm / first payment─► PENDING ─partial─► PARTIALLY_PAID ─rest─► PAID
  │                                │  └─[JOB] dueDate passed─► OVERDUE ─pay─► PARTIALLY_PAID / PAID
  └─cancel(reason)─► CANCELLED ◄───┘ (only if nothing paid)
partial (or 0) + isCarryOver ─► PAID (carriedOverAmount → next invoice)
```
UI rules: can pay = PENDING/PARTIALLY_PAID/OVERDUE; can cancel = DRAFT/PENDING; "late" = OVERDUE, or payable and past dueDate (show days overdue).

### 7.7 Payments (`/api/payment`)
- Created only through the invoice payment flows. `GET` list, `GET /invoice/{invoiceId}`.
- Update gives `"Payment đã tạo không thể chỉnh sửa. Vui lòng tạo một bút toán điều chỉnh khác nếu cần."`; delete gives `"Payment đã tạo không thể xóa."`.

---

## 8. Dashboard, room actions, status job, reports

### 8.1 Room action engine (pure function over a per-room "signal")
Signal per room (one SQL query or view): `roomStatus`; active contract (latest ACTIVE: id, startDate, paymentDueDay); pending contract (latest DRAFT/PENDING_START/WAITING_PAYMENT_INVOICE); awaiting-payment contract (latest WAITING_PAYMENT_INVOICE) + its oldest unpaid invoice (DRAFT/PENDING/PARTIALLY_PAID/OVERDUE); expired contract (latest EXPIRED); actionable invoice (priority OVERDUE > PARTIALLY_PAID > PENDING > DRAFT, then dueDate desc); `overdueInvoiceCount` (status not PAID/CANCELLED/DRAFT and dueDate < today); `currentPeriodInvoiceExists` (a non-cancelled invoice whose period overlaps the current month); `hasAvailableSlot` (room RENTABLE and no open-ended slot-blocking contract).

| Type | Label | Prio | Urgent | When |
|---|---|---|---|---|
| INVOICE_PAYMENT | Xử lý hóa đơn | 10 | ✔ | actionable invoice exists and is not the awaiting-payment pre-invoice; severity `overdue` if OVERDUE |
| CREATE_INVOICE | Tạo hóa đơn | 20 | ✔ | active contract started, no invoice for the current period, today ≥ creation day (= min(max(paymentDueDay,1), last day of month)); severity `overdue` if today > that day, else `warning` |
| CONFIRM_CONTRACT | Xác nhận hợp đồng | 30 | ✔ | pending contract ≠ awaiting-payment contract |
| CONFIRM_PAYMENT | Xác nhận thanh toán | 40 | ✔ | awaiting-payment contract exists; if there is **no active contract** it is the **only** action |
| RENEW_CONTRACT | Gia hạn hợp đồng | 50 | ✔ | expired contract exists |
| CREATE_CONTRACT | Tạo hợp đồng | 60 | ✘ | hasAvailableSlot |
| VIEW_CONTRACT | Xem hợp đồng | 70 | ✘ | active contract |
| TERMINATE_CONTRACT | Thanh lý hợp đồng | 80 | ✘ | active contract |

Sorted by priority; `pendingTaskCount` = number of urgent actions; `hasOverdueAlert` = overdueInvoiceCount > 0 or create-invoice due; message `"Hóa đơn quá hạn thanh toán"` / `"Chưa tạo hóa đơn kỳ này"`. Payload carries `contractId / invoiceId / roomId / invoiceStatus` for deep links and dialogs.

### 8.2 Homepage (`/api/homepage`, optional `?propertyId=`)
Three independent endpoints (the UI calls them in parallel):
- `GET /summary` → `properties[{id,name}]`, `period {month, year}`, `rooms { total, occupied, available, maintenance, pendingDeposit, unavailable, occupancyRate% (1 decimal) }`, `tenantsCount` (distinct active tenants in ACTIVE contracts), `revenue { expected = Σ total, collected = Σ paid, outstanding = Σ remaining, collectionRate% ≤100 }` over invoices whose billingPeriodStart is in the current month (excluding DRAFT/CANCELLED), `overdueInvoiceCount`, `expiringContractCount`.
- `GET /room-feed?limit=10` → per room `{ roomId, roomName, propertyId, propertyName, status, rentAmount, tenantName (primary active tenant), topAction (first urgent, else first primary), pendingTaskCount, hasOverdueAlert }`, sorted overdue first, then more tasks, then property name, then room name.
- `GET /alerts?limit=8` → merged list `{ id: "{type}:{entityId}", type, severity, title, message, roomId, roomName, propertyName, amount, date, target {invoiceId|contractId} }`:
  - INVOICE_OVERDUE (critical) "Hóa đơn quá hạn": status OVERDUE, or a debt status with dueDate < today; message `"Quá hạn N ngày"` / `"Đến hạn hôm nay"`.
  - INVOICE_DUE_SOON (warning) "Hóa đơn sắp đến hạn": debt status, dueDate in [today, today+5]; `"Còn N ngày"`.
  - CONTRACT_EXPIRING (warning) "Hợp đồng sắp hết hạn": ACTIVE, endDate in [today, today+30].
  - CONTRACT_PENDING (info) "Hợp đồng chờ xác nhận": PENDING_START (`"Chờ bắt đầu hợp đồng"`) / WAITING_PAYMENT_INVOICE (`"Chờ thanh toán hóa đơn đầu tiên"`).
  Sorted by severity (critical > warning > info), then date ascending; `total` = sum of all group counts.

### 8.3 Reports (`/api/report`): simple demo versions
- Revenue by month (last 12 months): expected / collected / outstanding, filterable by property.
- Occupancy now per property; debt list (unpaid invoices grouped by room/tenant, with aging 0–30 / 31–60 / >60 days).

### 8.4 Status job: `ContractInvoiceStatusJob` (required in v1)

**Schedule**: every day at **00:05 Asia/Ho_Chi_Minh** (Cronos `5 0 * * *`), plus **once at application startup** (catch-up if the server was down). Manual trigger for the demo: `POST /api/jobs/status-sync` (runs for the current user's properties only) and the button "Đồng bộ trạng thái" on the dashboard.

**Rules** (run in this order; each entity in **its own transaction** with a row lock; on error, log and continue; every step is **idempotent**, so running twice changes nothing):

| # | Select | Transition | Side effects |
|---|---|---|---|
| 1 | Invoices `PENDING` with `dueDate < today` | → `OVERDUE` | — (PARTIALLY_PAID stays PARTIALLY_PAID; lateness is shown from dueDate) |
| 2 | Contracts `PENDING_START` with `startDate ≤ today` | → `ACTIVE` | room → `OCCUPIED`; skip and log if another ACTIVE contract holds the room; change log actor `SYSTEM`, reason `"Tự động kích hoạt khi đến ngày bắt đầu"` |
| 3 | Contracts `WAITING_PAYMENT_INVOICE` with `startDate ≤ today` and room still `AVAILABLE` | (status unchanged) | room → `PENDING_DEPOSIT` (the contract started while still waiting for payment) |
| 4 | Contracts `ACTIVE` with `endDate IS NOT NULL AND endDate < today` | no unpaid invoice → `ENDED`; otherwise → `EXPIRED` | ENDED: apply the room release rule (§6.5); EXPIRED: room unchanged (the landlord decides renew/terminate); change log actor `SYSTEM`, reason `"Tự động kết thúc khi hết hạn hợp đồng"` / `"Hết hạn hợp đồng nhưng còn công nợ"` |
| 5 | Contracts `EXPIRED` with no unpaid invoice left | → `ENDED` | room release rule; change log `"Đã tất toán công nợ sau khi hết hạn"` |

"Unpaid invoice" = status in DRAFT/PENDING/PARTIALLY_PAID/OVERDUE.
Also re-run rule 5 for the affected contract right after a payment is recorded (so EXPIRED → ENDED happens immediately, not the next night).
Save a `JobRun` row with counts per rule (e.g. `{ invoicesOverdue: 3, contractsActivated: 1, contractsEnded: 0, contractsExpired: 2, expiredSettled: 0, skipped: 1 }`) and show the last run on the dashboard.

**Reference skeleton (C#)**:
```csharp
// Infrastructure/Jobs/StatusSyncHostedService.cs
public sealed class StatusSyncHostedService(IServiceScopeFactory scopes, IClock clock,
    ILogger<StatusSyncHostedService> log) : BackgroundService
{
    private static readonly CronExpression Cron = CronExpression.Parse("5 0 * * *");
    private static readonly TimeZoneInfo Tz = TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh");

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        await RunOnce(ct); // catch-up at startup
        while (!ct.IsCancellationRequested)
        {
            var next = Cron.GetNextOccurrence(DateTimeOffset.UtcNow, Tz);
            if (next is null) return;
            await Task.Delay(next.Value - DateTimeOffset.UtcNow, ct);
            await RunOnce(ct);
        }
    }

    private async Task RunOnce(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var sync = scope.ServiceProvider.GetRequiredService<IStatusSyncService>();
        try { await sync.RunAsync(ownerId: null, clock.Today, ct); }   // null = all owners
        catch (Exception ex) { log.LogError(ex, "Status sync failed"); }
    }
}

// Application/Jobs/StatusSyncService.cs: one method per rule, each entity in its own transaction
public async Task<StatusSyncResult> RunAsync(Guid? ownerId, DateOnly today, CancellationToken ct)
{
    var r = new StatusSyncResult();
    r.InvoicesOverdue    = await MarkOverdueInvoices(ownerId, today, ct);    // rule 1
    r.ContractsActivated = await ActivateStartedContracts(ownerId, today, ct); // rule 2
    r.RoomsPendingDeposit= await HoldRoomsForWaitingContracts(ownerId, today, ct); // rule 3
    (r.ContractsEnded, r.ContractsExpired) = await CloseFinishedContracts(ownerId, today, ct); // rule 4
    r.ExpiredSettled     = await SettleExpiredContracts(ownerId, ct);       // rule 5
    await SaveJobRun(r, ct);
    return r;
}
// The job runs outside an HTTP request: bypass the ownership query filter
// (IgnoreQueryFilters) but filter by ownerId explicitly when it is provided.
```
Pure decision helpers (unit-tested): `ShouldMarkOverdue(invoice, today)`, `ResolveContractEndStatus(hasUnpaidInvoice)`, `ResolveRoomAfterRelease(...)`.

---

## 9. Authorization summary (v1)

| Area | Rule |
|---|---|
| `/api/auth/register`, `/login`, `/refresh-token`, `/api/location/*` | Anonymous |
| Everything else | Authenticated + ownership scope (§2) |
| Public files (`isPublic`) | Anonymous read by id |
| Status job manual trigger | Authenticated, current user's properties only |

No roles, permission tree, staff or invitation modules in v1.

---

## 10. Supporting modules

- **Code generation** (contract & invoice codes, per property): config lookup `code + propertyId`, falling back to the default config for `code`; one sequence per (code, propertyId); reset the counter by `resetType` (MONTHLY: year-month changed, YEARLY, WEEKLY: ISO week, NONE); `currentValue` = counter left-padded to `length`; result = `format` with `{prefix} {date} {counter} {suffix}` replaced (`{date}` uses `formatDatePattern`, default `MMyy`); no format means the plain counter. Implement in C# inside the insert transaction with `SELECT … FOR UPDATE` on the sequence row. Seed: CONTRACT `HD{date}{counter}` length 4 MONTHLY, INVOICE `HDN{date}{counter}` length 4 MONTHLY.
- **Files** (`/api/files`): single & multiple upload (max 10 files/request, default max 10 MB). Category limits: `avatar` 5 MB jpg/jpeg/png/webp; `contract` 20 MB pdf/jpg/png; `property`, `room` images. Validate mime + extension. UUID file names behind `IFileStorage` (local disk in the demo). Endpoints: upload, upload/multiple, get collection, get by entity, get file (public → anonymous), download, delete (soft).
- **Profile** (`/api/profile`): get; update `fullName`, `email` (lowercase, unique → 409 `"Email đã được sử dụng!"`), `phone` (unique); upload/remove avatar (the previous file is deleted quietly); change password (§4).
- **Location** (`/api/location`): `provinces`, `districts/{provinceCode}`, `wards/{districtCode}` as combos (`label` = name/full_name, `value` = code). Seed VN administrative data.
- **Clients** (`/api/client`): CRUD of the owner's tenants; delete blocked while the client is in an ACTIVE/PENDING contract.

---

## 11. Known gaps in the original: fix in the clone

| # | Original behaviour | Fix in clone |
|---|---|---|
| 1 | Complex RBAC (5 roles, permission tree, staff invitations) with inconsistent checks | Removed in v1: ownership only (§2, §4) |
| 2 | Phone + OTP login; the OTP was never actually sent | Username + password (§4) |
| 3 | Clients global and unique by phone across all landlords | Clients belong to an owner; unique(ownerId, phone) |
| 4 | Service charges computed on the client; meter reading never saved back | Server-side calculation; persist the last reading (§5.4) |
| 5 | No job for OVERDUE / ENDED / EXPIRED (only PENDING_START → ACTIVE) | Full status job (§8.4) |
| 6 | Delete not validated; rooms/properties with contracts could be deleted | Guarded deletes (§5.1, §5.2, §10) |
| 7 | Duplicate invoices for the same period allowed | One per contract per billing month (§7.2) |
| 8 | A payment of 0 to carry the whole balance was rejected | Allowed with `isCarryOver` (§7.4) |
| 9 | Contract could not be edited or renewed | Limited edit (§6.7) + renew (§6.6) |
| 10 | Reports module empty | Simple reports (§8.3) |

---

## 12. Build order (phases) & acceptance

1. **Foundation**: solution skeleton, envelope + exception middleware, paging/filter base, audit interceptor, ownership query filter, EF config, migrations, seed (services catalog, code configs, VN locations, demo user `demo / Demo@123` with 1 property), Swagger.
2. **Auth**: register / login / refresh / logout / me / change password.
3. **Property / Room / Services**, including auto room generation and combos.
4. **Contracts**: overlap rule, creation outcome, confirm payment, cancel pre-invoice, activate, terminate with unpaid-invoice block, renew, edit, change log.
5. **Invoices & Payments**: pre-invoice proration, server-side service calculation, carry-over debt, payment calc, cancel, confirm, edit items; code generation.
6. **Status job** (§8.4) + manual trigger.
7. **Room action engine + Homepage** (summary / room-feed / alerts) + simple reports.
8. **Files, Profile, Location, Clients**.
9. **Web frontend**: Login / Register, Dashboard (KPIs, room feed with action buttons, alerts, last job run + "Đồng bộ trạng thái"), Properties (list, create wizard with services & room generation, detail, edit), Rooms (grid by property with status badges & action menu, create/edit), Contracts (list with status filter; create wizard: room → tenants → services → terms → review; detail with tenants/services/invoices/history; terminate dialog listing blocking invoices; renew dialog), Invoices (list with filters & overdue badge; create form with live preview per calculation method; confirm draft; detail with pay / cancel dialogs incl. "Ghi nợ vào tháng sau" = isCarryOver), Tenants, Reports, Profile.

**Done when** (demo level):
- Unit tests green for: overlap, creation outcome, room release, proration, service calculation, payment calc, invoice status resolve, room actions, job decision helpers.
- Manual smoke flow works in the browser: register → create property → create contract (deposit) → confirm payment → create invoice → partial pay with carry-over → next invoice shows the debt line → run status sync → terminate contract.
- `dotnet build` and `npm run build` succeed; all user-facing messages are Vietnamese.

---

## 13. Execution strategy for Claude Code (multi-model, token saving)

Use the expensive model only for planning and review; delegate implementation and test running to cheaper subagents.

| Role | Model | Does | Does not |
|---|---|---|---|
| Orchestrator (main session) | **Opus** | Reads this brief once, writes `docs/TASKS.md` (one task per phase step, with files, the section of this brief, acceptance), assigns tasks, reviews diffs of risky parts (§6, §7, §8.4), resolves blockers | Write bulk code or run long test loops |
| `dotnet-implementer` | **Sonnet** | Implements one task: backend business logic, EF config, React screens | Re-plan, touch other tasks |
| `test-runner` | **Haiku** | Runs `dotnet build`, `dotnet test`, `npm run build`, `npm run lint`; reports failures briefly; fixes trivial errors (missing using, typos, formatting) | Change business logic (escalate to the implementer) |
| `crud-scaffolder` (optional) | **Haiku** | Simple CRUD/DTO/combo endpoints, seed data, location module, Tailwind list pages | Anything in §6–§8 |

Rules that keep token usage low:
1. Each task in `docs/TASKS.md` names **only the brief sections it needs** (e.g. "§7.4 + §3 Invoice/Payment"). Subagents read those sections, not the whole brief.
2. Tasks are small (one service, or one screen) and list the exact files to create or modify.
3. Subagents return a short report: files changed, build/test result, open questions. No pasted code.
4. Haiku runs the tests after each implementer task; only failures that need logic changes go back to Sonnet; only design questions go back to Opus.
5. Commit after each green task so a failed task can be reverted cheaply.

Agent definitions to place in the new repo (`.claude/agents/`):

```markdown
<!-- .claude/agents/dotnet-implementer.md -->
---
name: dotnet-implementer
description: Implements one task from docs/TASKS.md (backend .NET or React web). Requires a task id.
model: sonnet
tools: Read, Grep, Glob, Edit, Write, Bash
---
Implement exactly the task you are given from docs/TASKS.md.
Read only the brief sections the task lists (CLONE_PROMPT_DOTNET_WEB.md) and the files it names.
Follow existing patterns in the repo. Vietnamese user-facing messages, English comments.
Run `dotnet build` (or `npm run build`) for touched projects before finishing.
Reply with: files changed, build result, open questions. Do not paste code.
```

```markdown
<!-- .claude/agents/test-runner.md -->
---
name: test-runner
description: Builds and tests the solution, fixes trivial compile/lint errors, reports the rest.
model: haiku
tools: Read, Grep, Glob, Edit, Bash
---
Run: `dotnet build`, `dotnet test`, and in /web `npm run build` and `npm run lint`.
Fix only trivial issues (missing using/import, typos, formatting, obvious null checks).
Never change business rules. For other failures report: test name, error line, likely file.
Keep the reply under 15 lines.
```

Orchestrator kickoff prompt (paste in the new repo's Claude Code session running Opus):
> Read CLONE_PROMPT_DOTNET_WEB.md. Create docs/TASKS.md splitting §12 into small tasks (id, brief sections, files, acceptance, agent: dotnet-implementer | crud-scaffolder | test-runner). Then run the tasks in order: delegate each implementation task to the named subagent, run test-runner after each one, and review §6/§7/§8.4 diffs yourself. Stop and ask me only for real design decisions.
