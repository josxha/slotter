# Scenarios of openspec/specs/booking-calendar/spec.md
Feature: booking-calendar
  Day and week calendar of resources with bookings, blocked times and free capacity, and selection of a free time to book.

  Rule: Calendar page

    Scenario: Open the calendar
      Given the resources "Laser cutter" and "Prusa MK4"
      And "jdoe" is signed in without any permission
      When "jdoe" opens `/calendar`
      Then today's calendar with all resources is shown
      And the navigation has a "Calendar" entry

    Scenario: Not signed in
      When an anonymous visitor opens `/calendar`
      Then the sign-in page is shown
