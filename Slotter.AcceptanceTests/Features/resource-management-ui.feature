# Scenarios of openspec/specs/resource-management-ui/spec.md
Feature: resource-management-ui
  Pages to manage resources, their access control and navigation entry.

  Rule: Permission for resource pages

    Scenario Outline: Unauthorized user
      Given a signed-in user without "manage resources"
      When the user opens `<page>` by URL
      Then the access denied page is shown

      Examples:
        | page              |
        | /resources        |
        | /resource-groups  |
        | /resource-options |

    Scenario: Anonymous visitor
      When a visitor who is not signed in opens `/resources` by URL
      Then the sign-in page is shown

  Rule: Navigation entry

    Scenario: Without permission
      Given a user whose only permission is "manage roles"
      When the user opens `/`
      Then the administration navigation shows "Roles"
      And the navigation shows none of "Resources", "Resource groups" and "Options"
