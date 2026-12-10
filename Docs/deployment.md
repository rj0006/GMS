# Deployment

- Every push to `main` runs `.github/workflows/deploy.yml`: new SQL scripts are applied to the database, then (when `AZURE_WEBAPP_NAME` is set) the app is published.
- Repository secrets: `PGHOST`, `PGUSER`, `PGPASSWORD`, `PGDATABASE` (owner role), `AZURE_WEBAPP_PUBLISH_PROFILE`. Repository variable: `AZURE_WEBAPP_NAME`.
- App settings (environment variables): `ConnectionStrings__Default` (role `gms_app`), `Auth__JwtSigningKey` (32 or more random characters).
- First time: create the database, run the scripts, then set the `gms_app` password by hand.
