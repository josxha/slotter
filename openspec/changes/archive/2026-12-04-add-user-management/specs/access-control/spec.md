# Spec Delta

## Purpose

Prevents gaining permissions through role management: users can only pass on permissions they hold themselves.

## MODIFIED Requirements

### Requirement: Administrator membership changed by administrators only
A user SHALL create a role, change a role's permissions, delete a role, add a member to a role, or remove a member from a role only if the user holds every permission the role has (before and after the change). Because `Administrator` holds every permission, only members of `Administrator` SHALL add or remove its members. The check SHALL use the acting user's permissions at the time of the change.

#### Scenario: Role manager adds themselves to Administrator
- **GIVEN** "jdoe" holds "manage roles" through role "Role managers" and is not an administrator
- **WHEN** "jdoe" adds themselves to `Administrator` or removes an administrator
- **THEN** the change is rejected with a message that the user does not hold all permissions of the role

#### Scenario: Administrator adds an administrator
- **WHEN** a member of `Administrator` adds "anna" to `Administrator`
- **THEN** "anna" holds `Administrator`

#### Scenario: Pass on own permissions
- **GIVEN** "jdoe" holds "manage roles" and "view event log"
- **WHEN** "jdoe" adds "ben" to role "Log readers" with only "view event log"
- **THEN** "ben" holds "Log readers"

#### Scenario: Grant a permission not held
- **GIVEN** "jdoe" holds "manage roles" but not "manage opening hours"
- **WHEN** "jdoe" adds "manage opening hours" to role "Role managers" or adds a member to a role with "manage opening hours"
- **THEN** the change is rejected and nothing changes

#### Scenario: Delete a role with more permissions
- **GIVEN** role "Staff" has "manage opening hours" and "jdoe" does not
- **WHEN** "jdoe" deletes "Staff"
- **THEN** the deletion is rejected

### Requirement: At least one administrator
The system SHALL reject removing the last active member of `Administrator` from the role and deleting or deactivating the account of the last active member, so that roles and accounts can always be managed. Deactivated members SHALL NOT count, because only an active administrator can reactivate them.

#### Scenario: Remove last administrator
- **GIVEN** `Administrator` has exactly one member
- **WHEN** that member is removed from the role
- **THEN** the change is rejected with a message that at least one administrator is required

#### Scenario: Delete the last administrator's account
- **GIVEN** `Administrator` has exactly one member
- **WHEN** that member deletes their own account
- **THEN** the deletion is rejected with a message that at least one administrator is required

#### Scenario: Only deactivated administrators would remain
- **GIVEN** `Administrator` has the active member "anna" and the deactivated member "ben"
- **WHEN** "anna" is removed from the role or her account is deleted
- **THEN** the change is rejected with a message that at least one administrator is required

#### Scenario: Remove one of two administrators
- **GIVEN** `Administrator` has two active members
- **WHEN** one of them removes themselves from the role
- **THEN** the change is saved and the user loses all permissions not granted by other roles
