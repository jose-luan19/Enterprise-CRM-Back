# Enterprise CRM — data model and business rules

> English reference for repository readers. This document describes the current implementation; it is not a substitute for source code and does not claim that unimplemented features exist.

## 1. Overview

The backend uses ASP.NET Core Identity with `Guid` keys, Entity Framework Core, and SQL Server. Persistence is separated into two schemas:

| Schema | Responsibility |
|---|---|
| `identity` | Users, global roles, Identity support tables, and refresh tokens. |
| `crm` | Organizations, memberships, invitations, and CRM operational data. |

`ApplicationDbContext` derives from `IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>`. EF configurations are discovered through `ApplyConfigurationsFromAssembly`. `DatabaseConventions` sets `crm` as the default schema and applies date/decimal conventions and soft-delete filters; explicit configurations specify table schemas and table-specific rules.

```mermaid
erDiagram
	ApplicationUser ||--o{ OrganizationMember : participates
	Organization ||--o{ OrganizationMember : has
	OrganizationRole ||--o{ OrganizationMember : assigned
	Organization ||--o{ OrganizationInvitation : receives
	OrganizationRole ||--o{ OrganizationInvitation : grants
	ApplicationUser ||--o{ OrganizationInvitation : creates
	Organization ||--o{ Customer : owns
	Organization ||--o{ PipelineStage : defines
	Organization ||--o{ Opportunity : owns
	Customer ||--o{ Opportunity : relates
	PipelineStage ||--o{ Opportunity : stages
	Organization ||--o{ Task : owns
	Customer o|--o{ Task : relates
	Opportunity o|--o{ Task : relates
	Organization ||--o{ Activity : records
	Customer ||--o{ Activity : concerns
	Opportunity o|--o{ Activity : concerns
	ApplicationUser ||--o{ Activity : performs
	Organization ||--o{ AuditLog : scopes
	ApplicationUser o|--o{ AuditLog : actor
	ApplicationUser ||--o{ RefreshToken : owns
```

The diagram describes conceptual relationships; delete behaviors and composite foreign keys are specified below. EF relationships may exist without collection navigation properties on CLR entities.

## 2. Identity and authorization: separate domains

### 2.1 Global Identity roles

`ApplicationUser` derives from `IdentityUser<Guid>` and adds required `FirstName` and `LastName` properties (maximum 100 characters each) and calculated `FullName`.

Native Identity tables are mapped to `identity`:

- `AspNetUsers`
- `AspNetRoles`
- `AspNetUserRoles`
- `AspNetUserClaims`
- `AspNetUserLogins`
- `AspNetRoleClaims`
- `AspNetUserTokens`

Core columns come from the native Identity model. `AspNetUsers` contains `Id`, `UserName`, `NormalizedUserName`, `Email`, `NormalizedEmail`, email/phone confirmation flags, `PasswordHash`, `SecurityStamp`, `ConcurrencyStamp`, lockout fields, two-factor authentication, and failed-access count, plus `FirstName` and `LastName`. `AspNetRoles` contains `Id`, `Name`, `NormalizedName`, and `ConcurrencyStamp`; claims/login/token tables store identifiers and values defined by Identity. `AspNetUserRoles` relates users and global roles through the native composite key. Identity mappings are supplied by ASP.NET Core Identity, in addition to the explicitly configured schema and custom fields above.

The only global application role currently registered is `PlatformAdmin`. `PlatformRoleSeeder` uses `RoleManager<IdentityRole<Guid>>` during startup and creates the role only if it does not already exist. Its Identity `Id` is a runtime-generated `Guid`; this is not `HasData` and does not assign the role to any user. The operation assumes that the database and Identity tables are available: the seeder does not create schemas, run migrations, or update the database.

Use the native global authorization convention `[Authorize(Roles = "PlatformAdmin")]`. A global role does not represent organization membership.

### 2.2 Organization roles

Organization roles are a shared application catalog, not Identity roles.

| `OrganizationRoleType` | Persisted Id | Code | Name | Description | Order |
|---|---:|---|---|---|---:|
| `Owner` | 1 | `OWNER` | Owner | Full control of the organization | 1 |
| `Admin` | 2 | `ADMIN` | Admin | Organization administration | 2 |
| `Manager` | 3 | `MANAGER` | Manager | Team management | 3 |
| `Sales` | 4 | `SALES` | Sales | Sales operations | 4 |
| `Viewer` | 5 | `VIEWER` | Viewer | Read-only access | 5 |

