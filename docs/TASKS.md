# TASKS — Home Tour Web (Demo v1)

Work breakdown of `CLONE_PROMPT_DOTNET_WEB.md` §12. Each task is small (one service, one rule set, or one screen).
Subagents read **only** the brief sections listed in **Spec** plus the files listed in **Files**.

## Conventions

**Path shorthands**

| Shorthand | Path |
|---|---|
| `Domain/` | `src/HomeTour.Domain/` |
| `App/` | `src/HomeTour.Application/` |
| `Infra/` | `src/HomeTour.Infrastructure/` |
| `Api/` | `src/HomeTour.Api/` |
| `Tests/` | `tests/HomeTour.Domain.Tests/` |
| `web/` | `web/` (Vite React app) |

**Layout per backend feature**: `App/<Feature>/I<Feature>Service.cs`, `<Feature>Service.cs`, `<Feature>Dtos.cs`, `<Feature>Validators.cs`; `Api/Controllers/<Feature>Controller.cs`. Pure rules live in `Domain/Rules/` and have unit tests in `Tests/`.

**Agents**: `dotnet-implementer` (Sonnet) · `crud-scaffolder` (Haiku, optional; not defined in `.claude/agents/` yet, so fall back to `dotnet-implementer`) · `test-runner` (Haiku) · `orchestrator` (Opus, main session: reviews and decisions only).

**Every implementation task** is followed by `test-runner`. **Commit after each green task.** Tasks marked 🔍 get an orchestrator diff review (§6, §7, §8.4).

**Default acceptance for every task** (not repeated below): the touched projects build; no new warnings-as-errors; user-facing messages are exactly the Vietnamese strings from the brief; JSON is camelCase and field names match the brief.

### Ordering notes (deviations from the literal §12 phase list)
- **Code generation (§10)** is listed under phase 5, but contract creation (phase 4) needs it: it moves to **P4-01**.
- **Pre-invoice proration (§7.1)** is needed by contract creation: it moves to **P4-03**.
- **Confirm payment (§6.2)** and **cancel pre-invoice (§6.3)** depend on the invoice payment/cancel flows: they move to the end of phase 5 (**P5-08**, **P5-09**).
- **Demo user + property seed** needs the password hasher (P2) and room generator (P3): it moves to **P3-06**.
- **Room list actions** (§5.2) need the action engine (P7): P3-05 returns the fields empty; **P7-03** wires them.
- **Re-run rule 5 after payment** (§8.4) is wired in **P6-04**, after the job service exists.

### Open questions (orchestrator decides before the related task starts)
1. **User lockout columns** (§4 "lock 5 min after 5 failures"): §3 has no fields. Proposal: add `failedLoginCount int`, `lockoutEndAt timestamptz?` to `users`. (P1-03, P2-02)
2. **VN location seed source** (§10): which dataset or file? Proposal: a checked-in JSON at `Infra/Persistence/Seed/Data/locations.json`. (P1-10)
3. **Last job run endpoint** (§8.4 "show the last run on the dashboard"): no endpoint is specified. Proposal: `GET /api/jobs/status-sync/last`. (P6-03)
4. **Refresh cookie in dev**: the Vite dev server proxies `/api` to the API so the httpOnly cookie is same-origin. (P2-03, W-02)
5. **Local Postgres**: `docker-compose.yml` with Postgres 16. (P1-01)

---

## Phase 1: Foundation

### P1-01 · Solution skeleton ✅
- **Spec:** §0, §1 Backend
- **Files:** `HomeTour.sln`, `Directory.Build.props` (net8.0, nullable, implicit usings), `src/*/*.csproj` (Domain ← Application ← Infrastructure ← Api), `tests/HomeTour.Domain.Tests/*.csproj` (xUnit, FluentAssertions), `Api/Program.cs`, `Api/appsettings.json`, `Api/appsettings.Development.json`, `docker-compose.yml`, `.gitignore`
- **Acceptance:** `dotnet build` and `dotnet test` (0 tests) pass; Serilog writes to the console; `/swagger` loads; `docker compose up` starts Postgres.
- **Agent:** dotnet-implementer

### P1-02 · Domain primitives: enums, status groups, money, clock ✅
- **Spec:** §0.6, §3 Enums + Status groups
- **Files:** `Domain/Common/BaseEntity.cs`, `Domain/Enums/*.cs` (RoomStatus, ContractStatus, InvoiceStatus, InvoiceItemType, ServiceCalculationMethod, PropertyRoomsStatus, PaymentType, CodeResetType, ChangeType, ChangeActor), `Domain/Constants/StatusGroups.cs`, `Domain/Constants/BusinessConstants.cs` (DATE_ALERT_THRESHOLD, CONTRACT_EXPIRING_DAYS), `Domain/Common/Money.cs` (`RoundMoney`), `App/Abstractions/IClock.cs` (`Now`, `Today` as DateOnly in Asia/Ho_Chi_Minh), `Infra/Time/SystemClock.cs`, `Tests/MoneyTests.cs`
- **Acceptance:** enums serialize as strings; `RoundMoney(2.5m) == 3`, `RoundMoney(-2.5m) == -3`; `SystemClock.Today` uses the VN timezone (works on Windows and Linux ids).
- **Agent:** dotnet-implementer

