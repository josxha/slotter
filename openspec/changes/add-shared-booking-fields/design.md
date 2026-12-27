## Context

`BookingField` rows belong to exactly one resource or group (`ResourceId`/`ResourceGroupId`, check constraint `CK_BookingFields_Owner`) and carry `Position` and `Required`. Forms edit them inline through `FieldListEditor`; `BookingFieldSync` replaces the owner's rows on save. `BookingFieldValue.FieldId` points to the field (set null on delete). Statistics key field dimensions by field id and label them "Label (Owner)". Options already follow the target pattern: `ResourceOption` plus `ResourceOptionAssignment` (resource, option, required).

## Goals / Non-Goals

**Goals:**
- Fields as stand-alone records, assigned to groups and resources like options.
- Keep answers, history, emails and completion working unchanged on top of a resolved field list.

**Non-Goals:**
- Translatable field labels (content translations do not cover fields today).
- Internal vs. display names (issue #193).

## Decisions

### Assignment entity, mirroring options
New `BookingFieldAssignment` (Id, FieldId, ResourceId?, ResourceGroupId?, Position, Required) with a check constraint "exactly one owner" and unique indexes (FieldId, ResourceId) and (FieldId, ResourceGroupId). Cascade on owner and field delete is not used for the field: the service rejects deleting an assigned field, the FK is `Restrict`. `BookingField` loses ResourceId, ResourceGroupId, Position and Required.
Alternative: many-to-many without payload. Rejected: required and order are per assignment.

### Resolved fields for the booking rules
`BookingFieldRules.For(resource, phase)` returns copies of the assigned fields: group assignments by position, then resource assignments by position; a field in both appears once at the group position. Each copy carries `Required = group || resource` in a property EF Core ignores (`BookingField.WithRequired`), so `Definition`, `Check`, `Resolve` and `AnsweredBy` keep their signatures. The copies are new objects; tracked entities are not changed. Keys stay `field:<fieldId>`, so stored answers, inputs and history keep working.
Alternative: a `ResolvedField(BookingField, bool Required)` record. Rejected: changes every caller of the rules for the same result.

### Services and pages
`BookingFieldService` (list with usage, get, save, delete with usage check, copy) under the write lock, events `FieldCreated`, `FieldChanged`, `FieldDeleted` in the resources category (like `GroupCreated`). Validation moves from `NormalizeAndValidate(list)` to a per-field check plus an assignment check (max 20, no duplicates, no required checklist). Pages `BookingFieldList.razor` (`/booking-fields`) and `BookingFieldEdit.razor` (`/booking-fields/new`, `/{id}`), reusing the single-field editor part of `FieldListEditor`. Resource and group forms get an assignment list (select from the field list, labelled "Label (type, phase)" so equal labels can be told apart; required switch, reorder, remove) and "New booking field" rows saved in the same transaction, like `NewOptionRows`.

### Statistics
Collect field ids assigned to the scope's groups and resources, one dimension per field. Label = field label; if two dimensions share a label, append the sorted, localized owner names. Dimension keys stay `field:<id>`, so saved URLs of shared fields keep working after the migration only where the id survived (see Risks).

### Migration
One EF migration: create `BookingFieldAssignments`, insert one assignment per old row (owner, position, required), then merge duplicates: group old rows by (label, type, max length, choices JSON, url, phase, filled by), keep the lowest id, repoint assignments and `BookingFieldValues.FieldId` to it, delete the others; a booking that answered two merged fields keeps one answer per side (a non-empty one first); then drop the old columns. Written in SQL inside the migration. Two identical fields on the same owner become one assignment (kept at the first position, required if either was).

### Backups
Format version 10: section resources holds `BookingFields` without owner columns and `BookingFieldAssignments`. Upgrade step 9 → 10 splits each old field record into a field and an assignment with the same id. It does not merge identical fields: upgrade steps work one record at a time, and a restored version-9 backup gets the same fields it had before, each assigned once. Restored into an instance that already ran the migration, the merged-away fields come back as separate fields: unassigned when the system values are kept, assigned again when the backup is preferred (documented for operators in the backups page).

### Copy a resource
`Resource.CopyAsNew` copies assignments, not fields.

## Risks / Trade-offs

- [Merged ids change statistic URLs and `field:<id>` keys of deleted duplicates] → only links with a merged-away id lose that dimension; answers move to the kept id, so counts stay right.
- [Conflicts with draft PR 202, which rewrites the resource and group forms] → keep form changes in separate components (`BookingFieldAssignmentList`), rebase on whichever merges first.
- [Editing a shared field affects groups the editor did not look at] → the field form lists where the field is used.

## Migration Plan

Automatic on startup with the other EF migrations. Rollback: restore a backup taken before the update (down migration does not split merged fields).