`OrganizationRoleType` is the single source of role identifiers (1–5). `OrganizationRole.Id`, `OrganizationMember.OrganizationRoleId`, and `OrganizationInvitation.OrganizationRoleId` use this enum in the domain and are converted to `int` for SQL persistence. `OrganizationRoleCodes` contains only textual codes used by policies; it does not duplicate numeric identifiers.

`crm.OrganizationRoles` contains `Id`, `Code`, `Name`, `Description`, `IsSystem`, `IsActive`, and `DisplayOrder`. `Code` has unique index `UX_OrganizationRoles_Code`. The five rows are static `HasData` in `OrganizationRoleConfiguration`, using enum values as IDs and constant metadata. EF Core therefore recognizes them as model seed data and includes them in a future migration. There is no competing runtime seeder for this catalog. The entity is not soft-deletable; it can be disabled through `IsActive`.

## 3. CRM table structures

Entities derived from `BaseEntity` inherit `Id` (`Guid`), `CreatedAt`, and `UpdatedAt`. `CreatedAt` is initialized in UTC; EF date conversion normalizes `DateTime` values to UTC and marks values as UTC when reading. Optional fields are marked below. Explicitly configured enums are stored as `int`.

### `crm.Organizations`

| Field | Rule |
|---|---|
| `Id`, `CreatedAt`, `UpdatedAt` | `BaseEntity` fields; primary key is `Id`. |
| `Name` | Required, max 200; constructor trims surrounding whitespace. |
| `Document` | Required, max 32; constructor trims surrounding whitespace; unique index `UX_Organizations_Document`. |
| `Slug` | Optional, max 100; filtered unique index `UX_Organizations_Slug` (`Slug IS NOT NULL`). |
| `Status` | `OrganizationStatusEnum` stored as `int`, default `Active` (1): `Active`, `Suspended`, `Closed`. |

Organization is not soft-deletable. `Suspend()` and `Activate()` reject transitions from `Closed`; `Close()` sets `Closed`.

### `crm.OrganizationRoles`

| Field | Rule |
|---|---|
| `Id` | `OrganizationRoleType` PK, stored as `int`; fixed values 1–5. |
| `Code` | Required, max 32, unique. |
| `Name` | Required, max 64. |
| `Description` | Required, max 256. |
| `IsSystem`, `IsActive`, `DisplayOrder` | Required; the five initial records are system roles and active. |

This is a shared catalog across organizations and has no `OrganizationId`.

### `crm.OrganizationMembers`

| Field | Rule |
|---|---|
| `Id`, `CreatedAt`, `UpdatedAt` | Base fields; PK `Id`. |
| `OrganizationId` | Required; FK to organization, `Restrict`. |
| `UserId` | Required; FK to `identity.AspNetUsers`, `Restrict`. |
| `OrganizationRoleId` | Required; FK to `OrganizationRoles`, enum persisted as `int`, `Restrict`. |
| `Status` | `MembershipStatusEnum` stored as `int`, default `Pending`: `Pending=1`, `Active=2`, `Suspended=3`, `Removed=4`. |
| `JoinedAt` | Optional. A newly accepted membership receives the acceptance timestamp. |

Unique index `UX_OrganizationMembers_OrganizationId_UserId` prevents more than one membership per user and organization. `OrganizationMember` is not soft-deletable: removal is a status (`Removed`), preserving the row and its history.

### `crm.OrganizationInvitations`

| Field | Rule |
|---|---|
| `Id`, `CreatedAt`, `UpdatedAt` | Base fields; PK `Id`. |
| `OrganizationId`, `CreatedByUserId` | Required; FKs to organization and `ApplicationUser`, both `Restrict`. |
| `OrganizationRoleId` | `OrganizationRoleType`, persisted as `int`; required FK to role catalog, `Restrict`. |
| `Email`, `NormalizedEmail` | Required, max 320; domain trims email and creates invariant-uppercase normalized value. |
| `TokenHash` | Required, max 128; unique index `UX_OrganizationInvitations_TokenHash`. Plaintext token is not persisted. |
| `ExpiresAt` | Required; must be in the future at creation time. |
| `AcceptedAt` | Optional; set on acceptance. |
| `Status` | Enum stored as `int`, default `Pending`: `Pending=1`, `Accepted=2`, `Expired=3`, `Revoked=4`. |
| `ConcurrencyVersion` | Required EF concurrency token; incremented on state changes. |

