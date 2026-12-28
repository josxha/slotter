# Privacy

This page lists the personal data Slotter processes, so operators can write their privacy policy and their record of processing activities under the GDPR. It describes Slotter itself; your hosting, reverse proxy, mail server, directory and identity provider process data too. It is not legal advice.

Slotter shows a legal notice, privacy policy and terms of use when they are configured: [Configuration → Legal](configuration.md#legal).

## Data inventory

| Data | Content | Purpose | Kept until |
|---|---|---|---|
| Account | User name, email, first and last name, login method, password hash (local accounts), OIDC subject, two-factor key and recovery codes if set up, roles, deactivation, time of creation and last activity, failed sign-in counter and lockout end, times the terms of use were accepted and the privacy policy was confirmed, preferred UI language | Sign-in, permissions, contact | The account is deleted |
| User attributes | Values of the attributes configured in `Users:Attributes`, e.g. a department; entered by users or administrators or copied from LDAP or OIDC | Defined by the operator | The account is deleted |
| Bookings | Who booked, for whom, resource, period, price, note, booking attribute and booking field values, who cancelled, changed or completed it, reminder choice, UI language for emails, change history with acting users | Resource use, billing, completion | Data cleanup, or deletion of the account (upcoming bookings are deleted, past ones anonymized) |
| Events | Responsible user, creator, description, cancellation reason and acting user, change history | Organizing events | Data cleanup |
| Calendar subscription | Secret link of the account; the feed behind it shows the account's bookings and events (resource or event name, time, link) to anyone with the link | Showing bookings and events in a calendar app | Reset or turned off by the user, or deletion of the account |
| Event registrations and waiting-list entries | Participant, time of registration or joining, answers to the event's questions, status, fee, cancellation or removal reason, completion and acting users, UI language for emails | Participation, order of the waiting list, billing, completion | Data cleanup, or deletion of the account (waiting-list entries are deleted) |
| Payments | Status, time, acting user, provider or budget of a booking or registration; manually paid amount and payment details entered by staff (e.g. a receipt number) | Billing | Kept with their booking or registration; acting users are removed on anonymization |
| Wallet transactions | User, kind (credit, debit, payment, refund), amount, time, acting user, reason, linked booking or registration | Balance for paying bookings and registrations and for refunds | Deleted with the account; deleted acting users are removed |
| Budgets | Name, description, owner, members, creator, budget, period; purpose of each charged booking or registration; change history with acting users and old and new values | Charging bookings and registrations to a budget | Deleted by a user with "Manage budgets" (only without charges); deleted accounts are removed as owner, member, creator and from the history |
| Blocks | Reason, creator | Planning resource availability | Data cleanup |
| Announcements | Title and text, audience, number of email recipients; no recipient list | Informing users | Deleted by an administrator |
| Wiki pages | Title and content, audience; each version with its author and time | Instructions and rules for users | Deleted by a user with "Manage wiki" with all versions; deleted accounts are removed as author |
| Projects | Title, description, bill of materials, visibility; members with the time they were added; each version with its author and time | Documentation of what users built, rebuilds | Deleted by a member or a user with "Moderate projects" with all versions; deleted accounts are removed as member and author; when the last member leaves, all authors are removed |
| Quiz attempts | User, quiz, start and submission time, drawn questions with the given answers, score, pass mark and result | Checking knowledge before events, attempt limits | Deleted with the account, or by a user with "View quiz results" |
| Event log | Time, acting user (id and name), affected record and its name, details such as changed fields, entered user name of failed sign-ins, sign-in method and reason, request id | Traceability of changes and sign-ins, security | `EventLog:RetentionDays` (default 90 days) or data cleanup; names of deleted accounts are removed |
| Technical log | Errors and warnings, partly with user names or ids (see [Configuration → Technical log](configuration.md#technical-log)); Slotter writes no IP addresses to it | Operation, troubleshooting | 30 daily files, at most 100 MB each |
| Statistics export | CSV file with the counted bookings of a period: resource, times, price, payment status, option, booking attribute and booking field values (select and checkbox) and the values of user attributes enabled for statistics (`Statistics`); no names, email addresses or notes. Created on request by users with "View statistics"; Slotter stores no copy | Evaluating resource use | Kept by whoever downloaded it |
| Backups | Copies of the database tables above, without the technical log | Recovery | The schedule's retention or manual deletion ([Backups](backups.md)) |
| Emails | Recipient address and name, content such as booking or event details and announcements | Confirmations, reminders, account emails | Slotter keeps no copy; the mail server keeps them according to its own rules |

Free-text fields (notes, answers, reasons, announcements, wiki pages, projects) contain whatever users enter.

## Cookies

Slotter sets only cookies it needs to work and loads no resources from other servers: no analytics, no external fonts, no tracking.

| Cookie | Purpose | Lifetime |
|---|---|---|
| `.AspNetCore.Identity.Application` | Signed-in session; during a view as roles or as a user also the viewer's id and the selected roles | Browser session, or 14 days with "Remember me"; browser session during a view |
| `Slotter.ViewEnded` | Shows that a view ended because it was no longer allowed | 1 minute, removed when shown |
| `.AspNetCore.Antiforgery.*` | Protects forms against cross-site requests | Browser session |
| `.AspNetCore.Culture` | Chosen UI language | One year |
| `.AspNetCore.Correlation.*`, `.AspNetCore.OpenIdConnect.Nonce.*` | Protect the sign-in at the OIDC provider | About 15 minutes, removed after sign-in |
| `Identity.External` | Sign-in through OIDC until the account is signed in or created | 5 minutes, removed after sign-in |
| `.Slotter.PendingSignIn` | First LDAP sign-in while the user confirms the legal documents | 5 minutes |
| `Identity.StatusMessage` | Message shown after a redirect, e.g. "Profile updated" | Removed when shown |
| `Identity.TwoFactorUserId`, `Identity.TwoFactorRememberMe` | Two-factor sign-in, if set up | 5 minutes; 14 days for "Remember this machine" |

## Recipients

| Recipient | Data | When |
|---|---|---|
| Mail server (`Email:*`) | Emails as listed above | Email is enabled |
| LDAP directory (`Ldap:*`) | User name and password at sign-in; Slotter reads name, email and mapped attributes | LDAP is enabled |
| OIDC provider (`Oidc:*`) | The provider signs the user in and sends name, email and mapped claims | OIDC is enabled |
| Calendar apps and services that read a subscription link | Bookings and events in the feed | A user created a subscription link and added it there |
| Hosting and database provider | All data above | Always |

External services that process data on your behalf usually need a data processing agreement (Art. 28 GDPR).

## Rights of users

| Right | In Slotter |
|---|---|
| Access (Art. 15) | Users see their bookings, registrations and profile in Slotter. **Profile → Personal data → Download** gives the account fields, logins, attribute values and two-factor key as JSON; it does not contain bookings, registrations or roles, so answer a full access request from the database or with an export. |
| Rectification (Art. 16) | Users change name, email and editable attributes on their profile; administrators in [user management](../features/users.md). Accounts from LDAP or OIDC are corrected at the source. |
| Erasure (Art. 17) | Users delete their account under **Profile → Personal data**; administrators in user management. Each feature deletes or anonymizes the data of the account. [Data cleanup](../features/data-cleanup.md) removes old records in bulk. |
| Data portability (Art. 20) | The JSON download above, limited to account data. |

## Notes for Germany

These points are hints for German operators; check them for your installation.

- Legal notice: publicly reachable services usually need one (§ 5 DDG). Configure its URL in `Legal:LegalNotice:Url`.
- Cookies: Slotter only sets cookies that are strictly necessary for the service the user requested, which need no consent (§ 25 (2) no. 2 TDDDG). Inform users about them in the privacy policy.
- Legal basis: account, bookings and registrations are typically needed to provide the service (Art. 6 (1) (b) GDPR) or, for employees and students, to perform their tasks; the event log and technical log serve security and traceability (Art. 6 (1) (f) GDPR). Public bodies may rely on their own laws.
- Information duty (Art. 13 GDPR): accounts that an administrator creates with a password, and accounts that existed before the documents were configured, never see the checkboxes. Inform these users another way. Invited users confirm when they set their password.
- Retention: set `EventLog:RetentionDays`, run [data cleanup](../features/data-cleanup.md) regularly and choose a backup retention that matches your privacy policy.
