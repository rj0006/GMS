# GMSJunction: Gym Management System

Multi-tenant gym management: members, plans, payments, attendance. ASP.NET Core 10 + PostgreSQL.

## Run locally

```bash
export PGDATABASE=gms PGUSER=postgres
bash Gms/Database/run_scripts.sh
psql -c "ALTER ROLE gms_app WITH PASSWORD 'your-password'"
cp Gms/appsettings.Local.example.json Gms/appsettings.Local.json   # then edit the values
dotnet run --project Gms
```

Open the site, choose **Register your gym**, and sign in. The app connects as `gms_app` (not the database owner).

See `Gms/CLAUDE.md` for the project rules.