### P1-03 · Domain entities ✅
- **Spec:** §3 (table), Open question 1
- **Files:** `Domain/Entities/*.cs` (User, RefreshToken, Property, Service, PropertyService, Room, Client, Contract, ContractClient, ContractService, ContractChangeLog, ContractChangeDetail, Invoice, InvoiceItem, Payment, CodeConfig, CodeSequence, FileCollection, FileEntry, Province, District, Ward, JobRun)
- **Acceptance:** every table field from §3 exists with the right nullability; business dates are `DateOnly`; money is `decimal`; navigation properties for the FKs; `propertyId`/`ownerId` present on child tables listed in §2 ownership.
- **Agent:** crud-scaffolder

### P1-04 · EF Core DbContext + configurations ✅
- **Spec:** §0.5–0.6, §3
- **Files:** `Infra/Persistence/AppDbContext.cs`, `Infra/Persistence/Configurations/*Configuration.cs`, `Infra/DependencyInjection.cs`
- **Acceptance:** snake_case table/column names; `decimal(15,2)` for money; `date` for DateOnly; `jsonb` for metadata/oldValue/newValue/summary; uniques: users.username, users.email (filtered), users.phone (filtered), (propertyId, serviceId), (ownerId, phoneNumber), (propertyId, code) on contracts and invoices, (contractId, clientId), (code, propertyId) on sequences; soft-delete filter on files.
- **Agent:** dotnet-implementer

### P1-05 · Current user + audit interceptor ✅
- **Spec:** §2 Audit
- **Files:** `App/Abstractions/ICurrentUser.cs`, `Api/Auth/HttpCurrentUser.cs`, `Infra/Persistence/Interceptors/AuditInterceptor.cs`
- **Acceptance:** Added entities get `createdBy/updatedBy/createdAt/updatedAt`; Modified entities only update the `updated*` fields; works with no user (job/seed: `createdBy = null`).
- **Agent:** dotnet-implementer

### P1-06 · Ownership global query filters + access guard 🔍 ✅
- **Spec:** §2 Ownership scoping, §8.4 last comment (IgnoreQueryFilters)
- **Files:** `Infra/Persistence/AppDbContext.cs` (filters), `App/Abstractions/IPropertyAccessGuard.cs`, `Infra/Security/PropertyAccessGuard.cs`
- **Acceptance:** all 10 entities in §2 are filtered by `ownerId == currentUserId` (direct or via `propertyId`); an id outside the scope returns 404 `"Không tìm thấy dữ liệu!"`; `EnsurePropertyAccess(propertyId)` throws 403 `"Bạn không có quyền truy cập tài sản này"`; filters are bypassable with `IgnoreQueryFilters()` for jobs.
- **Agent:** dotnet-implementer

### P1-07 · Response envelope + exceptions + middleware ✅
- **Spec:** §2 Response envelope
- **Files:** `App/Common/Exceptions/*.cs` (BusinessException 400, ValidationException 400, UnauthorizedException 401, ForbiddenException 403, NotFoundException 404, ConflictException 409 with `errors` payload), `Api/Common/ApiResponse.cs`, `Api/Common/ErrorCodes.cs`, `Api/Filters/EnvelopeResultFilter.cs`, `Api/Middleware/ExceptionMiddleware.cs`, FluentValidation auto-validation hookup in `Program.cs`
- **Acceptance:** success and error bodies follow `{ code, success, message, data, errors }`; validation errors → 1001 with field errors; unhandled → 1500 without stack trace in production; 401/403 from the auth pipeline are also enveloped.
- **Agent:** dotnet-implementer

### P1-08 · Paging, filter, sort, combo base ✅
- **Spec:** §2 Paging, Generic update, Combo
- **Files:** `App/Common/Paging/PagedQuery.cs`, `App/Common/Paging/PagedResult.cs`, `App/Common/Paging/QueryableExtensions.cs` (whitelisted `filters[x]`, `sort[x]`), `Api/Binding/PagedQueryModelBinder.cs`, `App/Common/ComboItem.cs`
- **Acceptance:** `?limit=10&offset=20&globalKey=a&filters[status]=ACTIVE&sort[createdAt]=DESC` binds; unknown filter/sort fields are ignored (no injection); returns `{ items, total, limit, offset }`; default limit 20, max 100.
- **Agent:** dotnet-implementer

### P1-09 · Text helpers: phone normalization, slug, row lock ✅
- **Spec:** §2 phone normalization, §3 Service.nameSlug, §0.5 row lock
- **Files:** `Domain/Rules/PhoneNormalizer.cs`, `Domain/Rules/Slug.cs`, `Infra/Persistence/LockExtensions.cs` (`LockByIdAsync<T>` → `SELECT … FOR UPDATE`), `Tests/PhoneNormalizerTests.cs`, `Tests/SlugTests.cs`
- **Acceptance:** `0912 345 678` → `+84912345678`; `84912…` → `+84912…`; `912…` → `+84912…`; `"Điện Nước"` → `dien-nuoc`; lock helper only works inside a transaction (throws otherwise).
- **Agent:** dotnet-implementer

### P1-10 · Seed: services catalog, code configs, VN locations ✅
- **Spec:** §3 Service/CodeConfig/Location, §10 Code generation (seed line), §10 Location, Open question 2
- **Files:** `Infra/Persistence/Seed/DataSeeder.cs`, `Infra/Persistence/Seed/Data/locations.json`, `Infra/Persistence/Seed/Data/services.json`
- **Acceptance:** idempotent (runs at startup, inserts only missing rows); system services (ownerId null) e.g. Điện (PER_UNIT_SIMPLE), Nước, Internet, Rác, Gửi xe with `nameSlug`; CONTRACT `HD{date}{counter}` and INVOICE `HDN{date}{counter}` configs (length 4, MONTHLY, propertyId null); provinces/districts/wards loaded.
- **Agent:** crud-scaffolder

