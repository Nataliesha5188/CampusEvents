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
