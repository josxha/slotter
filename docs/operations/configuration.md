# Configuration

Slotter reads `appsettings.json` and environment variables (`Section__Key`). The defaults are in [`Slotter/appsettings.json`](https://github.com/josxha/slotter/blob/main/Slotter/appsettings.json). Invalid values stop the start with an error naming the setting.

## Instance

| Key | Default | Meaning |
|---|---|---|
| `App:PublicUrl` | | Public URL of the instance, e.g. `https://slotter.example.org/`. Used for links in emails. Required when email is enabled. |
| `OpeningHours:TimeZone` | `Europe/Berlin` | Time zone of opening hours and of times shown in the event log. |
| `ConnectionStrings:DefaultConnection` | `DataSource=Data/app.db;Cache=Shared` | SQLite database. |

## Email

See [Email](email.md).

## LDAP

Optional sign-in against an LDAP directory. Off unless `Ldap:Enabled` is true and `Ldap:Host` is set.

| Key | Default | Meaning |
|---|---|---|
| `Enabled` | `false` | Use LDAP sign-in. |
| `Host`, `Port` | , `636` | Directory server. |
| `UseSsl`, `StartTls` | `true`, `false` | Transport security. |
| `BindDn`, `BindPassword` | | Account for the user search. |
| `BaseDn`, `Filter` | | Search base and additional filter, e.g. `ou=users,dc=example,dc=org` and `(objectclass=posixaccount)`. |
| `UserIdAttribute` | `uid` | Attribute matched against the entered user name. |
| `RequiredGroup` | | Only members of this group may sign in. |
| `FallbackToLocalWhenUserNotFound` | `true` | Try local sign-in if the user is not in the directory or the directory is unreachable. |
| `TimeoutSeconds` | `10` | Directory timeout. |
| `AttributeMapping:*` | see `appsettings.json` | Directory attributes copied to the profile on each sign-in. |

Behavior and limits: [decision 010](../development/decisions.md#010-optional-ldap-sign-in).

## OIDC

Optional sign-in through one OpenID Connect provider (authorization code flow). Off unless `Oidc:Enabled` is true. When enabled, `Authority` and `ClientId` are required.

| Key | Default | Meaning |
|---|---|---|
| `Enabled` | `false` | Show the provider button on the sign-in page. |
| `DisplayName` | `Organization account` | Label of the button. |
| `Authority` | | Issuer URL, e.g. `https://idp.example.org`. Endpoints are read from `<Authority>/.well-known/openid-configuration`. |
| `ClientId`, `ClientSecret` | | Client registered at the provider. Pass the secret as environment variable `Oidc__ClientSecret`, not in a file. |
| `Scopes` | `openid`, `profile`, `email` | Requested scopes. Must contain `openid`. Set as list, e.g. `Oidc__Scopes__0=openid`. |
| `UsePkce` | `true` | Send a PKCE challenge. Turn off only if the provider rejects it. |
| `GetClaimsFromUserInfoEndpoint` | `true` | Read claims from the userinfo endpoint in addition to the ID token. |
| `RequireHttpsMetadata` | `true` | Require `https` for the authority. Turn off only for a local test provider. |
| `ClaimMapping:UserName` | `preferred_username` | Claim for the user name. If missing, the email claim is used. |
| `ClaimMapping:Email`, `ClaimMapping:FirstName`, `ClaimMapping:LastName` | `email`, `given_name`, `family_name` | Claims for the profile, updated on every sign-in. An email with `email_verified` = false is ignored. |

Register Slotter at the provider:

- Client type: confidential, authorization code flow.
- Redirect URI: `https://<host>/signin-oidc`, where `<host>` is the host of `App:PublicUrl`.
- Scopes and claims: `openid` and the claims named in `ClaimMapping`. Ask for a stable `sub` (public or persistent pairwise): accounts are linked only by `sub`, a changed `sub` creates a new account.

Behind a reverse proxy that terminates TLS, set `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true` so the redirect URI uses `https` and the public host.

Account linking and conflicts: [decision 020](../development/decisions.md#020-oidc-sign-in-linked-by-subject).

### Local test provider

`compose.yaml` contains a test provider under the profile `oidc`. Its login form accepts any user name as `sub` and a JSON object with further claims, e.g. `{"preferred_username": "anna", "email": "anna@example.org", "given_name": "Anna", "family_name": "Muster"}`.

```sh
docker compose --profile oidc up -d oidc
cd Slotter
Oidc__Enabled=true Oidc__Authority=http://localhost:8090/default Oidc__ClientId=slotter \
  Oidc__ClientSecret=secret Oidc__RequireHttpsMetadata=false dotnet run
```

## Event log

| Key | Default | Meaning |
|---|---|---|
| `EventLog:RetentionDays` | `90` | Events older than this are deleted at startup and daily (1–3650). |

## Technical log

Section `Serilog`. Log levels are set only in `Serilog:MinimumLevel`. The file sink keeps 30 daily files and rolls over at 100 MB.
