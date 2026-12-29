---
name: cratis-arc-write-localized-text
description: Use when writing or reviewing the wording of localized text in an Arc application - choosing a message ID, turning a concatenated sentence into one plural or select message, giving a translator the context of an ambiguous label, wording an accessible name or a live announcement, or deciding what stays English for a model. Not for configuring languages, catalogs, packs or the switcher (use cratis-arc-localize-application), Components labels and provider (use cratis-components-theme-application) or Screenplay `.strings` files (use cratis-screenplay-model-interaction).
---
<!-- cratis-ai-managed: skills/cratis-arc-write-localized-text/SKILL.md -->

# Write localized text

Every user-facing sentence is one message: a flat ID mapped to one ICU MessageFormat 1 string. Translators receive whole sentences, never fragments.

## Write a message

1. **Name it.** Use `app.<feature>.<name>`, one ID per meaning. See [IDs and translator context](references/ids-and-context.md).
2. **Write the whole sentence** with named placeholders. Never join a sentence from pieces or append a suffix to a message. See [ICU MessageFormat](references/icu-messageformat.md).
3. **Use `plural` for counts and `select` for a known set of values.** Always write the `other` branch.
4. **Give the translator the context** an ambiguous word needs: a distinct ID per meaning, and a note in the handoff.
5. **Check the accessible name.** An `aria-label`, a title and a live announcement are messages too. See [accessible text](references/accessible-text.md).
6. **Run `cratis-l10n check`.** Done when it exits `0` without a warning about the messages you wrote.

## Where the text comes from

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp); only the languages the project uses are installed.

- **Frontend:** in the browser, use `m.<feature>.<name>(values)` for fixed IDs and `t(id, values)` for runtime IDs. On the server, use the request’s own `t` for every ID: generated accessors read a shared locale. See `cratis-arc-localize-application`.
- **Refusals the server words:** send a message ID and arguments, and let the client render them. For a C# backend read `references/csharp.md` (Default: send an ID, render on the client).
- **Model-facing text** (tool names and descriptions, prompts, schemas) stays English and outside the catalogs. See [model-facing text](references/model-facing-text.md).

Norwegian Bokmål tags and the English model-facing text are set by the `localized-text` rule; the reserved `overrides` feature name is in [IDs and translator context](references/ids-and-context.md).

## Avoid

- Building a sentence with `+`, a template literal or a pluralizing suffix such as `` `${n} hour${n === 1 ? '' : 's'}` ``.
- Reusing one ID for two meanings, or changing an ID's meaning in place.
- Markup inside a message: tags are ignored and print as text.
- Branching on message text; branch on a stable `reason`, `reasonDetail` or `errorCode`.
- Personal data or secrets in a message argument.
