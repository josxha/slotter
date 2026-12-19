## Context

`Login.razor` is a static server-rendered page with the local/LDAP form and, when OIDC is enabled, `ExternalLoginPicker`, which posts to `/account/perform-external-login` to start the OIDC challenge. The cookie `LoginPath` is `/account/login`; `RedirectToLogin` and the layout link there. `/account/logout` signs out and redirects to the return URL. `add-registration-setting` (#156) added `AccountOptions` (section `Accounts`) and the registration switch.

## Goals / Non-Goals

**Goals:**
- One setting that turns off passwords stored in Slotter everywhere: sign-in, LDAP fallback, registration, reset, user management.
- No intermediate page when OIDC is the only method; no redirect loop on errors or after sign-out.

**Non-Goals:**
- Ending the provider session on sign-out (RP-initiated logout).
- A hidden local sign-in path for emergencies.
- Turning off LDAP or changing two-factor behavior.

## Decisions

- **Key `Accounts:AllowLocalSignIn`** in `AccountOptions`. `AccountOptions.RegistrationAllowed => AllowRegistration && AllowLocalSignIn`, used everywhere #151 checks `AllowRegistration`. Alternative: require operators to set both keys; rejected, because registration without local sign-in creates accounts that cannot sign in.
- **"OIDC only" computed once** in `SignInModes` (reads `AccountOptions`, `OidcOptions` and whether LDAP is enabled) and used by the login handler, the logout endpoint and the sign-in page.
- **Direct challenge on `GET /account/login`**: the account page gate (`RegistrationGateMiddleware` from #156, renamed `AccountPageGateMiddleware`) starts the challenge when the routed page is `Login`, OIDC is the only method and the `error` query parameter is absent. The challenge properties (callback `/account/external-login?ReturnUrl=…&Action=LoginCallback`) come from one helper shared with `perform-external-login`. Alternative: change `LoginPath` to a new challenge path; rejected, because the layout link, `RedirectToLogin` and `Home.razor` link to `/account/login` directly. Alternative: challenge from `Login.razor`; rejected, because a static component cannot cleanly end the response with a challenge.
- **Return URL**: passed through unchanged; `ExternalLogin.razor` already validates it as local before redirecting.
- **Errors stay on the page**: the OIDC error redirects already add `error=<code>`. With that parameter the page renders, without the form when LDAP is off, with the provider button.
- **Rejecting local passwords**: `Login.razor` skips the local lookup when local sign-in is off (LDAP path unchanged, fallback skipped) and shows the invalid sign-in message. `SlotterSignInManager.PasswordSignInAsync` also refuses, so no other caller can bypass the check.
- **Local sessions end**: `SlotterSignInManager.ValidateSecurityStampAsync` (cookie check, every minute) and `IdentityRevalidatingAuthenticationStateProvider` (open circuits, every minute) reject password accounts while local sign-in is off. This also makes the profile password and two-factor pages unreachable for them. Alternative: document that sessions run until expiry; rejected by the maintainer in review.
- **Forgot/reset password pages**: extend the same gate (decides by the routed endpoint's `ComponentTypeMetadata`, not the path, so trailing slashes cannot bypass it) with `ForgotPassword` and `ResetPassword` while local sign-in is off, and switch its registration check to `RegistrationAllowed`. A redirect from `OnInitialized` is not used: with `BlazorDisableThrowNavigationException` a POST gets 400 instead of the redirect.
- **Signed-out page** `/account/signed-out`, static, anonymous, with a "Log in" link to `/account/login` (which challenges again). The logout endpoint redirects there in OIDC-only mode, otherwise keeps the return URL.
- **User management**: `UserAdminService.CreateAsync`, `SendSetPasswordEmailAsync`, `SetPasswordAsync` return an error result when local sign-in is off; the pages hide the actions. Creating accounts is only possible with a password or invitation today, so "New user" disappears entirely.
- **Startup check**: a validation rule on `AccountOptions` with `ValidateOnStart()` (removed in #151 for lack of a rule), next to the OIDC completeness check.

## Risks / Trade-offs

- [The only administrator has a local account; after turning the setting off nobody can administer Slotter] → Documented in the configuration table: give an OIDC or LDAP account the administrator role first. Turning the setting back on restores access.
- [Users with an active provider session are signed in again on the next "Log in" click after sign-out] → Expected for single sign-on; the signed-out page says the user is signed out of Slotter only.
- [Login CSRF via the GET challenge: a third party can start a provider sign-in for a visitor] → Signs the visitor into their own provider account only; same as any SSO "Log in" link.
- [Acceptance tests sign in through the browser with a password] → With local sign-in off, the steps enable LDAP against the fake directory and move the accounts they sign in with there.
