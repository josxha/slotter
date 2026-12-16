## Why

Sign-in failed with an error when the return URL used another scheme than the server sees (e.g. `https` in the browser, `http` behind a TLS-terminating proxy). Return URLs outside the app also ended in an error instead of a safe page. No spec states where sign-in leads for such return URLs.

## What Changes

- After sign-in, a return URL on the app's own host and path leads to that page, regardless of `http` or `https`.
- Any other return URL leads to the home page.
- Docs: forwarded headers for reverse proxies are described under self-hosting.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `access-control`: return to the requested page after sign-in.

## Impact

- `IdentityRedirectManager`, `RedirectToLogin`.
- Docs: get started (self-hosting, configuration).