### P1-11 · Initial migration ✅
- **Spec:** §1 Backend (code-first migrations)
- **Files:** `Infra/Persistence/Migrations/*`, `Api/Program.cs` (apply migrations + seed at startup in Development)
- **Acceptance:** `dotnet ef database update` on an empty DB creates all tables; app starts and seeds against docker Postgres.
- **Agent:** dotnet-implementer

### G1 · Phase gate ✅
- **Acceptance:** `dotnet build`, `dotnet test` green.
- **Agent:** test-runner

---

## Phase 2: Auth

### P2-01 · Token + password infrastructure ✅
- **Spec:** §1 Auth, §4 Tokens
- **Files:** `App/Abstractions/ITokenService.cs`, `App/Abstractions/IPasswordHasher.cs`, `Infra/Security/JwtTokenService.cs`, `Infra/Security/PasswordHasherAdapter.cs`, `Infra/Security/JwtOptions.cs`, `Api/Program.cs` (JwtBearer, `[Authorize]` by default)
- **Acceptance:** access token 60 min with `sub`, `username`; refresh token random 64 bytes, stored as SHA-256 hash, 7 days; all endpoints require auth unless `[AllowAnonymous]`.
- **Agent:** dotnet-implementer

### P2-02 · Register + login (with lockout) ✅
- **Spec:** §4 register, login; Open question 1
- **Files:** `App/Auth/IAuthService.cs`, `App/Auth/AuthService.cs`, `App/Auth/AuthDtos.cs`, `App/Auth/AuthValidators.cs`
- **Acceptance:** all register validation messages from §4; register returns tokens + user; wrong username or password → 401 `"Tên đăng nhập hoặc mật khẩu không đúng"`; inactive → `"Tài khoản đã bị khóa"`; 5 failures → locked 5 minutes; success resets the counter.
- **Agent:** dotnet-implementer

### P2-03 · Refresh rotation, logout, me, change password + controller ✅
- **Spec:** §4 refresh-token, logout, me, change-password, Tokens (web cookie)
- **Files:** `App/Auth/AuthService.cs`, `Api/Controllers/AuthController.cs`
- **Acceptance:** refresh revokes the old token and links `replacedByTokenId`; reuse of a revoked token revokes the whole chain and returns 401; refresh token is set/read from an httpOnly, Secure, SameSite=Strict cookie (body fallback for Swagger); logout revokes; change-password checks `"Mật khẩu hiện tại không đúng"` and revokes other refresh tokens.
- **Agent:** dotnet-implementer

### G2 · Phase gate ✅
- **Agent:** test-runner

---

## Phase 3: Property / Room / Services

### P3-01 · Room generator (pure) ✅
- **Spec:** §5.1 Create (room generation bullets)
- **Files:** `Domain/Rules/RoomGenerator.cs`, `Tests/RoomGeneratorTests.cs`
- **Acceptance:** 10 rooms / 3 floors → floors with 4,3,3 rooms named `Phòng 1..10` continuously, floor `"1".."3"`; no floors → `Phòng 1..N`, floor null; defaults (AVAILABLE, rent, deposit, due day `paymentDate ?? 5`).
- **Agent:** dotnet-implementer

### P3-02 · Service catalog ✅
- **Spec:** §5.3 Catalog, §3 Service
- **Files:** `App/Services/*` (catalog service, DTOs), `Api/Controllers/ServicesController.cs`
- **Acceptance:** `GET /api/services` returns active system services + my custom ones; `globalKey` searches by slug, accent-insensitive; `GET /api/services/default-selected`.
- **Agent:** crud-scaffolder

### P3-03 · Property services createOrUpdate ✅
- **Spec:** §5.3 Property services, §3 PropertyService
- **Files:** `App/Properties/PropertyServiceManager.cs`
- **Acceptance:** the three item cases of §5.3 behave as written; `removeIds` deletes mappings; runs inside the caller's transaction (no own commit).
- **Agent:** dotnet-implementer

### P3-04 · Property CRUD ✅
- **Spec:** §5.1, §2 Paging/Combo, §3 Property, §3 PropertyRoomsStatus
- **Files:** `App/Properties/*` (service, DTOs, validators), `Api/Controllers/PropertyController.cs`
- **Acceptance:** create = property (ownerId me) + services + generated rooms in one transaction; update with `removeServiceIds`; get with services; list with `statusRooms` and full address `"{address} - {ward} - {district} - {province}"`; delete guard message from §5.1; combo; paymentDate validation messages.
- **Agent:** dotnet-implementer

### P3-05 · Room CRUD + services + combo-contractable ✅
- **Spec:** §5.2, §3 Room, §3 Status groups
- **Files:** `App/Rooms/*`, `Api/Controllers/RoomsController.cs`
- **Acceptance:** list sorted by property name then room name, with `actions[]`, `pendingTaskCount`, `hasOverdueAlert`, `overdueAlertMessage` present (empty/false until P7-03); delete guard message from §5.2; `GET /{id}/services` uses the latest contract's services else the property's; `combo-contractable` excludes rooms with an open-ended slot-blocking contract, extra `{ propertyId, propertyName, rentAmount, status }`.
- **Agent:** dotnet-implementer

### P3-06 · Seed demo user + property ✅
- **Spec:** §12 phase 1 (demo user line), §5.1 Create
- **Files:** `Infra/Persistence/Seed/DataSeeder.cs`
- **Acceptance:** user `demo / Demo@123` exists with one property (default services, rooms from `RoomGenerator`); idempotent.
- **Agent:** crud-scaffolder

