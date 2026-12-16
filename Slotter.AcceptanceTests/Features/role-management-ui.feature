# Scenarios of openspec/specs/role-management-ui/spec.md
Feature: role-management-ui
  Pages to manage roles, their permissions and members, and how navigation reflects a user's permissions.

  Rule: Create and edit a role

    Scenario: Create a role
      Given "lead" holds "manage roles" and "manage opening hours"
      And "lead" is signed in
      When the user creates "Student assistant", checks "manage opening hours" and saves
      Then the role is saved and a success message is shown

  Rule: Navigation follows permissions

    Scenario: Permission-filtered menu
      Given a user whose only role has "manage opening hours"
      When the user opens the "Administration" group
      Then the "Opening hours" entry is shown and the "Roles" entry is not

    Scenario: No management permission
      Given a signed-in user without roles
      When the user opens `/`
      Then no "Administration" group is shown

    Scenario: Current page inside the group
      Given a user whose only role has "manage roles"
      When the user opens `/roles`
      Then the "Administration" group is expanded
