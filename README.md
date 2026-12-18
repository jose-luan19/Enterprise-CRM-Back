# Enterprise-CRM-Back

## Database model

The application stores ASP.NET Core Identity data in the `identity` schema and CRM data in the `crm` schema. Global platform roles use the native Identity role tables. Organization roles are shared catalog rows seeded through EF Core model data and are assigned to memberships through `OrganizationRoleId`.

CRM relationships that reference organization-owned records use composite foreign keys containing `OrganizationId`. This keeps related customers, opportunities, pipeline stages, tasks, and activities within the same tenant at the database level. Organizations are created with an active Owner membership. Entry into an existing organization is invitation-only; accepting a valid invitation creates the membership with the invitation's role. Removed memberships are reactivated by invitation, receive the newly invited role, and keep their original `JoinedAt` as the first-join history. Invitation endpoints should apply the configured `Organization.InviteMember` policy, which checks active membership and the requested role; owners can grant any catalog role, admins can grant Manager/Sales/Viewer, and managers can grant Sales/Viewer.

Detailed reference: [data model and business rules (English)](docs/data-model-and-business-rules.md).


## Deletion and audit behavior

Normal `SaveChanges` operations convert deletes of `ISoftDeletable` entities into audited soft deletes. `RefreshToken` is intentionally excluded so it can be physically deleted, including by its user foreign key cascade. Audit records and organization role definitions are not soft-deletable, and normal tracked physical deletion of other entities is rejected.

`ExecuteDeleteAsync`, raw SQL, and database-side operations bypass the `SaveChanges` deletion and audit conventions. Callers using those APIs must explicitly preserve soft-delete, audit, retention, and tenant-integrity requirements. Database foreign keys still apply to direct SQL operations.

## First database migration

After reviewing the model, create the initial migration and apply it manually from the repository root:

```powershell
dotnet ef migrations add InitialCreate --project .\src\Infrastructure\Infrastructure.csproj --startup-project .\src\Enterprise-CRM-Back\Enterprise-CRM-Back.API.csproj --output-dir Persistence\Migrations
dotnet ef database update --project .\src\Infrastructure\Infrastructure.csproj --startup-project .\src\Enterprise-CRM-Back\Enterprise-CRM-Back.API.csproj
```
