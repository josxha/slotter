## Context

The calendar computes per resource the windows open for the viewer (free slots, closed shading) and for any role (shown hours). Schedules of a resource are its default schedule and its role-specific schedules.

## Decisions

- Fixed palette as enum `ScheduleColor` instead of free hex values. Pastel tones keep bookings readable on top, and both themes can define the CSS classes `.oh-<colour>` in one place. Stored as text so new colours do not shift values.
- Bands show the effective windows of each coloured schedule (validity, exceptions and parent applied), for every viewer, not only the viewer's own schedules. Users see when the resource opens for other roles; whether they may book a slot still follows their own opening hours.
- Bands are drawn below the closed shading and the entries. Overlapping bands of two schedules mix visually; no merging.
- The legend lists only the coloured schedules in the shown days, so it stays short.

## Risks / Trade-offs

- Showing the names of role-specific schedules to all viewers reveals that the schedule exists. Schedule names are not personal data; administrators who do not want this leave the colour empty.