### G3 · Phase gate ✅
- **Agent:** test-runner

---

## Phase 4: Contracts

### P4-01 · Code generation 🔍 ✅
- **Spec:** §10 Code generation, §3 CodeConfig/CodeSequence
- **Files:** `Domain/Rules/CodeFormatter.cs` (pure: format + reset decision), `App/Abstractions/ICodeGenerator.cs`, `Infra/Codes/CodeGenerator.cs`, `Tests/CodeFormatterTests.cs`
- **Acceptance:** property config falls back to default; sequence row created on first use and locked `FOR UPDATE`; MONTHLY/YEARLY/WEEKLY(ISO)/NONE resets; `HD{date}{counter}` with `MMyy` and length 4 → `HD11260001`; no format → plain counter; must run inside the caller's transaction.
- **Agent:** dotnet-implementer

### P4-02 · Contract pure rules ✅
- **Spec:** §6.1 steps 2 and 6, §6.2 "move the contract after the pre-invoice", §6.5 Room release rule
- **Files:** `Domain/Rules/DateRangeRules.cs` (`Overlaps`), `Domain/Rules/ContractRules.cs` (`ResolveCreationOutcome`, `ResolveAfterPreInvoice`, `ResolveRoomAfterRelease`), `Tests/OverlapTests.cs`, `Tests/CreationOutcomeTests.cs`, `Tests/RoomReleaseTests.cs`
- **Acceptance:** inclusive-by-day overlap with null endDate = open-ended; outcome table of §6.1 step 6 (4 cases); room release returns AVAILABLE only when started AND no other ACTIVE AND room OCCUPIED/PENDING_DEPOSIT, never touches MAINTENANCE/UNAVAILABLE. Tests cover every branch.
- **Agent:** dotnet-implementer

### P4-03 · Pre-invoice builder (pure) ✅
- **Spec:** §7.1, §0.6
- **Files:** `Domain/Rules/PreInvoiceBuilder.cs`, `Tests/ProrationTests.cs`
- **Acceptance:** `isPrepaidRoom && deposit == 0` → no invoice; period startDate..end of month; due = today+1; full month → full rent; partial → `RoundMoney(rent / daysInMonth × occupiedDays)`; deposit line when > 0; no items → null; tests for 1st-of-month, mid-month, Feb leap year, last day.
- **Agent:** dotnet-implementer

### P4-04 · Change log writer ✅
- **Spec:** §3 ContractChangeLog/ContractChangeDetail
- **Files:** `App/Contracts/ContractChangeLogWriter.cs`
- **Acceptance:** `Write(contract, changeType, reason, actor, metadata?, oldStatus?, newStatus?)` adds a log row and a `status` detail row when the status changed; no own commit.
- **Agent:** dotnet-implementer

### P4-05 · Create contract 🔍 ✅
- **Spec:** §6.1, §3 Contract/ContractClient/ContractService/Client/Invoice/InvoiceItem, §2 phone normalization
- **Files:** `App/Contracts/ContractService.cs` (Create), `App/Contracts/ContractDtos.cs`, `App/Contracts/ContractValidators.cs`, `App/Contracts/ContractTransitions.cs` (shared: apply outcome to contract + room), `Api/Controllers/ContractController.cs`
- **Acceptance:** steps 1–7 of §6.1 in one transaction with all messages; client reused by (ownerId, normalized phone); pre-invoice saved as DRAFT with an INVOICE code; response = detail + `preInvoiceId`.
- **Agent:** dotnet-implementer

### P4-06 · Activate + terminate 🔍 ✅
- **Spec:** §6.4, §6.5, §3 Status groups
- **Files:** `App/Contracts/ContractService.cs` (Activate, Deactivate), `App/Contracts/ContractTransitions.cs`, `Api/Controllers/ContractController.cs`
- **Acceptance:** activate only from PENDING_START, room OCCUPIED, fails with the "đã có hợp đồng đang hoạt động" message; terminate validates reason/status, blocks with 409 and the exact `errors` payload of §6.5 (DRAFT included only when WAITING_PAYMENT_INVOICE); room release via `ResolveRoomAfterRelease`; optional terminationDate sets endDate; contract row locked; change log TERMINATE.
- **Agent:** dotnet-implementer

### P4-07 · Renew 🔍 ✅
- **Spec:** §6.6, §6.1 step 2
- **Files:** `App/Contracts/ContractService.cs` (Renew), `Api/Controllers/ContractController.cs`
- **Acceptance:** only ACTIVE/EXPIRED; new contract starts the day after the old endDate (error if old endDate is null), copies tenants, services and terms, deposit 0, overlap rule applied (excluding the old contract); old contract → ENDED if no unpaid invoice, else stays EXPIRED; change logs EXTEND on both.
- **Agent:** dotnet-implementer

### P4-08 · Contract edit, list, detail, history ✅
- **Spec:** §6.7 first two bullets
- **Files:** `App/Contracts/ContractService.cs` (Update, List, Get, GetByRoom, History), `Api/Controllers/ContractController.cs`
- **Acceptance:** list filters roomId/status/propertyId, search on code/tenant/room, newest first; detail includes services, tenants, room, invoices; edit rules and message of §6.7; history returns logs with details.
- **Agent:** dotnet-implementer

