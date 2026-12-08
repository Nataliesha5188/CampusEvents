"# Campus Events Management System (CEMS)

CEMS is an ASP.NET Core MVC application for browsing, publishing, registering for, and administering campus events.

## Requirements

- .NET 10 SDK
- SQLite (included through EF Core)

## Run locally

```powershell
dotnet restore
dotnet build
dotnet ef database update
dotnet run
```

The application uses `app.db` as its local SQLite database. Database migrations run automatically at startup.

## Test

```powershell
dotnet test
```

## Key routes

- `/Events` - public event catalog
- `/Account/Register` - account registration
- `/Registrations/Mine` - participant registrations
- `/Events/Manage` - organizer event management
- `/Admin/Events` - administrator event oversight
- `/AdminUsers` - organizer role management
- `/AdminCategories` - category management

## Release

Create a Release package with:

```powershell
dotnet publish CampusEvents.csproj -c Release -o publish
```

Local development and automated tests use SQLite. Production Azure hosting uses Azure SQL with the `SqlServerApplicationDbContext` migration set; production schema changes must be reviewed and applied with a separate migrator identity before deployment. The runtime database identity must not have permission to change the schema.

## Azure deployment

The repository contains a gated `CEMS Azure Deploy` workflow. It depends on CI, verifies the Release ZIP SHA-256, authenticates with Azure OIDC, deploys to App Service, resolves the app's Azure-assigned default hostname, and runs an HTTPS smoke test.

Configure these GitHub repository values after provisioning Azure App Service:

- Secret `AZURE_CLIENT_ID`
- Secret `AZURE_TENANT_ID`
- Secret `AZURE_SUBSCRIPTION_ID`
- Variable `AZURE_WEBAPP_NAME`
- Variable `AZURE_DEPLOY_ENABLED=true` only after the production database, schema, App Service settings, and OIDC identity are ready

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

Deployment URL: https://intercampusevents-ebaqgyfhasfnh4bf.brazilsouth-01.azurewebsites.net