Indexes: `UX_OrganizationInvitations_PendingEmail` is unique on `(OrganizationId, NormalizedEmail)` while `Status = 1`; `IX_OrganizationInvitations_Status_ExpiresAt` supports queries by organization, status, and expiration. The filtered unique index prevents duplicate pending invitations for one email/organization; another invitation may be created after the previous one stops being pending.

### `crm.Customers`

Inherits `BaseEntity` and `SoftDeletableEntity`.

| Field | Rule |
|---|---|
| `OrganizationId` | Required; FK to organization, `Restrict`. |
| `Name` | Required, max 200. |
| `Document` | Required, max 32. No global unique index is declared in this configuration. |
| `Email` | Required, max 320. |
| `Phone` | Required, max 32. |
| `Website` | Optional, max 2048. |
| `CreatedByUserId` | Required; FK to user, `Restrict`. |
| `Type`, `Status` | `CustomerTypesEnum` and `CustomerStatusEnum`, stored as `int`. |
| `IsDeleted`, `DeletedAt`, `DeletedByUserId` | Soft-delete metadata; `IsDeleted` defaults to `false`; deleted-by is optional and its user FK is `Restrict`. |

Index `IX_Customers_OrganizationId_IsDeleted`. Alternate key `(OrganizationId, Id)` supports composite foreign keys from other tenant-owned entities. Named global filter `CustomerSoftDelete` hides deleted customers in ordinary queries.

### `crm.PipelineStages`

Inherits `BaseEntity` and `ActivatableEntity`.

| Field | Rule |
|---|---|
| `OrganizationId` | Required; FK to organization, `Restrict`. |
| `Name` | Required, max 100. |
| `DisplayOrder` | Required. |
| `IsActive` | Required, defaults to `true`. |

PK `Id` and alternate key `(OrganizationId, Id)`. Index `IX_PipelineStages_OrganizationId_DisplayOrder`.

### `crm.Opportunities`

Inherits `BaseEntity` and `SoftDeletableEntity`.

| Field | Rule |
|---|---|
| `OrganizationId` | Required; FK to organization, `Restrict`. |
| `CustomerId`, `PipelineStageId` | Required; composite FKs include `OrganizationId`, preventing cross-tenant references. Customer uses `ClientNoAction`; stage uses `Restrict`. |
| `AssignedToUserId` | Optional; FK to user, `Restrict`. The FK alone does not prove that the user is a member of this organization. |
| `Title` | Required, max 200. |
| `Description` | Optional, max 4000. |
| `Amount` | Required, `decimal(18,2)`. |
| `Currency` | Required, max 3. |
| `Status` | `OpportunityStatusEnum` stored as `int`. |
| `ExpectedClosingDate`, `ClosedAt` | First is `DateOnly?`; second is `DateTime?`, normalized to UTC. |
| Soft-delete fields | `IsDeleted` defaults to `false`, plus `DeletedAt` and `DeletedByUserId`. |

PK `Id`, alternate key `(OrganizationId, Id)`, index `IX_Opportunities_OrganizationId_IsDeleted`, filter `OpportunitySoftDelete`.

### `crm.Tasks`

Inherits `BaseEntity` and `SoftDeletableEntity`.

| Field | Rule |
|---|---|
| `OrganizationId` | Required; FK to organization, `Restrict`. |
| `Title` | Required, max 200. |
| `Description` | Optional, max 4000. |
| `AssignedToUserId` | Optional; FK to user, `Restrict`; does not validate membership through the FK. |
| `RelatedCustomerId`, `RelatedOpportunityId` | Optional; composite FKs include `OrganizationId`, preserving tenant integrity when populated; `Restrict`. |
| `DueDate` | Optional, `DateOnly?`. |
| `Status`, `Priority` | `TaskStatusEnum` and `TaskPriorityEnum`, stored as `int`. |
| `CompletedAt` | Optional `DateTime?`, normalized to UTC. |
| Soft-delete fields | `IsDeleted` defaults to `false`, plus `DeletedAt` and `DeletedByUserId`. |

Index `IX_Tasks_OrganizationId_IsDeleted`; named global filter `TaskSoftDelete`.

### `crm.Activities`

Inherits `BaseEntity` (not soft-deletable).

