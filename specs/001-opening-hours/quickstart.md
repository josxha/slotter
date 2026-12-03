# Quickstart: Manage Opening Hours

## Prerequisites

- .NET 10 SDK
- `dotnet tool install --global dotnet-ef` (for the database update)

## Setup

```bash
cd Slotter
dotnet ef database update
dotnet user-secrets set "Authorization:Administrators:0" "admin@example.com"
dotnet run
```

Register and confirm `admin@example.com`, sign in.

## Automated tests

```bash
dotnet test
```

## Manual validation

1. `/opening-hours/new`: create "Lab" Mon–Thu 12:30–18:30, Fri 12:30–15:30 → week view shows
   these windows, Sat/Sun closed (Story 1).
2. Add seasonal period 2027-08-01 to 2027-09-30, Mon–Fri 10:00–14:00 → week of 2027-08-02 shows
   10:00–14:00 (Story 2).
3. Add override 2027-05-06 closed, reason "Ascension Day" → week of 2027-05-03 shows Thursday
   closed with reason (Story 3).
4. Create "University building" Mon–Fri 07:00–20:00, set as parent of "Lab", add a Lab window
   Monday 18:00–21:00 → saved with warning; effective 18:00–20:00 (Story 4).
5. Delete "University building" → rejected, "Lab" listed (Story 5).
6. Sign in as another user → list and week view visible, no edit or delete (Story 6).
