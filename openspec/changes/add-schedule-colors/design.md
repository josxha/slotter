## Context

The calendar computes per resource the windows open for the viewer (free slots, closed shading) and for any role (shown hours). Schedules of a resource are its default schedule and its role-specific schedules.

## Decisions

- Fixed palette as enum `ScheduleColor` instead of free hex values: six hues of the colour-blind-safe Okabe–Ito palette (green, blue, yellow, orange, red, purple). Each band has a light fill, so bookings stay readable, and a top border in the full colour, so the colour stays visible on white and under the closed hatching. The CSS classes `.oh-<colour>` are defined in one place; a dark theme could override them later. Stored as text so new colours do not shift values.
- The band carries no text. The slot tooltip names the coloured schedules open at that time, and the legend names all of them, so the colour is not the only way to tell schedules apart.
- Bands show the effective windows of each coloured schedule (validity, exceptions and parent applied), for every viewer, not only the viewer's own schedules. Users see when the resource opens for other roles; whether they may book a slot still follows their own opening hours.
- Bands are drawn below the closed shading and the entries. Overlapping bands of two schedules mix visually; no merging.
- The legend lists only the coloured schedules in the shown days, so it stays short.

## Risks / Trade-offs

- Showing the names of role-specific schedules to all viewers reveals that the schedule exists. Schedule names are not personal data; administrators who do not want this leave the colour empty.
