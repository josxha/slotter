## 1. Data changes

- [x] 1.1 `DataChanges` and `DataChangeInterceptor`: report written entity types after commit, nothing after rollback (verified by `BookingCalendarServiceTests`)
- [x] 1.2 `QueryCacheInvalidator` subscribes to `DataChanges` (verified by the whole suite, which runs with the cache and asserts invalidation)

## 2. Calendar

- [x] 2.1 `NextOpenDayAsync` skips closed days forward and backward, respects the group filter and the limit (verified by `BookingCalendarServiceTests`)
- [x] 2.2 Previous/next in the day view use it; week view unchanged (verified manually with Playwright)
- [x] 2.3 Page reloads after relevant changes and every minute; `Affects` filters types (verified by `BookingCalendarServiceTests` and manually with two browser sessions)

## 3. Docs

- [x] 3.1 `docs/features/booking-calendar.md`; decision 031 in `docs/development/decisions.md`
