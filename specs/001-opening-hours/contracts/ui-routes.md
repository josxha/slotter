# UI Contract: Opening Hours

| Route | Access | Purpose |
|---|---|---|
| `/opening-hours` | signed-in | List schedules; delete (permission) |
| `/opening-hours/{id}?week=yyyy-MM-dd` | signed-in | Effective hours of the week containing `week` (default: today) (FR-015, FR-016) |
| `/opening-hours/new` | permission | Create schedule |
| `/opening-hours/{id}/edit` | permission | Edit schedule, seasonal periods, overrides |

Reads (`OpeningHoursQueries`, no permission): `ListAsync`, `GetAsync`, `GetWeekAsync`, `IsOpenAsync`.
Commands (`OpeningHoursService`, take the `ClaimsPrincipal`): `SaveAsync` (errors or warnings),
`DeleteAsync` (deleted, not found, or in use with the using schedules). Commands throw
`UnauthorizedAccessException` without the permission.

Configuration: `Authorization:Administrators` (array of user names),
`OpeningHours:TimeZone` (IANA id, default `Europe/Berlin`) used to determine "today".
