# Proposal

## Why

End times at midnight are shown as "24:00", while start times at midnight show "00:00". In English the other times use the 12-hour format, so "24:00" also mixes formats.

## What Changes

- Midnight is shown as "00:00" (English: "12:00 AM") for start and end times. Whether it is a start or an end makes clear which day it belongs to.
- Help and error texts of the opening hours form no longer mention "24:00".

## Capabilities

### New Capabilities

### Modified Capabilities
- `app-layout`: new requirement "Midnight in times".

## Impact

- Changed: `TimeWindow.FormatMinute`, `BookingFormat.Interval`, `BookingCalendar.Time`, `BookingWizard.SlotText`, resx `OH_Form_MidnightHelp`, `OH_Err_WindowOutOfDay`.
- Internally the end of the day stays minute 1440.
