# Configuration

Slotter reads `appsettings.json` and environment variables (`Section__Key`). The defaults are in [`Slotter/appsettings.json`](https://github.com/josxha/slotter/blob/main/Slotter/appsettings.json). Invalid values stop the start with an error naming the setting.

## Instance

| Key | Default | Meaning |
|---|---|---|
| `App:Name` | `Slotter` | Instance name in the app bar and the browser tab title ("Resources \| Slotter"). |
| `App:PublicUrl` | | Public URL of the instance, e.g. `https://slotter.example.org/`. Used for links in emails. Required when email is enabled; may stay empty while email is disabled. |
| `App:Logo` | | Image file shown in the page header instead of the Slotter logo: PNG, JPEG, WebP or SVG, at most 1 MB. Relative paths start at the app folder. Shown 40 px high; use at least 80 px height and a transparent background. Use PNG if the logo goes into emails (`{Logo}`), as some mail programs do not show SVG. |
| `App:ShowNameInHeader` | `true` | Shows `App:Name` next to the logo in the page header. Set `false` if the logo already contains the name; the browser tab title keeps the name. |
| `App:Favicon` | | Image file used as browser tab icon instead of the Slotter icon: PNG, ICO or SVG, at most 1 MB. |
| `App:PrimaryColor` | | Colour of buttons, links and highlights as `#RRGGBB`, e.g. `#7B1FA2`. Needs a contrast of at least 4.5:1 to white; Slotter does not start otherwise and names the contrast. |
| `App:ContentLanguage` | `en` | Language in which staff enter names and descriptions (`en` or `de`); translations into the other UI languages are optional. Changing it later does not move entered texts between languages. An unsupported value stops the start. |
| `App:Currency` | `EUR` | ISO 4217 code of the one currency for all prices, e.g. `CHF`. Shown with its symbol and the number format of the UI language. Changing it does not convert stored prices. An unknown code stops the start. |
| `OpeningHours:TimeZone` | `Europe/Berlin` | Time zone of opening hours and of times shown in the event log. |
| `ConnectionStrings:DefaultConnection` | `Host=localhost;Database=slotter;Username=slotter;Password=slotter` | PostgreSQL connection string ([Npgsql format](https://www.npgsql.org/doc/connection-string-parameters.html)). |

### White labelling

With `App:Name`, `App:Logo` and `App:Favicon` set, Slotter shows neither its name nor its images: pages, emails (sender name, `{ProductName}`) and authenticator apps use the instance name. Slotter reads the image files at startup; restart it after a change. With Docker, mount them read-only:

```bash
docker run -d -p 8080:8080 -v slotter-data:/app/Data -v ./branding:/app/branding:ro \
  -e App__Name="Lab booking" \
  -e App__Logo="/app/branding/logo.png" \
  -e App__Favicon="/app/branding/favicon.png" \
  -e App__PrimaryColor="#7B1FA2" \
  ghcr.io/josxha/slotter:latest
```

Rules: [app-layout](https://github.com/josxha/slotter/blob/main/openspec/specs/app-layout/spec.md).

## Accounts

| Key | Default | Meaning |
|---|---|---|
| `Accounts:AllowRegistration` | `true` | Whether visitors can register a local account. With `false`, the registration links are hidden and the registration pages lead to the sign-in page. Accounts from administrators, LDAP and OIDC are not affected. Accounts that registered but did not confirm their address cannot request a new confirmation email; an administrator can set them up in user management. See [local-accounts](https://github.com/josxha/slotter/blob/main/openspec/specs/local-accounts/spec.md). |
| `Accounts:AllowLocalSignIn` | `true` | Whether passwords stored in Slotter sign users in. With `false`, local accounts cannot sign in and their open sessions end, registration and password reset are off, and user management creates no password accounts; the sign-in form stays only for LDAP. If OIDC is the only method left, **Log in** goes straight to the provider. Slotter does not start when neither OIDC nor LDAP is enabled. Give an OIDC or LDAP account the role `Administrator` before turning local sign-in off; setting it back to `true` restores access for local administrators. See [local-accounts](https://github.com/josxha/slotter/blob/main/openspec/specs/local-accounts/spec.md) and [oidc-sign-in](https://github.com/josxha/slotter/blob/main/openspec/specs/oidc-sign-in/spec.md). |

## Legal

Optional legal notice, privacy policy and terms of use. Each configured document appears in the user menu and on the sign-in and registration pages. With terms of use or a privacy policy configured, new accounts accept or confirm them before they are created: at registration, when setting the password from an invitation, and at the first LDAP or OIDC sign-in. The time of acceptance is stored with the account. What Slotter stores about users, for your privacy policy: [Privacy](privacy.md). Rules: [legal-documents](https://github.com/josxha/slotter/blob/main/openspec/specs/legal-documents/spec.md).

| Key | Default | Meaning |
|---|---|---|
| `Legal:LegalNotice:Url` | | Absolute `http` or `https` URL of the legal notice (imprint). |
| `Legal:PrivacyPolicy:Url` | | Absolute URL of a privacy policy hosted elsewhere. |
| `Legal:PrivacyPolicy:File` | | Markdown file shown at `/privacy-policy` instead of a URL. Relative paths start at the app folder. HTML in the file is shown as text; links other than `http`, `https` and `mailto` are shown without link. |
| `Legal:PrivacyPolicy:Files:<language>` | | Markdown file for one UI language (`en`, `de`), e.g. `Legal:PrivacyPolicy:Files:de`. Needs `File` as the default for the other languages. |
| `Legal:TermsOfUse:Url`, `Legal:TermsOfUse:File`, `Legal:TermsOfUse:Files:<language>` | | Terms of use, same as the privacy policy; shown at `/terms-of-use`. |

Set either `Url` or `File` for a document. A file that cannot be read, a relative URL or an unknown language stops the start. Slotter reads the files at startup; restart it after a change. With Docker, mount the files read-only:

```bash
docker run -d -p 8080:8080 -v slotter-data:/app/Data -v ./legal:/app/legal:ro \
  -e Legal__LegalNotice__Url="https://example.org/imprint" \
  -e Legal__PrivacyPolicy__File="/app/legal/privacy.md" \
  -e Legal__PrivacyPolicy__Files__de="/app/legal/privacy.de.md" \
  -e Legal__TermsOfUse__File="/app/legal/terms.md" \
  ghcr.io/josxha/slotter:latest
```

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
| `AttributeMapping:FirstName`, `LastName`, `Email` | `givenName`, `sn`, `mail` | Directory attributes copied to the profile on each sign-in. |
| `AttributeMapping:Attributes:<key>` | | Directory attribute for the user attribute `<key>` (see [User attributes](#user-attributes)), e.g. `Attributes:employee-id` = `employeeNumber`. Mapped values are read-only for LDAP accounts and overwritten on each sign-in. The key must be defined. |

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
| `ClaimMapping:Attributes:<key>` | | Claim for a [user attribute](#user-attributes), e.g. `Oidc__ClaimMapping__Attributes__student-number=student_id`. The key must be defined in `Users:Attributes`. Read-only for OIDC accounts, overwritten on every sign-in; a missing claim removes the value. |

Register Slotter at the provider:

- Client type: confidential, authorization code flow.
- Redirect URI: `https://<host>/signin-oidc`, where `<host>` is the host of `App:PublicUrl`.
- Scopes and claims: `openid` and the claims named in `ClaimMapping`. Ask for a stable `sub` (public or persistent pairwise): accounts are linked only by `sub`, a changed `sub` creates a new account.

Behind a reverse proxy that terminates TLS, the redirect URI uses `https` and the public host only with forwarded headers enabled (see [Install with Docker](index.md#install-with-docker)).

Account linking and conflicts: [decision 021](../development/decisions.md#021-oidc-sign-in-linked-by-subject).

To try OIDC without a real provider, see the test provider in [`CONTRIBUTING.md`](https://github.com/josxha/slotter/blob/main/CONTRIBUTING.md#sign-in-providers).

## User attributes

Optional additional profile fields, e.g. a student number. Section `Users:Attributes`, a list. Each entry:

| Key | Default | Meaning |
|---|---|---|
| `Key` | | Identifier, lowercase letters, digits and `-`, starting with a letter, at most 64 characters. Unique. |
| `Label` | | Field label. |
| `Labels:<culture>` | | Label for one UI language, e.g. `Labels:de`. Falls back to `Label`. |
| `Required` | `false` | A value must be entered at registration, when a user manager creates or saves an account, and when the user saves the profile (if editable there). Values delivered by LDAP are not checked. Existing accounts without a value can only be saved in the user form after a value is entered. |
| `EditableByUser` | `false` | Users enter the value at registration and change it on their profile page. Otherwise only user managers change it. |
| `MaxLength` | `256` | Maximum length of the value (1–1024). |
| `Statistics` | `false` | The attribute can be used to filter and break down [statistics](../features/statistics.md) and is a column of their export. Enable it only for attributes that group people, e.g. a department, not for identifiers such as a student number. |

Example as environment variables: `Users__Attributes__0__Key=student-number`, `Users__Attributes__0__Label=Student number`, `Users__Attributes__0__Labels__de=Matrikelnummer`.

Removing an entry hides its stored values; adding it again shows them. Behavior: [user attributes spec](https://github.com/josxha/slotter/blob/main/openspec/specs/user-attributes/spec.md), [decision 020](../development/decisions.md#020-configurable-user-attributes).

## Bookings

| Key | Default | Meaning |
|---|---|---|
| `Bookings:ReminderLeadMinutes` | `1440` | Minutes before the start at which the reminder email is sent (0–525600). `0` turns reminders off. |
| `Bookings:Attributes` | | Fields asked on every booking, see below. |

Each entry of `Bookings:Attributes`:

| Key | Default | Meaning |
|---|---|---|
| `Key` | | Identifier, lowercase letters, digits and `-`, starting with a letter, at most 64 characters. Unique. |
| `Label`, `Labels:<culture>` | | Field label, optionally per UI language. |
| `Type` | `text` | `text`, `checkbox` or `select`. |
| `Required` | `false` | Text and select need a value; a checkbox must be checked. |
| `Url` | | Optional http(s) link; the label links to it (e.g. terms of use). |
| `MaxLength` | `200` | Maximum length of a text value (1–2000). |
| `Choices` | | For `select`, at least one: `Value` (stored), `Label`, `Labels:<culture>`. |

Invalid entries stop the start with an error naming the attribute. Bookings store label and value, so changing or removing an entry does not change existing bookings.

Example: terms of use and payment method as environment variables.

```sh
Bookings__Attributes__0__Key=terms
Bookings__Attributes__0__Label="I accept the terms of use"
Bookings__Attributes__0__Labels__de="Ich akzeptiere die Nutzungsbedingungen"
Bookings__Attributes__0__Type=checkbox
Bookings__Attributes__0__Required=true
Bookings__Attributes__0__Url=https://example.org/lab-rules
Bookings__Attributes__1__Key=paid-via
Bookings__Attributes__1__Label="Paid via"
Bookings__Attributes__1__Type=select
Bookings__Attributes__1__Required=true
Bookings__Attributes__1__Choices__0__Value=print-account
Bookings__Attributes__1__Choices__0__Label="Print account"
Bookings__Attributes__1__Choices__1__Value=cost-center
Bookings__Attributes__1__Choices__1__Label="Cost center"
```

Behavior: [booking attributes spec](https://github.com/josxha/slotter/blob/main/openspec/specs/booking-attributes/spec.md), [booking emails spec](https://github.com/josxha/slotter/blob/main/openspec/specs/booking-emails/spec.md).

## Payments

| Key | Default | Meaning |
|---|---|---|
| `Payments:Deadline` | `1.00:00:00` (24 hours) | Time after saving within which a booking or registration with a price must be paid, as a .NET time span (`d.hh:mm:ss`, e.g. `02:00:00` for two hours). Never later than the start. Must be above 0. |

Behavior: [payment confirmation spec](https://github.com/josxha/slotter/blob/main/openspec/changes/require-payment-to-confirm/specs/payment-confirmation/spec.md).

## Calendar subscription

| Key | Default | Meaning |
|---|---|---|
| `CalendarFeeds:Enabled` | `true` | Whether users can create [calendar subscription](../features/calendar-subscription.md) links. With `false`, the profile page is hidden and existing links return "not found"; the links are kept and work again when set back to `true`. |

## Event log

| Key | Default | Meaning |
|---|---|---|
| `EventLog:RetentionDays` | `90` | Events older than this are deleted at startup and daily (1–3650). |

## Backups

Directory and upload limit: [Backups and restore](backups.md#storage).

## Query cache

Results of queries that read only resources, groups, options, opening hours and role names are cached in memory. Queries with user data (accounts, bookings, attributes, event log) are never cached. Any change to the cached data clears the cache. Reasons: [decision 027](../development/decisions.md#027-second-level-cache-for-catalog-queries-only).

| Key | Default | Meaning |
|---|---|---|
| `QueryCache:Enabled` | `true` | `false` turns the cache off. |
| `QueryCache:ExpirationMinutes` | `10` | Lifetime of a cached result (1–1440). Also the longest time a change made during a concurrent read can stay invisible. |

## Technical log

Section `Serilog`. Log levels are set only in `Serilog:MinimumLevel`. The file sink keeps 30 daily files and rolls over at 100 MB.
