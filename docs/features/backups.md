# Backups

Save the data of Slotter to a file and restore all or part of it, for example after a mistake or to move data to another installation. Path: **System → Backups** (`/backups`). "Manage backups" lets you create, download and delete backups and set the schedule; "Restore backups" lets you upload backups and restore them.

![Backups page with the schedule and the list of stored backups](../images/screenshots/backups.png){ .screenshot }

## What a backup contains

A backup holds one or more sections: roles, users, resources (with groups, options and opening hours), blocked times, events, bookings, announcements and the event log. A section that needs another one includes it, e.g. bookings include users, resources and roles. The event log is left out unless you select it.

**Without passwords and sign-in links** leaves out password hashes and links to LDAP or OpenID Connect accounts. Restored local accounts then need a new password (password reset or set by a user manager).

Backups are stored on the server. Download them to keep a copy in another place.

## Create and schedule

- **Create backup** stores a one-time backup of the selected sections.
- **Schedule** sets regular backups: every N hours, daily or weekly at a local time. Scheduled backups keep the newest N (default 14); optionally backups of any kind older than N days are deleted. The newest backup is always kept.

## Download

**Download** offers an optional password. With a password the file is encrypted; Slotter needs the same password to read it again. A lost password cannot be recovered.

## Restore

**Restore** on a stored backup, or **Upload and restore** with a file, opens the restore dialog:

1. Select the sections. Required sections are added.
2. Per section, choose what happens with records that differ (**Prefer system** keeps the current values, **Prefer backup** takes the backup's values) and with records that exist only in the system (**Keep** or **Delete**).
3. The preview counts new, identical and differing records and those only in the system; the differences can be opened per section.
4. Select **Restore** and confirm.

Slotter first creates a backup of the current state (kind "before restore"). While a restore runs, every page shows a maintenance notice and changes are rejected. A restore that would leave no administrator or remove your own account or permission is rejected. Restores, downloads and changes of the schedule are recorded in the [event log](event-log.md).

Records of another installation are matched by earlier restores, then by unique values such as user name, email or resource name, so restoring the same backup twice does not create duplicates.

Operators restore from the command line and find the file format in [Backups and restore](../get-started/backups.md).

## Rules

[backups spec](https://github.com/josxha/slotter/blob/main/openspec/changes/add-backups/specs/backups/spec.md), [backups page spec](https://github.com/josxha/slotter/blob/main/openspec/changes/add-backups/specs/backup-management-ui/spec.md).
