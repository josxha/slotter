# Quickstart: Manage Roles

## Setup

```bash
cd Slotter
dotnet ef database update
dotnet run
```

## Automated tests

```bash
dotnet test
```

## Manual validation

1. Empty database: register and confirm user A, sign in → menu shows "Roles"; A is member of
   "Administrator" (Story 4).
2. Register user B, sign in → no "Roles" entry, `/roles` shows access denied, opening hours
   read-only (Story 3).
3. As A: create "Shift staff" with "Manage opening hours" (Story 1); on `/roles/users` find B by
   part of the last name, assign "Shift staff" (Story 2).
4. As B (no new sign-in): opening hours show create/edit actions (FR-007).
5. As A: remove A from "Administrator" → rejected, last member (Story 4). Delete "Shift staff" →
   confirmation names B; after confirming, B loses the actions (Story 5).
