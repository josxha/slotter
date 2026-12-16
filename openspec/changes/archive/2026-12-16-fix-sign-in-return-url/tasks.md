## 1. Redirect

- [x] 1.1 `IdentityRedirectManager.LocalTarget` accepts targets on the app's host and path base regardless of scheme and rejects all others, including results starting with `//`; verified by `LoginReturnUrlTests.Local_target_stays_in_the_app`
- [x] 1.2 Sign-in redirects to the return URL inside the app, otherwise to the home page; verified by `LoginReturnUrlTests.Sign_in_redirects_to_the_return_url_inside_the_app`
- [x] 1.3 `RedirectToLogin` passes a base-relative return URL

## 2. Docs

- [x] 2.1 Forwarded headers under "Self-hosting with Docker"; OIDC section links there