### P4-09 · Contract tenants endpoints ✅
- **Spec:** §6.7 Contract tenants, §2 phone normalization
- **Files:** `App/ContractClients/*`, `Api/Controllers/ContractClientsController.cs`
- **Acceptance:** add (duplicate message), list all/active, update, delete, move-out, move-in; primary tenant cannot be removed or moved out.
- **Agent:** dotnet-implementer

### P4-10 · Contract services endpoints ✅
- **Spec:** §5.3 Contract services
- **Files:** `App/ContractServices/*`, `Api/Controllers/ContractServicesController.cs`
- **Acceptance:** list all/enabled, update, delete, toggle, price, clone-from-property copies only missing services with enabled = true.
- **Agent:** crud-scaffolder

### R4 · Orchestrator review of §6 diffs ✅
- **Agent:** orchestrator

### G4 · Phase gate ✅
- **Agent:** test-runner

---

## Phase 5: Invoices & Payments

### P5-01 · Invoice pure rules ✅
- **Spec:** §5.4, §7.4 Calculation, §0.6
- **Files:** `Domain/Rules/ServiceAmountCalculator.cs`, `Domain/Rules/InvoicePaymentRules.cs` (`CalculateInvoicePayment`, `ResolveInvoiceStatus`), `Tests/ServiceCalculationTests.cs`, `Tests/PaymentCalcTests.cs`, `Tests/InvoiceStatusResolveTests.cs`
- **Acceptance:** each calculation method row of §5.4 incl. the meter error message; payment calc covers partial, full, carry-over with remaining > 0, carry-over with amount 0; status resolve covers PAID/PARTIALLY_PAID/OVERDUE/PENDING.
- **Agent:** dotnet-implementer

### P5-02 · Invoice draft defaults ✅
- **Spec:** §7.2 "Default form values"
- **Files:** `App/Invoices/InvoiceService.cs` (GetDraftForContract), `App/Invoices/InvoiceDtos.cs`, `Api/Controllers/InvoiceController.cs`
- **Acceptance:** `GET /api/invoice/draft-for-contract/{contractId}` returns rent line, one service line per enabled contract service with old reading, dueDate clamped and not before today, period today..+1 month.
- **Agent:** dotnet-implementer

### P5-03 · Create periodic invoice 🔍 ✅
- **Spec:** §7.2, §5.4 (write-back), §10 code generation
- **Files:** `App/Invoices/InvoiceService.cs` (Create), `App/Invoices/InvoiceValidators.cs`, `App/Invoices/MeterReadingWriter.cs`
- **Acceptance:** contract checks + messages; one non-cancelled invoice per contract per billing month; server recomputes every line and the total (client amounts ignored); carry-over debt rules (both branches) with `CARRY_OVER_DEBT` metadata and `preInvoiceId`; PENDING or DRAFT; meter readings written back when status is not DRAFT.
- **Agent:** dotnet-implementer

### P5-04 · Confirm draft + edit items ✅
- **Spec:** §7.3 confirm, items; §5.4 write-back
- **Files:** `App/Invoices/InvoiceService.cs` (Confirm, UpdateItems), `Api/Controllers/InvoiceController.cs`
- **Acceptance:** confirm DRAFT → PENDING (PENDING no-op, else message) and writes meter readings; edit items DRAFT only, carry-debt lines not editable, lines and totals recomputed.
- **Agent:** dotnet-implementer

### P5-05 · Record payment 🔍 ✅
- **Spec:** §7.4, §6.2 last bullet (contract move), §3 Payment
- **Files:** `App/Invoices/InvoicePaymentService.cs`, `Api/Controllers/InvoiceController.cs`
- **Acceptance:** lock invoice; status and amount messages of §7.4; DRAFT published in the same transaction (concurrency message); uses `CalculateInvoicePayment`; Payment row only when amount > 0; previous invoice in DEBT statuses → PAID, remaining 0; PAID + contract WAITING_PAYMENT_INVOICE → `ContractTransitions` move. Exposes an internal `ApplyPayment` reused by P5-08.
- **Agent:** dotnet-implementer

### P5-06 · Cancel invoice 🔍 ✅
- **Spec:** §7.5
- **Files:** `App/Invoices/InvoiceService.cs` (Cancel, plus an internal variant reused by P5-09), `Api/Controllers/InvoiceController.cs`
- **Acceptance:** reason required; lock; DRAFT/PENDING only; paidAmount 0; first invoice of a WAITING_PAYMENT_INVOICE contract rejected with the §7.5 message (except from the §6.3 flow); notes get `"Lý do hủy: {reason}"`.
- **Agent:** dotnet-implementer

### P5-07 · Invoice list/detail + payments endpoints ✅
- **Spec:** §7.3 list/get, §7.7
- **Files:** `App/Invoices/InvoiceService.cs` (List, Get), `App/Payments/*`, `Api/Controllers/PaymentController.cs`
- **Acceptance:** all list filters of §7.3 (statuses[], createdFrom/To inclusive by day, overdue=true) and search fields; detail includes contract, tenants, room, property, items, payments; payment update/delete return the exact §7.7 messages.
- **Agent:** dotnet-implementer

### P5-08 · Contract confirm-payment 🔍 ✅
- **Spec:** §6.2
- **Files:** `App/Contracts/ContractService.cs` (ConfirmPayment), `Api/Controllers/ContractController.cs`
- **Acceptance:** status check, target = oldest unpaid invoice, payment via `ApplyPayment`, return early if not PAID, move contract (ACTIVE conflict message), change log STATUS_CHANGE with the §6.2 reason; one transaction.
- **Agent:** dotnet-implementer

