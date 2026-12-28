## Context

Group defaults and resource overrides exist since decision 062: `BookingSettings` (owned type on group and resource), `ResourceOverrides` flags, unmapped resolver properties on `Resource`. "Start not in the past" is checked in `BookingService` next to the pure `BookingRules.Check`, because it needs the clock. Override permissions ("Ignore buffer times", "Ignore minimum duration") turn a violation into a warning through `BookingParty`.

## Goals / Non-Goals

**Goals:** optional horizon per group with resource override; rejection with latest start; warning for holders of "Ignore booking horizon"; booking page and calendar offer nothing beyond it.

**Non-Goals:** limits on the end of a booking, per-role horizons, quotas per user (#63), limits on events or blocks.

## Decisions

- **Start counts, not the end.** The issue leaves it open. "How far ahead" refers to when a booking begins; long bookings (loans, `EndInLaterOpening`) that start in time stay possible. Latest start = now + horizon, inclusive.
- **Own permission instead of "Book for others".** Follows the existing ignore permissions and the rule to split unclear permissions. Holders get a warning, not a silent pass. `Administrator` holds it implicitly.
- **Storage:** `BookingSettings.BookingHorizonMinutes` (`int?`, null = no limit), `ResourceOverrides.BookingHorizon = 256`, included in `All`. Resolver property `Resource.BookingHorizonMinutes`. Range 1–525600 like the cancellation deadline (`Resource.MaxBookingHorizonMinutes`), validated in `ResourceRules` for group and resource (`ResourceIssueCodes.BookingHorizonInvalid`, field `BookingHorizon`).
- **Check location:** `BookingService`, beside `StartsInPast`, with the same "unchanged start" exemption on changes. New `BookingProblemCode.BeyondHorizon` with the latest start and the horizon as arguments; reported as warning when the booker ignores it. Event bookings use their own path and stay unchecked.
- **Availability:** `BookingSlots` (free start times, free resources) and the start slot of a calendar selection take a cut-off `now + horizon` (none for holders of the ignore permission, `RuleOverrides.BookingHorizon`). For "any" of a group a start is offered if one resource allows it; the booking page shows the longest horizon of the candidates. The staff edit form shows the problem through its live check.
- **Migration:** nullable column on group defaults and resource own settings; existing rows get null (no limit) and no override bit, so behavior is unchanged. Backup format +1 (16) with an upgrade step that adds nothing (missing value = null). Decision log entry for the "start counts" and permission choices.

## Risks / Trade-offs

- [Open change for resource sets touches the same settings] → whichever merges later rebases; members of a set get no own horizon like other settings.
- [Migration, backup format and decision numbers collide with other open PRs] → the PR that merges later takes the next free numbers.
- [Calendar cells beyond the horizon look free] → a selection cannot start in them, but may cover them after a start within the horizon; a hint on the booking page explains the limit. A visual mark in the grid can follow if needed.
