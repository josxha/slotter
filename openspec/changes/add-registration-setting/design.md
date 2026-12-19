## Context

Registration (`Register.razor`) and resending the confirmation email (`ResendEmailConfirmation.razor`) are static server-rendered account pages. Links to them are in `Login.razor` and in both render modes of `UserMenu.razor`. There is no `Accounts` configuration section yet. Issue #152 (turn off local sign-in) will add a second key to the same section.

## Goals / Non-Goals

**Goals:**
- One setting that hides the registration links and blocks both pages, for GET and POST.

**Non-Goals:**
- Turning off local sign-in or redirecting to the OIDC provider (#152).
- Hiding or changing existing unconfirmed local accounts.

## Decisions

- **Options class `AccountOptions`** (section `Accounts`, `AllowRegistration = true`) in `Slotter/Configuration`, bound like `AppOptions`. #152 adds its key there. Alternative: key under `App`; rejected because account settings form their own configuration table.
- **Block in the page**: both pages check the option in `OnInitialized` and call `IdentityRedirectManager.RedirectTo("account/login")`. In static rendering `OnInitialized` runs before the form handler, so a posted form never reaches `RegisterUser` or the resend handler. Alternative: an endpoint filter or middleware on the paths; rejected as more code for two pages and a second place to keep in sync with the routes.
- **Redirect instead of 404**: a visitor with an old bookmark lands where they can sign in. The spec states it as "shows the sign-in page".
- **Resend page blocked too**: administrator-created and OIDC accounts are confirmed on creation, so the page only serves self-registration.

## Risks / Trade-offs

- [Accounts that registered but did not confirm before the setting was turned off cannot request a new confirmation email] → An administrator can confirm or recreate them in user management. Documented in the configuration table.
