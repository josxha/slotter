# Booking fields and feedback

Resources and resource groups ask their own questions: when booking (e.g. "Cost centre", "Purpose") or as feedback after the booking (e.g. "Parts returned", "Defects"). Staff then complete the booking. Fields from [configuration](../get-started/configuration.md#bookings) still apply to every booking; use them for instance-wide questions such as terms of use.

## Define fields

In the [resource form](resources.md) or the [group form](resource-groups.md) under **Booking fields**, select **Add field** and enter:

| Setting | Meaning |
|---|---|
| Label | At most 200 characters. |
| Type | Text (with maximum length), checkbox, selection (one choice per line) or, for feedback, checklist (one item per line). |
| Required | Text and selection need a value, a checkbox must be checked. A checklist is never required: unchecked items are shown as missing. |
| Asked | **When booking** or **As feedback**. |
| Given by | Feedback only: **User** (the user the booking is for), **Staff** (holders of "Complete bookings") or **Both**, each with a separate answer. |
| Link | Optional page the label links to. |

Up to 20 fields each; the arrows change the order. A booking asks the fields of its resource's group first, then those of the resource.

Answers keep the label they were given with. Changing or removing a field does not change answers already given.

## When booking

The details step of [**Book**](bookings.md#book) and the staff edit form show the fields of the selected resources; for **any** of a group, those of the chosen resource. The booking page, its history and the confirmation email list the answers.

## Feedback and completion

From the end of a booking:

- The user the booking is for fills in **Your feedback** on the booking page and may change it until the booking is completed.
- Holders of "Complete bookings" select **Complete** on the booking page, see the user's feedback, answer the staff fields and confirm. A booking is completed once; cancelled bookings cannot be completed.

The booking page then shows **Feedback** with who completed it and when, each answer (with the name of who gave it for fields of both sides) and the missing checklist items. Completing and giving feedback are listed in the booking history; completing is also recorded in the [event log](event-log.md).

Bookings of [events](events.md) take feedback too; the event's responsible user gives the user's answers.

"Complete bookings" opens bookings of all users but does not list them; combine it with "View bookings" to find them under **All bookings**.

## Rules

[booking fields spec](https://github.com/josxha/slotter/blob/main/openspec/changes/add-booking-fields/specs/booking-fields/spec.md), [booking completion spec](https://github.com/josxha/slotter/blob/main/openspec/changes/add-booking-fields/specs/booking-completion/spec.md), [resource management UI spec](https://github.com/josxha/slotter/blob/main/openspec/changes/add-booking-fields/specs/resource-management-ui/spec.md). Details page: [booking UI spec](https://github.com/josxha/slotter/blob/main/openspec/changes/add-booking-fields/specs/booking-ui/spec.md).
