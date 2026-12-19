# Backups

Save the data of Slotter and restore all or part of it, for example after a mistake or to move data to another installation. Backups are found under **System → Backups**. "Manage backups" allows creating, downloading and scheduling backups; "Restore backups" allows restoring them.

![Backups page with the schedule and the list of stored backups](https://raw.githubusercontent.com/josxha/slotter/ee1db62df1727508925be05db8c2e25934b39449/docs/backups.png){ .screenshot }

## Create and schedule

- Choose the sections to back up: roles, users, resources, blocks, events, bookings, announcements and the event log. Sections that others depend on are included, e.g. bookings include users and resources.
- Create a backup now, or set a schedule (every few hours, daily or weekly) and how many backups to keep.
- Optionally leave out passwords and sign-in links.

## Download

Backups are stored on the server. Download them to keep a copy elsewhere, optionally encrypted with a password. A lost password cannot be recovered.

## Restore

Restore a stored backup or upload a file. Select the sections, then decide per section which version wins for records that differ, and whether records that exist only in the system are kept or deleted. A preview counts new, identical and differing records before anything changes.

![Restore dialog with sections and a preview of the differences](https://raw.githubusercontent.com/josxha/slotter/0c7863a5392d31f46da060925f2fb7471e9b5d7b/146/restore.png){ .screenshot }

Before restoring, Slotter backs up the current state. While a restore runs, users see a maintenance notice. Restoring the same backup twice creates no duplicates.

Operators find storage, the command line and the file format in [Backups and restore](../get-started/backups.md).

## Rules

[Backups spec](https://github.com/josxha/slotter/blob/main/openspec/specs/backups/spec.md), [backups page spec](https://github.com/josxha/slotter/blob/main/openspec/specs/backup-management-ui/spec.md).