| Field | Rule |
|---|---|
| `OrganizationId` | Required; FK to organization, `Restrict`. |
| `CustomerId` | Required; composite FK `(OrganizationId, CustomerId)` to customer; `ClientNoAction`. |
| `OpportunityId` | Optional; composite FK `(OrganizationId, OpportunityId)`; `Restrict`. |
| `UserId` | Required in both domain and EF; FK to user, `Restrict`. |
| `Type` | `ActivityTypesEnum` stored as `int`. |
| `Subject` | Required, max 200. |
| `Description` | Optional, max 4000. |
| `OccurredAt` | Required `DateTime`, normalized to UTC. |

Index `IX_Activities_OrganizationId_OccurredAt`. Required `UserId` is intentional and consistent with the required FK.

### `crm.AuditLogs`

Inherits `BaseEntity`; records are historical and are not soft-deletable.

| Field | Rule |
|---|---|
| `OrganizationId` | Required; FK to organization, `Restrict`. |
| `UserId` | Optional; FK to user, `Restrict`. |
| `ActorType` | `AuditActorTypesEnum` stored as `int`: `User=1`, `System=2`. |
| `EntityName`, `Action` | Required, max 128 and 64. |
| `EntityId` | Required `Guid` identifying the audited entity. |
| `OldValues`, `NewValues` | Optional; JSON for changed values. |
| `CorrelationId` | Optional `Guid`. |

Constraint `CK_AuditLogs_ActorType_UserId`: User actors require `UserId`; System actors require it to be null. Index `IX_AuditLogs_OrganizationId_CreatedAt`. Normal application operations cannot physically delete or modify audit logs.

### `identity.RefreshTokens`

Inherits `BaseEntity`.

| Field | Rule |
|---|---|
| `UserId` | Required; FK to `AspNetUsers`, `Cascade`. This permits physical refresh-token deletion with its user. |
| `TokenHash` | Required, max 128; unique index `UX_RefreshTokens_TokenHash`. |
| `ExpiresAt` | Required UTC `DateTime`. |
| `RevokedAt` | Optional UTC `DateTime?`. |
| `ReplacedByTokenHash` | Optional, max 128. |

Refresh tokens are the exception to the application's normal prohibition on physical deletion.

## 4. Tenant integrity and relationships

Entities referencing organization-owned records carry `OrganizationId`. `Customers`, `Opportunities`, and `PipelineStages` expose alternate keys `(OrganizationId, Id)`; composite FKs from opportunities, activities, and tasks use the same `OrganizationId` as the dependent. The database therefore rejects, for example, an opportunity in organization A that points to a customer or stage in organization B. Tasks and activities likewise cannot reference customers/opportunities from another tenant.

`ApplicationUser` relationships are direct FKs to Identity. `AssignedToUserId` on opportunities/tasks has no composite constraint to `OrganizationMembers`; therefore, a valid user FK does not prove the user is an active member of the tenant. There are currently no assignment commands/handlers in the repository. Any future operation that assigns a user must validate an `Active` membership for the target user and the same organization before saving. FKs also do not replace organization scoping in queries or authorization checks.

General CRM delete behavior is `Restrict` or `ClientNoAction` to preserve history and avoid accidental cascades; the explicit exception is `RefreshTokens -> ApplicationUser` with cascade.

## 5. Onboarding and membership lifecycle

There is no direct/self-service organization join flow. The former `JoinOrganizationCommand`, handler, and repository have been removed. The flows are:

1. An existing Identity user creates an organization; creation and initial membership happen in the same serializable transaction. The creator receives an `Active` membership, `Owner` role, and current `JoinedAt`. The service verifies that the Owner catalog role is active.
2. An active member of an active organization requests an invitation. The service validates the inviter's active membership, active role, and authority to grant the requested role. The requested organization and role must also be active.
3. A cryptographically random token is generated. Plaintext is returned once in `OrganizationInvitationTicket`; only its hexadecimal SHA-256 hash is stored. Hash comparison uses constant-time equality.
4. Acceptance rejects an invalid, expired, revoked, already accepted invitation, or an invitation for an inactive organization/role. Expiration by timestamp blocks acceptance even when status is still `Pending`; the domain can explicitly persist status `Expired`. The accept path does not automatically change an expired pending invitation's status to `Expired`.
5. The user is looked up by email. If an Identity user already exists, acceptance requires an authenticated request whose user ID is that exact account and whose authenticated email matches the normalized invitation email. A leaked bearer invitation therefore cannot attach an existing account through a different user's session or an anonymous request. The invitation token remains validated and consumed once. New users can be created through the invitation flow and must provide first name, last name, and a password that satisfies Identity; an authenticated user with a different email cannot use the invitation to create a second account. A membership is created only after valid invitation acceptance, with exactly the `OrganizationRoleId` stored on that invitation.
6. If a `Removed` (or `Pending`) membership already exists, that row is reactivated and its role is updated to the newly accepted invitation role. Existing `JoinedAt` is retained as the first-join history; if it was null, `Activate()` sets it to the current time. An `Active` or `Suspended` membership is not duplicated/reactivated; acceptance is rejected.
7. Acceptance uses a serializable transaction, membership unique index, and invitation concurrency token to reduce duplicate and concurrent use. The unique database index is the final membership uniqueness guarantee.

