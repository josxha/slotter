# Booking fields and feedback

Resources and resource groups can ask their own questions: when booking (e.g. "Purpose", "Cost centre") or as feedback after the booking (e.g. "Parts returned", "Defects"). Staff then complete the booking. Questions for every booking of the instance, such as accepting the terms of use, are set up by the operator ([Configuration](../get-started/configuration.md#bookings)).

## Define fields

Fields are added under **Booking fields** in the [resource form](resources.md) or the [group form](resource-groups.md). Each field has a label, a type (text, checkbox, selection or, for feedback, checklist), may be required and may link to a page such as the terms of use. Feedback fields are answered by the user, by staff, by both, or by either of them.

![Booking fields of a camera: purpose when booking, a checklist and a condition as feedback](https://raw.githubusercontent.com/josxha/slotter/0c7863a5392d31f46da060925f2fb7471e9b5d7b/121/resource-booking-fields.png){ .screenshot }

A booking asks the fields of the group first, then those of the resource. Answers keep the label they were given with, so changing a field does not change earlier answers.

## Feedback and completion

After the end of a booking:

- The user gives feedback on the booking page and may change it until the booking is completed.
- Staff with "Complete bookings" select **Complete**, see the user's feedback, answer their own fields and confirm.

![Completing a booking: staff tick the returned parts and record the condition](https://raw.githubusercontent.com/josxha/slotter/0c7863a5392d31f46da060925f2fb7471e9b5d7b/121/complete-dialog.png){ .screenshot }

The booking page then shows who completed it and when, all answers and the missing checklist items.

![Feedback of a completed booking with a missing part](https://raw.githubusercontent.com/josxha/slotter/0c7863a5392d31f46da060925f2fb7471e9b5d7b/121/booking-feedback.png){ .screenshot }

To find bookings to complete, combine "Complete bookings" with "View bookings".

## Rules

[Booking fields spec](https://github.com/josxha/slotter/blob/main/openspec/specs/booking-fields/spec.md), [booking completion spec](https://github.com/josxha/slotter/blob/main/openspec/specs/booking-completion/spec.md).
