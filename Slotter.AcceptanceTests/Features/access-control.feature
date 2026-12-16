# Scenarios of openspec/specs/access-control/spec.md
Feature: access-control
  Permissions, roles and their assignment to users.

  Rule: Return to the requested page after sign-in

    Scenario: Page of the app
      Given "jdoe" has an account without any permission
      And an anonymous visitor who opened `/calendar`
      When the visitor signs in as "jdoe"
      Then the booking calendar is shown
