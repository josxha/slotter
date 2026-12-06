## 1. Copy

- [x] 1.1 `Resource.CopyAsNew` and `ResourceOption.CopyAsNew`; verified by `ResourceServiceTests.Copy_saves_a_new_resource_with_all_settings_and_leaves_the_original`, `Copy_saves_a_new_option_with_values_and_roles` and `CopyAsNewTests`
- [x] 1.2 `ScheduleForm.CopyOf`; verified by `ScheduleFormTests.Copy_of_a_schedule_is_unsaved_with_new_name_and_same_hours`
- [x] 1.3 Copy buttons (shared `CopyButton`) in the lists and `copy` query parameter in the edit pages of opening hours, resources, options, blocked times and roles; verified manually in the browser
- [x] 1.4 Role copy takes only permissions the user holds; verified by `RoleRulesTests.Copy_takes_only_permissions_the_actor_holds`
- [x] 1.5 Copy names fit the maximum length; verified by `CopyNameTests`
- [x] 1.6 Shared resource strings `Common_Copy` and `Common_CopyName` (replaces `Event_Copy`); verified by the resource key tests

## 2. Docs

- [x] 2.1 Feature pages for opening hours, resources, options, blocked times and roles describe "Copy"
