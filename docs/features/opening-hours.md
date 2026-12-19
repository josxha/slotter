# Opening hours

Opening hours are named schedules, e.g. "Building" or "Lab", that define when resources can be booked. They are managed under **Resources → Opening hours** with the permission "Manage opening hours".

![Opening hours with weekly time windows](https://raw.githubusercontent.com/josxha/slotter/ee1db62df1727508925be05db8c2e25934b39449/docs/opening-hours.png){ .screenshot }

## What a schedule contains

- **Weekly hours**: per weekday closed or open in one or more time windows, e.g. 12:30–13:15 and 13:45–18:30.
- **Validity period**: optional first and last day. Outside of it the schedule is closed.
- **Exceptions**: single days or date ranges with a reason, either closed (e.g. a holiday) or with other hours.
- **Parent schedule**: a schedule inside another one is open only when both are open, e.g. "Lab" inside "Building". Closing the building on a holiday closes the lab too.
- **Colour**: optional. The [booking calendar](booking-calendar.md) shows the hours of coloured schedules as background bands with a legend.

Times are local times in the instance time zone.

## Create or edit a schedule

1. Select **New schedule**, an existing schedule, or **Copy** on one.
2. Enter the name, and optionally a colour, a parent and a validity period.
3. Set the hours per weekday. **Copy to** applies one day's hours to other days.
4. Add exceptions.
5. Save.

A saved schedule shows a week preview of the effective hours, including exceptions and parent limits.

A schedule that is still in use, e.g. by a resource or as a parent, cannot be deleted; the page names what uses it.

## Rules

[Opening hours spec](https://github.com/josxha/slotter/blob/main/openspec/specs/opening-hours/spec.md), [opening hours UI spec](https://github.com/josxha/slotter/blob/main/openspec/specs/opening-hours-management-ui/spec.md).