Membership removal is a status change, not physical deletion. Role changes require a value defined by `OrganizationRoleType`. There are currently no member-removal, suspension, or role-change application operations, so there is no last-Owner guard yet. When those operations are added, they must prevent removal, suspension, or demotion of the final active Owner. The check and state change must run in a database transaction with serialization/concurrency protection so concurrent requests cannot each observe another Owner and leave the organization without one. Multiple active Owners are allowed; the invariant is at least one active Owner.

## 6. Organization authorization and role grants

Policies configured in `OrganizationRolePolicies` are:

| Policy | Roles that satisfy it |
|---|---|
| `Organization.Owner` | Owner |
| `Organization.Admin` | Owner, Admin |
| `Organization.Manager` | Owner, Admin, Manager |
| `Organization.Sales` | Owner, Admin, Manager, Sales |
| `Organization.Viewer` | Owner, Admin, Manager, Sales, Viewer |
| `Organization.InviteMember` | Grant-specific check against the requested role route value. |

The organization authorization handler does not trust JWT organization-role claims: it requires an authenticated user, valid `NameIdentifier`, `organizationId` route value, existing `Active` membership, `Active` organization, active associated role, and a role allowed by the policy.

For invitations, the central `OrganizationRoleGrantPolicy` matrix is:

| Grantor | Roles they may grant |
|---|---|
| Owner | Every active role in the catalog. |
| Admin | Manager, Sales, Viewer. |
| Manager | Sales, Viewer. |
| Sales / Viewer | None. |

The policy handler checks the `organizationRoleId` route value, and invitation creation repeats the domain authorization check. Endpoints that create invitations must apply the policy. No `[Authorize]` attributes applying these policies were found in the current code review; having a policy and handler does not protect a route unless the route requests that policy. Endpoints must also require authentication/global authorization as appropriate.

## 7. Seeding and startup

- **Organization roles:** `HasData` in `OrganizationRoleConfiguration`; fixed IDs and values; inserts are generated by a future migration. No parallel runtime mechanism.
- **PlatformAdmin:** `PlatformRoleSeeder` uses `RoleManager`, idempotently checking whether the role exists. Its ID is a runtime `Guid`, not `HasData`; no users are automatically assigned this role.
- The Identity startup seeder requires a database with the necessary tables already created. It does not replace the first migration or `database update`. The API currently executes the idempotent seeder during every startup before `app.Run()`, so first deployment must provision the database/schema and apply migrations before starting the API. Recommended order: create/apply migration; ensure Identity schema/tables exist; start the API and let the seeder run; then route traffic to the API. Starting the API before the initial migration can fail because `AspNetRoles` is missing.
- `DefaultConnection` is used for SQL Server; do not put credentials in source code or committed documentation.

## 8. Dates, enums, filters, and EF conventions

- `DateTime` and `DateTime?` conversions treat values as UTC: Local values are converted to UTC; `Unspecified` values are marked UTC; materialized values have UTC `Kind`. `DateOnly` is not handled by this converter.
- Default decimal precision is `decimal(18,2)` when no explicit precision exists. `Opportunity.Amount` explicitly declares `(18,2)`.
- Explicitly configured enums are stored numerically as `int`; `OrganizationRoleType` identifiers are also `int` in the database.
- Entity soft-delete filters apply directly to Customer, Opportunity, and Task. Activity does not support independent soft deletion, but its visibility is affected by the soft-delete status of its related Customer. OrganizationRole has no soft-delete filter.
- `HistoricalQueryExtensions.IncludeCustomerForHistory()` ignores the named customer soft-delete filters to include historical customer relations for opportunities/activities. It ignores `CustomerSoftDelete` for opportunities and both `CustomerSoftDelete` and `ActivityCustomerSoftDelete` for activities. It does not disable unrelated soft-delete filters.
- `DatabaseConventions.Apply` runs before `ApplyConfigurationsFromAssembly`; specific configurations explicitly define table/property behavior where needed.

