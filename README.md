# CampusEvents

ASP.NET Core MVC application for campus events, participant registrations, and administration.

## Run locally

Use the .NET 10 SDK, SQL Server Express LocalDB, and a .NET EF CLI version compatible with the project.

```powershell
git clone https://github.com/rvega2431/CampusEvents.git
cd CampusEvents
dotnet restore CampusEvents.slnx
dotnet build CampusEvents.slnx
dotnet test CampusEvents.slnx
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=(localdb)\MSSQLLocalDB;Database=CampusEvents;Trusted_Connection=True"
dotnet ef database update --project CampusEvents.csproj
dotnet run --project CampusEvents.csproj
```

For local Organizer and Administrator accounts, set these user-secret keys with distinct test emails and passwords:

- `SeedAccounts:Organizer:Email`
- `SeedAccounts:Organizer:Password`
- `SeedAccounts:Administrator:Email`
- `SeedAccounts:Administrator:Password`

## Verification

See [RTM.md](RTM.md) for requirements and observed results. GitHub Actions runs CI for `main`.

## Deployment

Deployment URL pending.
