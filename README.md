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

Deploy the output as an ASP.NET Core application and configure a persistent SQLite data source, for example `Data Source=/data/app.db`."

## Azure deployment

The repository contains a gated `CEMS Azure Deploy` workflow. It depends on CI, verifies the Release ZIP SHA-256, authenticates with Azure OIDC, deploys to App Service and runs an HTTPS smoke test.

Configure these GitHub repository values after provisioning Azure App Service:

- Secret `AZURE_CLIENT_ID`
- Secret `AZURE_TENANT_ID`
- Secret `AZURE_SUBSCRIPTION_ID`
- Variable `AZURE_WEBAPP_NAME`

Configure `ASPNETCORE_ENVIRONMENT=Production` and the production database connection in App Service. Do not store Azure credentials or database passwords in the repository.

Deployment URL: `Pending Azure resource provisioning`"