### P5-09 · Contract cancel-pre-invoice 🔍 ✅
- **Spec:** §6.3
- **Files:** `App/Contracts/ContractService.cs` (CancelPreInvoice), `Api/Controllers/ContractController.cs`
- **Acceptance:** reason message; lock contract; oldest DRAFT invoice (message); cancel via internal P5-06 variant; contract moved as §6.2; change log INVOICE_CANCEL with reason + metadata; one transaction.
- **Agent:** dotnet-implementer

### R5 · Orchestrator review of §7 diffs ✅
- **Agent:** orchestrator

### G5 · Phase gate ✅
- **Agent:** test-runner

---

## Phase 6: Status job

### P6-01 · Job decision helpers (pure) ✅
- **Spec:** §8.4 last line, rule table
- **Files:** `Domain/Rules/StatusSyncRules.cs` (`ShouldMarkOverdue`, `ResolveContractEndStatus`; reuse `ResolveRoomAfterRelease`), `Tests/StatusSyncRulesTests.cs`
- **Acceptance:** PENDING + dueDate < today → true; PARTIALLY_PAID → false; dueDate == today → false; end status ENDED/EXPIRED by unpaid flag.
- **Agent:** dotnet-implementer

### P6-02 · StatusSyncService 🔍 ✅
- **Spec:** §8.4 Rules + skeleton, §6.5 room release
- **Files:** `App/Jobs/IStatusSyncService.cs`, `App/Jobs/StatusSyncService.cs`, `App/Jobs/StatusSyncResult.cs`
- **Acceptance:** rules 1–5 in order; each entity in its own transaction with a row lock; errors logged and skipped (counted in `skipped`); `IgnoreQueryFilters` + explicit `ownerId` filter; SYSTEM change logs with the exact reasons; JobRun saved with counts; second run changes nothing.
- **Agent:** dotnet-implementer

### P6-03 · Hosted service + manual trigger ✅
- **Spec:** §8.4 Schedule + skeleton, Open question 3
- **Files:** `Infra/Jobs/StatusSyncHostedService.cs`, `Api/Controllers/JobsController.cs`, `Api/Program.cs`
- **Acceptance:** runs once at startup then on `5 0 * * *` Asia/Ho_Chi_Minh (Cronos); `POST /api/jobs/status-sync` runs for the current user only and returns the result; `GET /api/jobs/status-sync/last` returns the latest JobRun.
- **Agent:** dotnet-implementer

### P6-04 · Settle expired contract after payment
- **Spec:** §8.4 "Also re-run rule 5 …"
- **Files:** `App/Jobs/StatusSyncService.cs` (`SettleExpiredContract(contractId)`), `App/Invoices/InvoicePaymentService.cs`
- **Acceptance:** paying the last unpaid invoice of an EXPIRED contract ends it immediately and releases the room in the same request.
- **Agent:** dotnet-implementer

### R6 · Orchestrator review of §8.4 diffs
- **Agent:** orchestrator

### G6 · Phase gate
- **Agent:** test-runner

---

## Phase 7: Room actions, homepage, reports

### P7-01 · Room signal query ✅
- **Spec:** §8.1 Signal
- **Files:** `App/Rooms/RoomSignal.cs`, `Infra/Queries/RoomSignalQuery.cs`
- **Acceptance:** one query (or a small fixed number, no N+1) returns every field of the signal for a set of rooms, respecting ownership; actionable invoice priority and `currentPeriodInvoiceExists` match §8.1.
- **Agent:** dotnet-implementer

### P7-02 · Room action engine (pure) ✅
- **Spec:** §8.1 table + paragraph below
- **Files:** `Domain/Rules/RoomActionEngine.cs`, `Tests/RoomActionEngineTests.cs`
- **Acceptance:** each of the 8 action rows, priorities, urgency, severity; CONFIRM_PAYMENT is the only action when there is no active contract; creation-day clamp to month length; `pendingTaskCount`, `hasOverdueAlert`, messages; payload ids.
- **Agent:** dotnet-implementer

### P7-03 · Wire actions into room list ✅
- **Spec:** §5.2 list
- **Files:** `App/Rooms/RoomService.cs`
- **Acceptance:** room list items carry real actions from P7-01 + P7-02.
- **Agent:** dotnet-implementer

### P7-04 · Homepage summary ✅
- **Spec:** §8.2 summary
- **Files:** `App/Homepage/HomepageService.cs`, `App/Homepage/HomepageDtos.cs`, `Api/Controllers/HomepageController.cs`
- **Acceptance:** every field of `/summary`; occupancy 1 decimal; collectionRate ≤ 100; revenue excludes DRAFT/CANCELLED; optional `propertyId` (403 if foreign).
- **Agent:** dotnet-implementer

### P7-05 · Homepage room feed ✅
- **Spec:** §8.2 room-feed, §8.1
- **Files:** `App/Homepage/HomepageService.cs`, `Api/Controllers/HomepageController.cs`
- **Acceptance:** fields, `topAction` rule and sort order of §8.2; `limit` default 10.
- **Agent:** dotnet-implementer

### P7-06 · Homepage alerts ✅
- **Spec:** §8.2 alerts, §3 constants
- **Files:** `App/Homepage/HomepageService.cs`, `Api/Controllers/HomepageController.cs`
- **Acceptance:** 4 alert types with exact titles/messages; id `"{type}:{entityId}"`; sort by severity then date; `total` = sum of group counts; `limit` default 8.
- **Agent:** dotnet-implementer

