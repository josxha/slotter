# Scenarios of openspec/specs/booking-ui/spec.md
Feature: booking-ui
  Pages to book resources, view a booking, list one's own bookings, and cancel or change bookings.

  Rule: Navigation entry and page access

    Scenario: User without booking permission
      Given "max" holds "book for others" but not "book resources"
      And "max" is signed in
      When "max" opens `/book`
      Then the access denied page is shown
      And the navigation has no "Book" entry

  Rule: Resource selection

    Scenario: Only bookable resources
      Given "jdoe" holds "book resources"
      And "jdoe" has booking access to "Prusa MK4" but not to "Laser cutter"
      And "jdoe" is signed in
      When "jdoe" opens `/book`
      Then "Prusa MK4" is shown as chip and "Laser cutter" is not

  Rule: After saving

    Scenario: Save
      Given "jdoe" holds "book resources"
      And the resource "Prusa MK4"
      And "jdoe" is signed in
      When "jdoe" books "Prusa MK4" for 1 hour on Monday at 13:00
      Then the details page of the new booking is shown with "Booking saved."

  Rule: Booking details page

    Scenario: Foreign booking
      Given "jdoe" holds "book resources"
      And "anna" holds "book resources"
      And the resource "Prusa MK4"
      And a booking of "jdoe" for "Prusa MK4" on Monday 13:00–14:00
      And "anna" is signed in
      When "anna" opens the details page of that booking
      Then "not found" is shown

  Rule: Localized booking pages

    Scenario: German page
      Given the UI language is German
      And "jdoe" holds "book resources"
      And the resource "Prusa MK4"
      And "jdoe" is signed in
      When "jdoe" opens `/book`
      Then all labels are German

  Rule: Bookings page

    Scenario Outline: Navigation entry and title
      Given the UI language is <language>
      And "jdoe" is signed in without any permission
      When the user opens `/bookings`
      Then the page title is "<title>"
      And the navigation has a "<title>" entry

      Examples:
        | language | title     |
        | English  | Bookings  |
        | German   | Buchungen |
