# Advanced Library Filtering Plan

## Purpose

Plan a native, general-purpose rule system for Playnite library filtering. The feature belongs in Playnite's existing filtering experience and must filter the games shown in the library. It must not open a separate results window or become a separate extension.

This document describes the advanced library filtering implementation and its remaining verification work.

## Implementation status

- The SDK exposes an optional `FilterRule` tree on `FilterPresetSettings`. Existing filter settings remain available as condition values and as a legacy projection.
- Shared filtering evaluates nested `AND`, `OR`, and `NOT` rules. Rules are authoritative when present, and malformed or over-deep trees fail safely.
- Desktop and Fullscreen expose rule editing in their existing filter panels. Users can start from the current filters, add nested groups and conditions, choose group operators, negate or remove nodes, and edit a selected condition through the existing field controls.
- Rules are carried through live settings, SDK conversions, database filtering APIs, and saved presets. Filter values and rule trees are cloned during conversions so edits do not mutate saved presets.
- New editor labels use the English source strings and fall back to English in locales without translations. Desktop supplies default styles for the new controls; Fullscreen reuses its filter panel styles.
- The app and UI projects still need a successful build in an environment with .NET Framework MSBuild. The installed .NET SDK MSBuild cannot resolve the core project's COM reference.

## Goals

- Allow arbitrary combinations of `AND`, `OR`, and `NOT` conditions, including nested groups and clear precedence.
- Support all filterable game properties that Playnite currently exposes, rather than only installation and completion status.
- Support multiple conditions on the same field and across fields. For example:

  ```text
  (Installed AND Played) OR (Completed AND Installed)
  ```

  A fuller example, where each condition can contain multiple selected values:

  ```text
  ((Installed OR NOT Installed)
    AND (Played OR NOT Played OR Never played))
  OR (Completed AND Installed)
  ```

- Keep the feature in the existing Desktop and Fullscreen library filtering flows.
- Preserve existing filters, filter presets, extensions, and themes as far as possible.
- Keep current add-ons working without requiring them to update. Provide an additive SDK surface for add-ons that want to inspect or construct advanced expressions.
- Make it practical for users to try a forked build without overwriting their normal Playnite installation or library data.

## Current architecture observed

- `source/Playnite/Database/GameDatabase_Filters.cs` implements shared game-filter matching. `FilterMatcher` currently applies the legacy fields together as a conjunction, with existing per-field selection behavior.
- `source/Playnite/Settings/FilterSettings.cs` stores live application filter settings and converts them to and from the SDK's `FilterPresetSettings`.
- `source/PlayniteSDK/Models/FilterPreset.cs` defines the public SDK filter settings used by presets and database API methods.
- Desktop uses `source/Playnite.DesktopApp/Controls/Views/FilterPanel.cs` and the Desktop theme resources under `source/Playnite.DesktopApp/Themes`.
- Fullscreen has its own filter navigation and selection flow in `source/Playnite.FullscreenApp`, with its own theme resources. It uses the shared collection/filtering code.
- Both Desktop and Fullscreen expose `GetCurrentFilterSettings()` through `IMainViewAPI`.
- Presets persist SDK filter settings, so the new expression must be serializable as part of preset settings while remaining optional for old presets.

These observations should be rechecked against the chosen branch before implementation.

## Proposed expression model

Use a serializable expression tree:

- **Condition leaf:** a condition using an existing filter field and its supported selection/value representation.
- **Group node:** a list of child expressions combined using `AND` or `OR`.
- **Negation:** a `NOT` applied to a condition or any group.

An expression tree makes grouping explicit and avoids ambiguous text precedence. Empty groups, incomplete conditions, unsupported fields, and invalid deserialized data need defined behavior. The editor should prevent saving invalid expressions, and the evaluator should fail safely when loading malformed data.

The model should reuse existing field semantics where practical. For example, selecting several values in a field should retain the existing Playnite behavior for that field unless the rule editor explicitly offers another operator. `NOT` should work for any condition or group, so users can express “not installed”, “not completed”, and negated combinations without needing special cases for every field.

The exact distinction between a condition's value matching (`any selected`, `all selected`, equality, text matching, ranges, and missing values) should be documented per field. The first implementation should cover the operators supported by Playnite's current filter controls and avoid silently changing those semantics.