### Current values of other persisted enums

These numeric values are part of the persistence contract; changing or reordering enum members without a compatibility plan can reinterpret existing records.

| Enum | Values |
|---|---|
| `OrganizationStatusEnum` | `Active=1`, `Suspended=2`, `Closed=3` |
| `MembershipStatusEnum` | `Pending=1`, `Active=2`, `Suspended=3`, `Removed=4` |
| `InvitationStatusEnum` | `Pending=1`, `Accepted=2`, `Expired=3`, `Revoked=4` |
| `CustomerTypesEnum` | `Individual=1`, `Company=2` |
| `CustomerStatusEnum` | `Active=1`, `Inactive=2`, `Prospect=3`, `Archived=4` |
| `OpportunityStatusEnum` | `Open=1`, `Won=2`, `Lost=3` |
| `TaskStatusEnum` | `Pending=1`, `InProgress=2`, `Completed=3`, `Cancelled=4` |
| `TaskPriorityEnum` | `Low=1`, `Medium=2`, `High=3`, `Urgent=4` |
| `ActivityTypesEnum` | `Call=1`, `Meeting=2`, `Email=3`, `Note=4`, `Other=5` |
| `AuditActorTypesEnum` | `User=1`, `System=2` |

`OrganizationRoleType` values are listed with the organization roles in section 2.2.

## 9. Soft delete and auditing

`ApplicationDbContext.SaveChanges` and its variants call `PrepareDeleteOperations`:

- Deleting an `ISoftDeletable` entity through the change tracker becomes an update of `IsDeleted`, `DeletedAt`, `DeletedByUserId`, and `UpdatedAt`; a valid actor from `ICurrentActorService` is required.
- Restoring a soft-deleted entity also requires a valid actor.
- Physical deletion of `RefreshToken` is permitted.
- Physical deletion of other tracked entities is rejected by the normal policy; `AuditLog` also cannot be modified by normal operations.
- `AuditSaveChangesInterceptor` creates audit records for tracked `BaseEntity` changes, excluding `AuditLog` and `RefreshToken`; actions include Created, Updated, Deleted, SoftDeleted, and Restored. It stores old/new values as JSON and excludes properties whose names contain `password`, `token`, `secret`, or `credential`.
- System actors use `ActorType=System` and `UserId=NULL`; User actors require `UserId`. A database check constraint enforces this consistency.

**Important limitation:** `ExecuteDeleteAsync`, direct SQL, database jobs, and other commands that bypass `SaveChanges` do not run soft-delete conventions or the audit interceptor. Database foreign keys still apply to direct SQL, but filters, authorization, auditing, and tenant rules not represented as database constraints must be preserved by code that bypasses the context.

## 10. Implementation map

- Context, Identity schemas, and configuration discovery: `src/Infrastructure/Persistence/Context/ApplicationDbContext.cs`.
- Conventions and deletion policy: `src/Infrastructure/Persistence/Conventions/DatabaseConventions.cs`.
- Table configurations: `src/Infrastructure/Persistence/Configurations/`.
- Domain entities and enums: `src/Domain/Entities/` and `src/Domain/Enums/`.
- Onboarding: `src/Infrastructure/Persistence/Services/OrganizationOnboardingService.cs` and `src/Application/Features/`.
- Authorization: `src/Infrastructure/Authorization/Handlers/`, `Policies/`, and `Requirements/`.
- Identity: `src/Infrastructure/Identity/Models/`, `Services/`, and `Seeding/`.
- Global role seeder: `src/Infrastructure/Identity/Seeding/PlatformRoleSeeder.cs` and `src/Enterprise-CRM-Back/Program.cs`.
- Model and onboarding tests: `tests/IntegrationTests/ApplicationModelTests.cs` and `tests/IntegrationTests/OrganizationOnboardingTests.cs`.

## 11. First migration

This document does not create or apply a migration. When you choose to do so, the commands already listed in the README, run from the repository root, are:

```powershell
dotnet ef migrations add InitialCreate --project .\src\Infrastructure\Infrastructure.csproj --startup-project .\src\Enterprise-CRM-Back\Enterprise-CRM-Back.API.csproj --output-dir Persistence\Migrations
dotnet ef database update --project .\src\Infrastructure\Infrastructure.csproj --startup-project .\src\Enterprise-CRM-Back\Enterprise-CRM-Back.API.csproj
```

The first command generates migration artifacts; the second applies changes to the database. Review the connection string, startup project, and generated migration diff before running the second command.
