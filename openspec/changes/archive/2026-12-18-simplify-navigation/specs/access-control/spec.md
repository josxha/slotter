## MODIFIED Requirements

### Requirement: Return to the requested page after sign-in
After sign-in, the user SHALL be taken to the return URL if it points to a page of the app that the user may open, regardless of `http` or `https`. A return URL that points outside the app (other host, port or path base) or to a page the user may not open SHALL lead to the home page.

#### Scenario: Page of the app
- **GIVEN** an anonymous visitor who opened the booking calendar and was redirected to sign-in
- **WHEN** the visitor signs in
- **THEN** the booking calendar is shown

#### Scenario: Scheme differs behind a proxy
- **GIVEN** the return URL `http://slotter.example.org/calendar` on an instance reached as `https://slotter.example.org/`
- **WHEN** the user signs in
- **THEN** the booking calendar is shown

#### Scenario: Return URL outside the app
- **GIVEN** the return URL `https://other.example.org/` or `https://slotter.example.org///other.example.org/`
- **WHEN** the user signs in
- **THEN** the home page is shown

#### Scenario: Page the user may not open
- **GIVEN** the return URL `/roles`
- **AND** "jdoe" holds no permission
- **WHEN** "jdoe" signs in
- **THEN** the home page is shown
