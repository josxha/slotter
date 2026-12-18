# Announcements

Announcements are short notes on the home page, for example "Closed on Friday" or "New resin available". Path: **Administration → Announcements** (`/announcements`). Needs the permission "Manage announcements".

## Create or edit an announcement

1. Open **Announcements** and select **New announcement**, an existing announcement, or **Copy** on one.
2. Enter a title and the text. The text is plain text; line breaks are kept.
3. Optionally set **Visible from** and **Visible until** (last day shown). Without them the announcement is shown from saving until it is deleted.
4. Optionally pin it to the top.
5. Choose the audience:
    - **Everyone**: also visitors who are not signed in.
    - **All signed-in users**.
    - **Selected roles**: only holders of one of the roles, e.g. "Staff".
6. Optionally switch on **Send by email** (new announcements only, offered when email delivery is set up). The email goes once, when saving, to the active accounts with a confirmed email address in the audience, and names the visibility period. **Only users active in the last N days** limits it to accounts with a sign-in or use of the app, a booking made for them or an attended event in that period.
7. Save.

An existing announcement shows whether and when it was sent by email. Editing it does not send it again. Each sending is recorded in the [event log](event-log.md) with the number of recipients.

The list shows all announcements, including those not yet visible and expired ones.

## On the home page

The home page shows the announcements for the viewer: pinned ones first, then the newest. Announcements whose first day is at most 7 days ago are marked **New**.

## Rules

Email rules: [announcement email in the announcements spec](https://github.com/josxha/slotter/blob/main/openspec/changes/email-announcements/specs/announcements/spec.md).

[announcements spec](https://github.com/josxha/slotter/blob/main/openspec/specs/announcements/spec.md), [UI spec](https://github.com/josxha/slotter/blob/main/openspec/specs/announcements-ui/spec.md).
