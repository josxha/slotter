## 1. Management list

- [x] 1.1 Replace `EventPeriod` in `EventListFilter`/`EventService.GetAllAsync` with `From`/`To` (overlap, ascending); verify with `EventServiceTests` (default range, to limit, cleared from, running event, show cancelled)
- [x] 1.2 `EventManageList.razor`: "from"/"to" date fields instead of the select, from defaults to today; verify with the bUnit tests of the page
- [x] 1.3 Bind the steps of "Default period shown", "Events of a period", "Past events", "Running event stays listed" (event-management-ui) and list them in `covered-scenarios.txt`; run these scenarios locally

## 2. Participant overview

- [x] 2.1 `EventsPage.razor`: remove the "from" and "to" fields; verify with a bUnit test that the overview has no date fields
- [x] 2.2 Remove the binding scope and `covered-scenarios.txt` entry of the dropped scenario; run the event-registration-ui overview scenarios locally

## 3. Documentation

- [x] 3.1 `docs/features/events.md`: mention the period filter of "Manage"; check with the docs build
