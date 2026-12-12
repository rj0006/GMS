# Deployment

- Every push to `main` runs `.github/workflows/deploy.yml`: new SQL scripts are applied to the database, then (when `AZURE_WEBAPP_NAME` is set) the app is published.
- Repository secrets: `PGHOST`, `PGUSER`, `PGPASSWORD`, `PGDATABASE` (owner role), `AZURE_WEBAPP_PUBLISH_PROFILE`. Repository variable: `AZURE_WEBAPP_NAME`.
- App settings (environment variables): `ConnectionStrings__Default` (role `gms_app`), `Auth__JwtSigningKey` (32 or more random characters).
- Email reminders (optional): `Smtp__Host`, `Smtp__Port` (587), `Smtp__User`, `Smtp__Password`, `Smtp__From`, `Smtp__EnableSsl` (true). Without `Smtp__Host` and `Smtp__From` no mail is sent.
- Client app sign-in code: `Otp__Provider` = `Email` (default; needs the `Smtp` settings and an email on file for the number) or `Log` (development only). No SMS provider is connected yet.
- First time: create the database, run the scripts, then set the `gms_app` password by hand.