## Compatibility approach

### Existing presets and settings

- Treat the advanced expression as an optional additive field. An absent expression means use the existing legacy settings exactly as Playnite does today.
- Existing presets should load and behave unchanged. Saving an unchanged legacy preset should not require conversion to an expression.
- Define precedence when both legacy fields and an expression are present. Recommended rule: the expression is authoritative when set; legacy fields remain available as a compatibility projection and are not implicitly ANDed a second time. The UI must make the active mode clear.
- Preserve old settings data during load/save, including fields not yet surfaced by the advanced editor.

### Existing add-ons

- Do not remove or change existing SDK members, method signatures, or current legacy matching behavior when no advanced expression is supplied.
- Existing add-ons that inspect legacy fields cannot understand every arbitrary Boolean expression. Keep those APIs returning the same legacy shape and behavior, and document this limitation clearly.
- Add an optional SDK expression property/model and/or additive API methods so updated add-ons can read, create, and evaluate advanced expressions. Keep the new types serializable and versioned compatibly.
- The app's main library should show the results of the advanced expression regardless of whether an add-on knows about the new model.
- Review database API filtering methods as well as `IMainViewAPI`; do not accidentally drop expressions when settings are cloned, converted, copied into presets, or sent through SDK calls.

### Themes

- Integrate the editor into existing Desktop and Fullscreen filter experiences.
- Reuse existing controls, theme brushes, styles, and template conventions where possible. Add generic/default styles and localization resources for new controls.
- Preserve existing resource keys and control contracts so themes that do not know about advanced rules continue to load.
- Ensure the new editor has usable defaults when a custom theme does not style it. Do not require every theme author to update to keep basic filtering usable.
- Theme authors may choose to customize the new UI; provide stable resource keys and document them after implementation.

## UI direction

Use a nested, readable rule/group editor inside the existing filter experience:

- Add condition, add group, remove, and negate actions.
- Let each group select `AND` or `OR`.
- Let each condition choose a filter field and configure its value using the existing field-specific selection behavior where possible.
- Show nesting/precedence visually and provide a readable summary of the active expression.
- Provide clear, reset, save-as-preset, and preset-selection behavior consistent with existing controls.
- Keep the editor navigable by keyboard/controller as appropriate for each mode.
- Localize all user-facing strings.

Desktop and Fullscreen may use different presentations because their interaction patterns differ, but both must edit and evaluate the same expression model and produce the same results. Reuse shared view-model/model logic rather than duplicating filter semantics.

## Implementation phases

1. **Design and compatibility contract**
   - Confirm expression serialization, legacy-vs-expression precedence, value semantics for each field, empty/incomplete rule behavior, and SDK compatibility.
   - Inventory all current filter fields and ensure each is represented in the expression editor.

2. **Shared model and persistence**
   - Add SDK expression node types and an optional expression to preset settings.
   - Add corresponding application settings conversion, cloning, change notification, and persistence behavior.
   - Confirm old serialized settings and presets remain valid when the expression is absent.

3. **Shared evaluator**
   - Evaluate condition leaves using existing matcher logic wherever possible.
   - Evaluate nested `AND`, `OR`, and `NOT` groups with explicit Boolean semantics.
   - Ensure Desktop, Fullscreen, filtered collections, and public database methods use consistent rules.

4. **Desktop editor**
   - Add the rule editor to the existing Desktop filter panel and connect it to active settings/presets.
   - Reuse current controls and theme resources where practical; provide default styles and localization.

5. **Fullscreen editor**
   - Integrate equivalent editing into the existing Fullscreen filter navigation.
   - Support keyboard/controller navigation and keep its expression results identical to Desktop.

6. **Add-on compatibility and documentation**
   - Keep old APIs operational; add the new SDK surface without requiring old extensions to rebuild.
   - Document how updated extensions can read and create advanced expressions, and document the limitation of legacy settings projections.
   - Document new theme resource keys and fallback behavior.

7. **Verification and fork packaging**
   - Verify expression evaluation, persistence, old presets, old add-on API behavior, both UI modes, and custom-theme fallback.
   - Build a complete development distribution or installer. Do not test by copying only executable files into the user's main installation.

## Acceptance criteria

