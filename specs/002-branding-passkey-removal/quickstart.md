# Quickstart: Validate branding and passkey removal

## Prerequisites

- .NET 10 SDK, `dotnet-ef` tool
- Repository root as working directory

## Steps

1. Build: `dotnet build Slotter.slnx` → 0 errors, no new warnings.
2. Apply migration: `dotnet ef database update --project Slotter` → `AspNetUserPasskeys` is gone.
3. Run: `dotnet run --project Slotter --launch-profile http` and open http://localhost:5147.

## Expected outcomes

| Check | Expected |
|---|---|
| Header on `/` and `/account/login` | Otter logo without lettering + "Slotter" text, cream app bar |
| Page colors | Background #FAF8F5, text #343044, panels #E9E5DF, buttons/links/selected nav #5365D9 |
| Success alert (e.g. save profile) | Soft forest #3D8065 |
| `/account/login` | No passkey option; password login works |
| `/account/manage` navigation | No "Passkeys" entry |
| `/account/manage/passkeys` | 404 not-found page |
| `POST /account/passkey-request-options` | 404 |
| Both languages | No missing texts in English or German |
