## MODIFIED Requirements

### Requirement: Restore dialog
"Restore" on a backup, or "Upload and restore" with a file (and a password field for encrypted files), SHALL open a dialog with: section selection (dependencies as when creating), per section "prefer system" or "prefer backup" and "keep" or "delete" records only in the system, and the preview of the current selection (see backups). Changing an option SHALL update the preview.

#### Scenario: Preview counts
- **GIVEN** a backup with 3 blocks, one of them changed since and one deleted since
- **WHEN** the user opens the restore dialog and selects blocks
- **THEN** the blocks row shows 1 new, 1 identical, 1 conflicting

#### Scenario: Conflict details
- **GIVEN** a backup in which "Laser cutter" has 2 instances and the system has 3
- **WHEN** the user opens the conflicts of the resources section
- **THEN** "Laser cutter" is listed with instances 2 in the backup and 3 in the system