- Users can build and save nested expressions with `AND`, `OR`, and `NOT` in both Desktop and Fullscreen.
- Every currently supported library filter field can be used in an expression.
- The same expression returns the same game set in Desktop, Fullscreen, and shared database filtering paths.
- The expression `(Installed AND Played) OR (Completed AND Installed)` returns games matching either grouped branch, including games that do not satisfy the other branch.
- Negation applies to both individual conditions and nested groups with predictable precedence.
- Existing filters and presets without an expression continue to behave as before and remain usable.
- Existing add-ons continue to load and their old filter APIs retain their prior contract. Updated add-ons can access the new expression through additive SDK APIs.
- Existing themes still load and the new controls have usable default styling if a theme has no advanced-filter customization.
- Users can run the forked build in a separate development/portable location without replacing their installed Playnite files.

## Verification scenarios

Use a small test library containing games across installed/uninstalled, completed/not completed, played/not played/never played, and representative values for the other filter fields. Check:

- Simple single conditions and current legacy filters.
- `A AND B`, `A OR B`, and `NOT A`.
- Nested forms such as `(A AND B) OR (C AND NOT D)`.
- Multiple selected values within a condition and missing/empty field values.
- Adding, removing, reordering, and negating rules in the editor.
- Saving, closing, reopening, and applying advanced presets.
- Loading and applying old presets with no expression.
- Desktop/Fullscreen result parity.
- Existing extension behavior using old APIs, plus an updated extension using the new SDK expression model.
- Default themes and representative custom themes that only know existing resources.

## Development install guidance

For local fork development, build and run the complete output in a separate portable/development directory when possible. Replacing only `Playnite.DesktopApp.exe` or `Playnite.FullscreenApp.exe` is not a reliable deployment method because the build can include changed shared assemblies, SDK assemblies, and theme/resource files. If testing through an installed location, deploy the complete matching build output or installer and keep a backup of any files you replace. Avoid uninstalling the normal Playnite installation merely to test a fork. Confirm the build's data-directory settings before using a development copy with a real library.

## SDK usage

Updated add-ons can construct the same expression tree that the library filter panels use. Each condition contains an existing `FilterPresetSettings` object, so the condition inherits the current per-field matching behavior. A rule takes either a condition or child rules; groups combine their children using `AND` or `OR`, and `Negate` applies `NOT` to the complete node.

```csharp
var installed = new FilterRule
{
    Condition = new FilterPresetSettings { IsInstalled = true }
};

var favorite = new FilterRule
{
    Condition = new FilterPresetSettings { Favorite = true }
};

var settings = new FilterPresetSettings
{
    Rule = new FilterRule
    {
        Operator = FilterRuleOperator.Or,
        Children = new List<FilterRule> { installed, favorite }
    }
};

var matchingGames = database.GetFilteredGames(settings);
```

Set `Negate = true` on a condition or group to invert its result. Nest a `FilterRule` with children to define explicit precedence. Existing add-ons can continue to read the legacy fields; those fields do not describe the complete Boolean expression when `Rule` is present. `FilterPresetSettings.GetClone()` makes an independent copy of settings and rule values.

## Theme resources

Desktop themes can customize `AdvancedRuleButton`, `AdvancedRuleCheckBox`, and `AdvancedRuleComboBox` in the filter panel resource dictionary. Fullscreen themes can customize `AdvancedRuleComboBoxEx`; its buttons and checkboxes use the existing `FilterPanelButtonEx` and `FilterPanelCheckBoxEx` styles. Themes without these keys fall back to the controls' default WPF styling.

## Risks and open design points

- A full expression editor across every field is more work than adding Boolean operators to the current list of filter selections; the editor should not ship while silently omitting fields.
- Existing SDK consumers can remain compatible, but a legacy API cannot convey arbitrary Boolean expressions. Add-on authors need an explicit additive SDK contract to inspect such rules.
- Custom themes may override templates or resources. Fallback styling reduces breakage, but theme compatibility needs deliberate verification.
- Fullscreen interaction may require a different editor layout from Desktop while sharing the same model and logic.
- Expression size/depth should be bounded or validated to avoid pathological saved rules and UI/evaluation costs.
- Localization resources are required for all new labels and actions.

