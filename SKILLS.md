# SKILLS.md

Procedures for recurring tasks. Follow the matching skill step by step.

## Start a feature
1. Copy `specs/_template/` to `specs/NNN-feature-name/` (next free number, kebab-case name).
2. Fill in `spec.md` (what and why, acceptance criteria). Stop and get the spec approved.
3. Fill in `design.md` (how). Stop and get it approved.
4. Break the design into `tasks.md`. Stop and get it approved.

## Implement a task
1. Pick the first unchecked task in `tasks.md`.
2. Implement only that task.
3. Run `dotnet build Slotter.slnx`; fix errors and new warnings.
4. Tick the task and note anything that deviated from `design.md`.

## Evaluate a feature
1. Check every acceptance criterion in `spec.md` against the running app (`dotnet run --project Slotter`).
2. Record pass/fail per criterion and any follow-ups in `evaluation.md`.
3. Set the feature status in `spec.md` to `Done` only when every criterion passes.

## Change the database schema
1. Edit the entity in `Slotter/Data/` and the `ApplicationDbContext` if needed.
2. `dotnet ef migrations add <DescriptiveName> --project Slotter`
3. Review the generated migration, then `dotnet ef database update --project Slotter`.

## Add a page
1. Create `Slotter/Components/Pages/<Name>.razor` with a lowercase kebab-case `@page "/my-route"` and `<PageTitle>@L["MyPage_Title"]</PageTitle>`.
2. Build the UI from MudBlazor components (`MudText`, `MudPaper`, `MudGrid`, `MudButton`, …).
3. Add `@attribute [Authorize]` if it needs a signed-in user.
4. Add a `MudNavLink` in `Components/Layout/NavMenu.razor` if it should be navigable.
5. Add all new strings to `Resources/AppStrings.resx` and `Resources/AppStrings.de.resx`.

## Add or change UI text
1. Pick a key `<Area>_<Name>` (e.g. `Booking_Title`); reuse `Common_*` / `Field_*` keys where they fit.
2. Add the key to `Resources/AppStrings.resx` (English) and `Resources/AppStrings.de.resx` (German) with the same name.
3. Use it as `@L["Key"]` in Razor or `IStringLocalizer<AppStrings>` in C#; placeholders via `L["Key", arg]`.
4. Check both languages with the language switcher in the app bar.

## Record a technical decision
Append an entry to `docs/decisions.md` using the format at the top of that file. Never rewrite old entries; supersede them with a new one.
