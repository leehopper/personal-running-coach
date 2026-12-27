# Secrets Safety

- NEVER read, display, or commit `.env*` (except the `.env.example` template), `secrets.*`, `credentials.*` or `appsettings.Local.json` files: they likely contain secrets
- NEVER include secret values in code, config files, or conversation output
- If you encounter secrets in any file or diff, STOP immediately and warn the user
- Secrets belong in environment variables or .NET user-secrets, never in source control
