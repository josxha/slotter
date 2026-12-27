# Booking fields and feedback

Resources and resource groups can ask their own questions: when booking (e.g. "Purpose", "Cost centre") or as feedback after the booking (e.g. "Parts returned", "Defects"). Staff then complete the booking. Questions for every booking of the instance, such as accepting the terms of use, are set up by the operator ([Configuration](../get-started/configuration.md#bookings)).

## Define fields

Fields are defined once under **Booking fields** and then assigned to [resource groups](resource-groups.md) and [resources](resources.md). Each field has a unique name, shown only in administration, and a label that users see, so fields with the same label (e.g. "Purpose" for the 3D printers and for the wood shop) can be told apart. Each field has a type (text, checkbox, selection or, for feedback, checklist) and may link to a page such as the terms of use. Feedback fields are answered by the user, by staff, by both, or by either of them. The list shows which groups and resources use each field; a field can be copied as a starting point for a similar one.

![List of booking fields with the groups and resources that use them](../images/screenshots/booking-field-list.png){ .screenshot }

## Assign fields

The resource and group forms list the assigned fields under **Booking fields**. Choose a field from the list, set whether it is required there, and change the order. **New booking field** creates a field in the form; it is added to the list when the form is saved.

![Booking fields of a group: one field from the list, required, and a new field](../images/screenshots/booking-fields.png){ .screenshot }

A booking asks the fields of the group first, then those of the resource. A field assigned to both is asked once. Changing a field changes it for every group and resource that uses it; answers keep the label they were given with, so earlier answers stay as they were. A field can only be deleted when no group or resource uses it. [Statistics](statistics.md) show a shared field as one breakdown and filter.

## Feedback and completion

After the end of a booking:

- The user gives feedback on the booking page and may change it until the booking is completed.
- Staff with "Complete bookings" select **Complete**, see the user's feedback, answer their own fields and confirm.

![Completing a booking: staff tick the returned parts and record the condition](../images/screenshots/complete-booking.png){ .screenshot }

The booking page then shows who completed it and when, all answers and the missing checklist items.

![Feedback of a completed booking with a missing part](../images/screenshots/booking-feedback.png){ .screenshot }

To find bookings to complete, combine "Complete bookings" with "View bookings".

## Rules

[Booking fields spec](https://github.com/josxha/slotter/blob/main/openspec/specs/booking-fields/spec.md), [booking completion spec](https://github.com/josxha/slotter/blob/main/openspec/specs/booking-completion/spec.md).
