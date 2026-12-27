<!-- cratis-ai-managed: skills/cratis-arc-write-localized-text/references/icu-messageformat.md -->
# ICU MessageFormat 1 in messages

## Contents

- Shape of a message
- Never concatenate
- Plural
- Select
- Other placeholder types
- Quoting and tags
- Checks

These examples target Arc browser catalogs. Portable .NET catalogs support a subset (see the C# reference in `cratis-arc-localize-application`). For Screenplay `.strings` files, see `cratis-screenplay-model-interaction`.

## Shape of a message

A message file maps flat, full IDs to ICU MessageFormat 1 strings. Placeholders have names, never positions: `"app.hours.saved": "{person} saved {count, number} hours."`.

## Never concatenate

Word order, plural forms and grammar differ between languages, so a message assembled from pieces cannot be translated.

Before (not translatable):

```tsx
const text = `${t('app.hours.total')}: ${count} ${count === 1 ? t('app.hours.hour') : t('app.hours.hours')}`;
```

After (one message with one plural):

```json
{
    "app.hours.total": "Total: {count, plural, one {# hour} other {# hours}}"
}
```

```tsx
m.hours.total({ count });
```

## Plural

`{count, plural, one {# hour} other {# hours}}`:

- `#` prints the number, formatted for the language.
- `other` is required. Write the other categories (`zero`, `one`, `two`, `few`, `many`) only when the language of the file needs them; an exact value such as `=0 {No hours}` is allowed.
- Plural rules follow the language of the catalog that holds the message. A Norwegian translation writes its own branches; it does not copy the English ones.
- Use `selectordinal` for ordinals: `{place, selectordinal, one {#st} two {#nd} few {#rd} other {#th}}`.

## Select

Use `select` to choose wording by a known set of string values, with `other` as the fallback:

```json
{
    "app.hours.owner": "{role, select, manager {Your manager approved this.} other {Someone approved this.}}"
}
```

Do not use `select` for a number (use `plural`) or to build a sentence from a free-form string.

## Other placeholder types

| Placeholder | Accessor argument type |
| --- | --- |
| `{name}` | `string \| number \| boolean` |
| `{n, number}` | `number` |
| `{when, date}` and `{when, time}` | `number` (epoch milliseconds) |
| `plural`, `selectordinal` | `number` |
| `select` | `string` |

A translation uses the same placeholder names as its English message.

## Quoting and tags

- A plain apostrophe is text: `Don't save` is valid. `''` is also an apostrophe.
- An apostrophe directly before `{` or `}` starts literal text that ends at the next single apostrophe: `'{name}'` prints `{name}`.
- Inside a plural branch, `'#'` prints a literal `#`.
- Tags are ignored, so `<b>` prints as text. Never put markup in a message; render emphasis in the component.

## Checks

`cratis-l10n check` validates ICU syntax, placeholder names and types, and coverage. A plural or select without `other` fails syntax. A generated accessor rejects an unknown, missing, extra or wrongly typed argument at compile time.