### P7-07 · Reports ✅
- **Spec:** §8.3
- **Files:** `App/Reports/*`, `Api/Controllers/ReportController.cs`
- **Acceptance:** revenue last 12 months (expected/collected/outstanding, property filter, months with no data = 0); occupancy per property; debt list grouped by room/tenant with aging buckets 0–30 / 31–60 / >60.
- **Agent:** dotnet-implementer

### G7 · Phase gate ✅
- **Agent:** test-runner

---

## Phase 8: Files, profile, location, clients

### P8-01 · File storage + files API ✅
- **Spec:** §10 Files, §3 FileCollection/FileEntry, §9 public files
- **Files:** `App/Abstractions/IFileStorage.cs`, `Infra/Files/LocalFileStorage.cs`, `App/Files/*`, `Api/Controllers/FilesController.cs`
- **Acceptance:** single/multiple upload (≤10 files), category size + mime + extension limits; UUID names; public file anonymous by id; download; soft delete; ownership on collections.
- **Agent:** dotnet-implementer

### P8-02 · Room images ✅
- **Spec:** §5.2 Room images
- **Files:** `App/Rooms/RoomService.cs`, `App/Files/FileService.cs`
- **Acceptance:** uploading with category `room` and the room id creates/attaches `imageCollectionId`; room detail returns image urls.
- **Agent:** crud-scaffolder

### P8-03 · Profile ✅
- **Spec:** §10 Profile, §4 change-password
- **Files:** `App/Profile/*`, `Api/Controllers/ProfileController.cs`
- **Acceptance:** get/update (email lowercase, unique 409 message; phone unique); avatar upload replaces and quietly deletes the old file; remove avatar; change password reuses P2-03.
- **Agent:** crud-scaffolder

### P8-04 · Location API ✅
- **Spec:** §10 Location, §9
- **Files:** `App/Locations/*`, `Api/Controllers/LocationController.cs`
- **Acceptance:** anonymous `provinces`, `districts/{provinceCode}`, `wards/{districtCode}` combos.
- **Agent:** crud-scaffolder

### P8-05 · Clients CRUD ✅
- **Spec:** §10 Clients, §2 phone normalization, §3 Client
- **Files:** `App/Clients/*`, `Api/Controllers/ClientController.cs`
- **Acceptance:** owner-scoped CRUD with paging/search; phone normalized + unique per owner; delete blocked while in an ACTIVE/PENDING_START/WAITING_PAYMENT_INVOICE contract.
- **Agent:** crud-scaffolder

### G8 · Phase gate (backend complete) ✅
- **Acceptance:** all §12 unit tests listed under "Done when" exist and are green.
- **Agent:** test-runner

---

## Phase 9: Web frontend

### W-01 · Web scaffold ✅
- **Spec:** §1 Frontend
- **Files:** `web/package.json`, `web/vite.config.ts` (proxy `/api`), `web/tsconfig*.json`, `web/tailwind.config.ts`, `web/components.json` (shadcn), `web/src/main.tsx`, `web/src/App.tsx`, `web/eslint.config.js`
- **Acceptance:** `npm run build` and `npm run lint` pass; React Router, TanStack Query, RHF + Zod, shadcn base components installed.
- **Agent:** dotnet-implementer

### W-02 · API client, auth store, formatters, shared types ✅
- **Spec:** §2 envelope/paging/combo, §4 Tokens (web), §1 Frontend formats, §3 Enums
- **Files:** `web/src/lib/api.ts`, `web/src/lib/auth.ts`, `web/src/lib/format.ts` (`1.234.567 đ`, `dd/MM/yyyy`), `web/src/types/*.ts`, `web/src/lib/labels.ts` (Vietnamese status labels + badge colors)
- **Acceptance:** envelope unwrapped, errors raised with `message`/`errors`; access token in memory; one refresh on 401 then retry, concurrent 401s share one refresh; types mirror backend DTO names.
- **Agent:** dotnet-implementer

### W-03 · App shell + property selector ✅
- **Spec:** §1 Frontend layout
- **Files:** `web/src/layouts/AppLayout.tsx`, `web/src/components/Sidebar.tsx`, `web/src/components/PropertySelector.tsx`, `web/src/context/PropertyContext.tsx`, `web/src/routes.tsx`
- **Acceptance:** sidebar items exactly as §1; selector uses `/api/property/combo`, choice persisted per viewer and passed as `propertyId` to lists; layout usable from 1024 px down to mobile.
- **Agent:** dotnet-implementer

### W-04 · Login / Register ✅
- **Spec:** §4 register/login
- **Files:** `web/src/pages/auth/LoginPage.tsx`, `web/src/pages/auth/RegisterPage.tsx`, `web/src/components/RequireAuth.tsx`
- **Acceptance:** Zod rules mirror §4; server errors shown under fields/toast; redirects after login; protected routes redirect to login.
- **Agent:** dotnet-implementer

### W-05 · Dashboard ✅
- **Spec:** §8.2, §8.4 manual trigger, §12 phase 9 Dashboard
- **Files:** `web/src/pages/dashboard/*`, `web/src/components/RoomActionButtons.tsx`
- **Acceptance:** KPIs, room feed with action buttons (deep links/dialogs), alerts, last job run + "Đồng bộ trạng thái" button; the three homepage calls run in parallel.
- **Agent:** dotnet-implementer

