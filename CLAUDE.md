# Rymora Idle

## Testing rules

- Keep tests only on rule logic: combat, formulas, economy and loot. That is where bugs hurt.
- Do not write tests for the UI or the content editor.
- Run only the tests affected by the change, never the whole suite. Select them with a filter (for example `dotnet test --filter`).
- Trim the test output so it shows only the failures.
- Existing UI/editor tests stay in place until the owner asks to remove them. This rule applies to new work.

## Context rules

- Do not explore the whole repository. The summary docs exist so you don't have to.
- Start from `rymora-land-of-heroes/docs/rules/rpg-bible.md` and `rymora-land-of-heroes/docs/architecture/*.md` (read only the files and sections the task touches) to locate the feature.
- Then open only the code files those docs point to.
