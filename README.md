"# Campus Events Management System (CEMS)

CEMS is an ASP.NET Core MVC application for browsing, publishing, registering for, and administering campus events. It uses ASP.NET Core Identity for accounts and roles, Entity Framework Core for persistence, and provider-specific database configurations for local development and production.

## Requirements

- .NET 10 SDK
- Git
- SQLite for local development (included through EF Core)

## Clone, build, and run locally

```powershell
git clone https://github.com/Nataliesha5188/CampusEvents.git
Set-Location CampusEvents
dotnet restore .\CampusEvents.slnx
dotnet build .\CampusEvents.csproj --configuration Release
dotnet run --project .\CampusEvents.csproj
```

The local application is available at the URL printed by `dotnet run`. It uses `app.db` as its SQLite database and applies local migrations automatically at startup. The database file is ignored by Git; do not commit real user or production data.

## Verify

Run the automated test suite:

```powershell
dotnet test .\tests\CampusEvents.Tests\CampusEvents.Tests.csproj --configuration Release
```

The suite uses isolated test databases. It covers registration rules, event ownership and lifecycle, administrator/organizer access, database-provider configuration, and protected administrator bootstrap behavior.

## User interface and public catalog

- `/` - home page
- `/Events` - public event catalog
- `/Account/Register` - account registration
- `/Registrations/Mine` - participant registrations
- `/Events/Manage` - organizer event management
- `/Admin/Events` - administrator event oversight
- `/AdminUsers` - organizer role management
- `/AdminCategories` - category management

The catalog presents events in ascending start-date order, with event ID as a deterministic tie-breaker. Search and category filters are applied before pagination, and paging links retain the active filters and page size. The interface uses a shared responsive visual style for navigation, event cards, forms, tables, and pagination.

## Capstone evidence

- [RTM.MD](RTM.MD) maps the implemented use cases and business rules to verification evidence.
- [Capstone recording checklist](docs/CAPSTONE-RECORDING-CHECKLIST.md) summarizes the required product demonstration and code walkthrough. It is a recording checklist, not a substitute for the required submitted videos.
- The deployed application is available at <https://intercampusevents-ebaqgyfhasfnh4bf.brazilsouth-01.azurewebsites.net>.

## Release

Create a Release package with:

```powershell
dotnet publish .\CampusEvents.csproj --configuration Release --output .\publish
```

Local development and automated tests use SQLite. Production Azure hosting uses Azure SQL with the `SqlServerApplicationDbContext` migration set. Production schema changes must be reviewed and applied with a separate migrator identity before deployment; the runtime database identity must not have permission to change the schema.

## Azure deployment

The repository contains a gated `CEMS Azure Deploy` workflow. A pull request to `main` runs CI. A push/merge to `main`, or a manual `workflow_dispatch` from `main`, runs CI and then deploys only when `AZURE_DEPLOY_ENABLED=true`. The deployment job verifies the Release ZIP SHA-256, authenticates with Azure OIDC, deploys to App Service, resolves the app's Azure-assigned default hostname, and runs an HTTPS smoke test against `/Events`.

The currently verified production configuration is a Windows App Service Basic B1 plan with Always On enabled and Azure SQL serverless. Azure plan and database charges depend on the subscription and can change; confirm current pricing and free-offer limits in Azure before making configuration changes.

Configure these GitHub repository values after provisioning Azure App Service:

- Secret `AZURE_CLIENT_ID`
- Secret `AZURE_TENANT_ID`
- Secret `AZURE_SUBSCRIPTION_ID`
- Variable `AZURE_WEBAPP_NAME`
- Variable `AZURE_DEPLOY_ENABLED=true` only after the production database, schema, App Service settings, and OIDC identity are ready

Deployment sequence:

1. Review and apply the SQL Server migration using an authorized migrator identity; configure the production App Service settings below.
2. Configure the GitHub secrets and variables above. Keep `AZURE_DEPLOY_ENABLED` unset or `false` until the database, schema, OIDC identity, and app settings are verified.
3. Open a pull request to `main` and confirm CI passes. A feature-branch push alone does not deploy.
4. After review, merge the pull request to `main` (or manually run `CEMS Azure Deploy` on `main`). With the deployment gate enabled, the workflow deploys the exact artifact produced by CI and runs the HTTPS smoke test.
5. Confirm the deployment and smoke-test results in GitHub Actions and verify the public deployment URL.

Do not enable the deployment gate until the production database, schema, OIDC identity, and App Service settings are ready; merging to `main` with the gate enabled initiates a production deployment.

Configure these App Service settings before deployment:

- `ASPNETCORE_ENVIRONMENT=Production`
- `DatabaseProvider=SqlServer`
- `ConnectionStrings__DefaultConnection` with the Azure SQL runtime user's connection string
- Enable `HTTPS Only` in the Web App's general configuration

For the first production startup only, optionally set `BootstrapAdministrator__Email`, `BootstrapAdministrator__Password`, and `BootstrapAdministrator__DisplayName` as protected App Service settings for a new administrator account. The application refuses to elevate an existing non-administrator account. After confirming the account can sign in as Administrator, remove all three bootstrap settings and restart the app.

Generate and review the SQL Server migration script from the solution root:

```powershell
$migrationScript = Join-Path $env:TEMP 'cems-azure-sql-idempotent.sql'
dotnet ef migrations script --idempotent --context SqlServerApplicationDbContext -o $migrationScript
```

Apply the reviewed script to the verified database using an authorized migrator identity before deploying. Restrict Azure SQL firewall rules to the migration client and the Web App's current outbound IP addresses; do not broadly allow all Azure services. Production application startup does not apply schema migrations. The SQL Server EF context can be used locally with a private `ConnectionStrings__DefaultConnection` environment variable when applying migrations; clear it after use. Never store Azure credentials, database passwords, or migration credentials in the repository or GitHub Actions.
