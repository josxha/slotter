# Proposal

## Why

On an instance without `Users:Attributes`, posting the registration form failed with a server error. The spec did not state the behavior without attribute definitions.

## What Changes

- Registration and the profile page work without attribute definitions and show no attribute inputs.

## Capabilities

### New Capabilities

### Modified Capabilities
- `user-attributes`: "Attributes at registration" gets a scenario for an instance without definitions.

## Impact

- Changed: `AttributeForm.EnsureCount`, `Register.razor`, `Manage/Index.razor`.
- Tests: `NoAttributesFormTests`; shared web test helpers `SlotterWebFactory` and `FormPosts`.