### W-06 · Properties list + detail ✅
- **Spec:** §5.1 list/get/delete
- **Files:** `web/src/pages/properties/PropertyListPage.tsx`, `web/src/pages/properties/PropertyDetailPage.tsx`
- **Acceptance:** list with statusRooms badge and full address; detail with services and rooms; delete with confirmation and error message display.
- **Agent:** crud-scaffolder

### W-07 · Property create/edit wizard ✅
- **Spec:** §5.1 create/update, §5.3 property services, §10 Location
- **Files:** `web/src/pages/properties/PropertyFormPage.tsx`, `web/src/components/ServicePicker.tsx`, `web/src/components/LocationSelect.tsx`
- **Acceptance:** steps info → address (cascading combos) → services (default-selected, custom new) → rooms preview (same distribution as P3-01); edit sends `removeServiceIds`.
- **Agent:** dotnet-implementer

### W-08 · Rooms grid + forms ✅
- **Spec:** §5.2, §8.1
- **Files:** `web/src/pages/rooms/RoomGridPage.tsx`, `web/src/pages/rooms/RoomFormDialog.tsx`
- **Acceptance:** grid grouped by property/floor with status badges, overdue alert marker, action menu from `actions[]`; create/edit/delete room.
- **Agent:** dotnet-implementer

### W-09 · Contracts list + detail ✅
- **Spec:** §6.7, §6.8
- **Files:** `web/src/pages/contracts/ContractListPage.tsx`, `web/src/pages/contracts/ContractDetailPage.tsx`
- **Acceptance:** status filter + search; detail tabs: tenants (add/move-out/move-in), services (toggle/price), invoices, history; action buttons shown by status.
- **Agent:** dotnet-implementer

### W-10 · Contract create wizard ✅
- **Spec:** §6.1, §5.2 services + combo-contractable
- **Files:** `web/src/pages/contracts/ContractCreatePage.tsx`, `web/src/pages/contracts/steps/*.tsx`
- **Acceptance:** steps room → tenants (one primary) → services (prefilled from `/rooms/{id}/services`) → terms → review; overlap/other server errors shown; redirect to detail, offering confirm-payment when `preInvoiceId` is set.
- **Agent:** dotnet-implementer

### W-11 · Contract dialogs ✅
- **Spec:** §6.2, §6.3, §6.4, §6.5, §6.6
- **Files:** `web/src/pages/contracts/dialogs/*.tsx`
- **Acceptance:** confirm payment (amount, method, carry-over), cancel pre-invoice (reason), activate, terminate (on 409 lists blocking invoices with links), renew.
- **Agent:** dotnet-implementer

### W-12 · Invoices list ✅
- **Spec:** §7.3 list, §7.6 UI rules
- **Files:** `web/src/pages/invoices/InvoiceListPage.tsx`
- **Acceptance:** filters (status multi, date range, overdue), search, overdue badge with days late.
- **Agent:** crud-scaffolder

### W-13 · Invoice create form with live preview ✅
- **Spec:** §7.2, §5.4
- **Files:** `web/src/pages/invoices/InvoiceCreatePage.tsx`, `web/src/lib/serviceCalc.ts`
- **Acceptance:** loads draft-for-contract defaults; per-method inputs (people, quantity, new meter reading with old shown); live preview total (preview only, server total wins); save as draft or publish.
- **Agent:** dotnet-implementer

### W-14 · Invoice detail + dialogs ✅
- **Spec:** §7.3 confirm/items, §7.4, §7.5, §7.6
- **Files:** `web/src/pages/invoices/InvoiceDetailPage.tsx`, `web/src/pages/invoices/dialogs/*.tsx`
- **Acceptance:** items, payments, carried debt line; confirm draft; edit items (DRAFT); pay dialog with "Ghi nợ vào tháng sau" (= isCarryOver, allows 0); cancel dialog with reason; buttons follow §7.6 UI rules.
- **Agent:** dotnet-implementer

### W-15 · Tenants page ✅
- **Spec:** §10 Clients
- **Files:** `web/src/pages/clients/*`
- **Acceptance:** list/search, create/edit, delete with blocked-message display.
- **Agent:** crud-scaffolder

### W-16 · Reports page ✅
- **Spec:** §8.3
- **Files:** `web/src/pages/reports/*`
- **Acceptance:** 12-month revenue chart + table, occupancy per property, debt list with aging buckets; property filter.
- **Agent:** dotnet-implementer

### W-17 · Profile page ✅
- **Spec:** §10 Profile, §4 change-password
- **Files:** `web/src/pages/profile/*`
- **Acceptance:** edit info, avatar upload/remove, change password form.
- **Agent:** crud-scaffolder

### G9 · Phase gate ✅
- **Acceptance:** `npm run build` and `npm run lint` pass.
- **Agent:** test-runner

---

## Phase 10: Done-when checks (§12)

### Z-01 · Full build + tests ✅
- **Acceptance:** `dotnet build`, `dotnet test` (overlap, creation outcome, room release, proration, service calculation, payment calc, invoice status resolve, room actions, job helpers), `npm run build` all green.
- **Agent:** test-runner

### Z-02 · Vietnamese message audit ✅
- **Spec:** §0 header, §4–§8 messages
- **Acceptance:** grep the API and web for English user-facing strings; every message quoted in the brief appears verbatim in the code.
- **Agent:** test-runner

### Z-03 · Manual smoke flow
- **Spec:** §12 Done when
- **Acceptance:** in the browser: register → create property → create contract (deposit) → confirm payment → create invoice → partial pay with carry-over → next invoice shows the debt line → run status sync → terminate contract.
- **Agent:** orchestrator (with the user)
