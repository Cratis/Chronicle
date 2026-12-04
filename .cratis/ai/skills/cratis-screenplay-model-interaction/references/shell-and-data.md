<!-- cratis-ai-managed: skills/cratis-screenplay-model-interaction/references/shell-and-data.md -->
# Explain a screen in its actual shell

A template with typed slots declares shared structure. Supply data and actions on the implementing screen, respecting slot cardinality. A performer-backed query declares an interface, not a second portable implementation. Preserve its inputs, result cardinality and policy; verify the provider’s parameters rather than inferring them from the screen.

1. Identify the active UI profile and its root template. The layout owns shell outlets; a module's navigation contributes to them. A navigation item chooses a route; a toolbar button opening a State Change task does not declare a second command or change the primary routed screen. Keep the application identity distinct from a localized navigation title, field label or action verb.
2. Resolve the component in the active package chain before creating a replacement. Later libraries can shadow earlier ones; a qualified component name selects that package, while `core` provides the fallback. Check which package supplies the stable component identifier and whether the target platform realizes it. If the visual result differs, check the profile's theme override before changing a shared design-system token. A text key refers to localized content, not to a style value.
3. For a reusable free screen, describe the data shape it needs. A slice adopts it with `uses screen` and supplies its query. When two lists have the same shape, alias each need and provide it separately, for example open invoices and overdue invoices. Check cardinality, fields, types and arguments. An unadopted screen is design-only. It neither executes a query nor proves a route exists. An adopted screen with an unmet need can warn at source and fail executable screen admission.
4. Follow an actual submission. For Add author, opening the form prepares a draft; submit sends the intended registration command once. Bind the new author's inputs, not the table's selected author ID. If success navigates away, verify refusal stays on the form instead. A form layout describes fields, not how draft filter values become query arguments. Verify submit commits the expected arguments to the real query and that a later update reaches an observable screen without a second submit. A one-shot snapshot can be correct while the live subscription is missing. Passing a UI export or binding an admitted screen is not proof every gesture or layout works on the target.

A collection filter narrows matching rows; it is not tenant isolation. `by` and supplied filters combine, while an omitted optional filter does not narrow. Passing `null` is not omitting a filter. A policy admits the caller and can see a query's `by` key, not its caller-supplied equality filters. Check cross-tenant denial on the backend rather than relying on a hidden filter or disabled control.

## Design a screen in a scratch session

When a Scene Design canvas is available, read its active catalogue and current screen revision first. Use only listed templates, slots, components, variants and tokens; bind only available query and command shapes. For an existing screen prefer a checked operation. After any operation, verify the applied result in the session before reporting a change; for a screen edit check the new revision. Variations and tweaks are suggestions until chosen, not applied screen revisions.

On refusal, say what was refused and choose the nearest catalogue alternative that fits the intent. Retry only that valid operation against the current revision. Don't simulate free styling or off-system values through labels, markup or another property. If the catalogue lacks what the user needs, propose it to the design-system draft; the current screen keeps its approved design until the draft is reviewed and activated.

For text that varies by locale, use [companion strings](localized-strings.md).

## Gate a module preview

Leave the [acceptance walkthrough](../../cratis-screenplay-accept-model/SKILL.md) ungated. If the entire Library module is a preview, declare this audience at the model root:

```play
audience LibraryPreview
  description "Callers with the Library preview"
```

Add the shared gate under the existing `module Library`, alongside `form AddAuthorForm`:

```play
module Library
  available for LibraryPreview
```

The form inherits the module gate, not a screen gate. Gating only `AddAuthor` and `RegisterAuthor` leaves the form able to invoke an unavailable command (`PLAY1139`). The module gate also covers the Authors screen, `AllAuthors`, and other screens, commands and queries in Library; it does not stop events or projections.

Hide gated screens and actions when the gate is closed or unresolved. Keep any existing command permission check; availability doesn't grant permission. Model specifications assume availability. On the target, check that a caller outside the audience cannot open Add, run the command or read the list, and that a caller inside the audience without permission is still denied.
