## 1. Fix

- [x] 1.1 Replace a missing attribute list from form mapping with an empty one on registration and profile page. Verified by `NoAttributesFormTests.Registration_without_attributes_creates_the_account` (failed before the fix).
- [x] 1.2 Profile save without attributes returns to the profile page. Verified by `NoAttributesFormTests.Saving_the_profile_without_attributes_returns_to_the_profile`.

## 2. Tests

- [x] 2.1 Share the web test setup and form posting (`SlotterWebFactory`, `FormPosts`) between `ProfilePageTests`, `NoAttributesFormTests` and `OidcSignInFactory`. Verified by `dotnet test`.

## 3. Docs

- [x] 3.1 No docs change: the user guide and configuration reference already describe attributes as optional.
