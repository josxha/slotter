# Email templates

Slotter sends emails for accounts, bookings, events and announcements. The text of each email can be adapted per language under **System → Email templates** with the permission "Manage email templates".

![Edit an email template](../images/screenshots/email-template-edit.png)

## Edit a template

1. Open **Email templates**. The list shows every email, when it is sent, and per language whether it uses the default or a customized text.
2. Select an email and the language.
3. Change the subject, the text and the label of the button. The text can contain headings, bold, italic, lists, quotes and links.
4. Insert placeholders such as `{RecipientName}` or `{Interval}` from the list next to the form; they are replaced when the email is sent. Required placeholders, such as the code of a password reset, cannot be removed. `{ProductName}` is the name of the instance, `{Logo}` inserts its logo into the text.
5. Check the preview, which fills the placeholders with example values, and save.

The link of the button, for example to the booking, is added below the text and cannot be changed. **Reset to default** removes the customization; the email then uses the text shipped with Slotter, including changes in later versions. Saving and resetting are recorded in the [event log](event-log.md). Customized templates can be included in [backups](backups.md).

## Rules

[Email templates spec](https://github.com/josxha/slotter/blob/main/openspec/specs/email-templates/spec.md), [email templates UI spec](https://github.com/josxha/slotter/blob/main/openspec/specs/email-templates-ui/spec.md).
