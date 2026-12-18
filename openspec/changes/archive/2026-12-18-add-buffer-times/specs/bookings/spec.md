## ADDED Requirements

### Requirement: Buffers between bookings
For the instance limit (see "Instances limit concurrent bookings"), a booking SHALL count from its start minus the part of the buffer before that exceeds the buffer after, until its end plus the buffer after. Two consecutive bookings on one instance SHALL so be at least the larger buffer apart. A violation SHALL name the resource and the conflicting booking with its buffer.

#### Scenario: Cooling time after a booking
- **GIVEN** "Laser cutter" with 1 instance, buffer after 30, is booked Monday 13:00–14:00
- **WHEN** "anna" books it Monday 14:00–15:00
- **THEN** the booking is rejected with "Laser cutter is already booked 13:00–14:00 (with buffer until 14:30)"

#### Scenario: Buffers do not add up
- **GIVEN** "Laser cutter" with 1 instance, buffer before 30 and buffer after 30, is booked Monday 13:00–14:00
- **WHEN** "anna" books it Monday 14:30–15:30
- **THEN** the booking is saved

#### Scenario: Buffer of one instance only
- **GIVEN** "Prusa MK4" with 2 instances, buffer after 30, is booked once Monday 13:00–14:00
- **WHEN** "anna" books it Monday 14:00–15:00
- **THEN** the booking is saved

### Requirement: Override booking rules
The permission catalog SHALL contain "Ignore buffer times" and "Ignore minimum duration" in the category "Bookings". When the booking user holds one of them, a violation of the buffers or of the minimum duration SHALL be reported as a warning and SHALL NOT prevent saving. Other rules SHALL still reject the booking.

#### Scenario: Short internal booking
- **GIVEN** "Embroidery machine" with minimum duration 120; "assistant" holds "Book resources" and "Ignore minimum duration"
- **WHEN** "assistant" books it Monday 13:00–14:00
- **THEN** the booking is saved with the warning "shorter than the minimum duration"

#### Scenario: Booking into a buffer
- **GIVEN** "Laser cutter" with 1 instance, buffer after 30, is booked Monday 13:00–14:00; "assistant" holds "Book resources" and "Ignore buffer times"
- **WHEN** "assistant" books it Monday 14:00–15:00
- **THEN** the booking is saved with a warning naming the buffer

#### Scenario: Overlap is still rejected
- **GIVEN** the same booking and "assistant" holds "Ignore buffer times"
- **WHEN** "assistant" books "Laser cutter" Monday 13:30–14:30
- **THEN** the booking is rejected with "Laser cutter is already booked 13:00–14:00"
