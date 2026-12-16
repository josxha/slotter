## Context

`IdentityRedirectManager.RedirectTo` called `NavigationManager.ToBaseRelativePath` for every absolute return URL. It throws if the URL does not start with the base URI. Behind a proxy without forwarded headers, the static login page has an `http` base URI while `RedirectToLogin` passed the browser's `https` URL.

## Decisions

- `LocalTarget` compares host, port and path base and ignores the scheme. Port: equal, or both default ports. Reason: the scheme mismatch is the proxy case; host and path base decide whether the target is inside the app.
- Every result that starts with `//` is rejected. `NavigateTo` resolves a protocol-relative target to another host. Repeated slashes (`https://host///other`) and backslashes, which `Uri` turns into slashes, produce such results.
- Rejected targets become the home page instead of an error.
- `RedirectToLogin` passes a base-relative return URL, so the login link does not depend on the scheme.

## Risks / Trade-offs

- A return URL with `http` is accepted on an `https` instance. It only selects a path in the app; the scheme of the redirect is the server's.
