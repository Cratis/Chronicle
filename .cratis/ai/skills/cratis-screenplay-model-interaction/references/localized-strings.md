<!-- cratis-ai-managed: skills/cratis-screenplay-model-interaction/references/localized-strings.md -->
# Write companion strings

For `invoicing.play`, add `invoicing.en.strings` alongside it:

```text
// Invoice labels and notifications
invoices.fields.number = "Invoice number"
notifications.invoiceRegistered = "Invoice {number} from Acme"
```

A value uses ICU MessageFormat 1 apostrophe quoting: `''` is an apostrophe, `'{'` and `'}'` are literal braces, so `'{number}'` is the text `{number}`, and an apostrophe directly before `<` or `>` is refused (write `''<`). A placeholder is a single name, or a number 0–32767 without leading zeros. Screenplay supports simple placeholders, `plural`, `selectordinal` and `select`, but not `{count, number}`. Stage-rendered validation and requirement messages take no arguments; use plain text for those. Every locale of a key uses the same placeholder names.

Use the same dotted keys and preserve `{number}` and any other placeholders in each locale's file, such as `invoicing.nb.strings`. At a screen label or title, use the unquoted reference; for example, a form field can use:

```play excerpt
field invoiceNumber label $strings.invoices.fields.number
```

Use the same reference format for validation or requirement messages. Assert the symbolic key with `then error "$strings.<dotted.key>"` in the model spec, not the translation; `then error` accepts only a quoted message (or the bare form), never an unquoted `$strings` token. When a localized rule fails, the reference evaluator returns the key itself as the rejection message and marks it as a string key (`MessageIsStringKey = true`; literal and default messages are false). It loads no `.strings` file, chooses no locale and applies no fallback; translating the key at the active locale is the consuming application's job. Binding checks only the key's syntax (PLAY0357), not that any locale defines it, so check yourself that every key exists in the default locale and in each other locale you ship. Verify the host's selected locale and fallback separately; the rendered fallback chain is below. Supply every modeled key in the default locale.

## Declare the default locale

The model owns its default locale, the language a user meets before choosing one. Declare it once at the application root with an unquoted, well-formed BCP 47 tag (no body); the declaration is optional, and a model without it compiles and renders as before:

```play excerpt
default locale nb
```

- One companion file must carry the declared tag: `default locale nb` beside only `invoicing.en.strings` is `PLAY1174`; add `invoicing.nb.strings`. An exact spelling match wins; otherwise the first case-insensitive match in ordinal order.
- `PLAY1173`: the declaration is repeated (also across files of a folder), quoted, missing its tag, malformed or has an indented body. Inside a module or feature body it gets the normal body diagnostic instead.
- `PLAY1175`: a host supplied a different default. The declaration decides, so omit the host default or make it match. The compiler reads no `.strings` files, so `PLAY1174` and `PLAY1175` come from the host-side check (`ModelDefaultLocale.Resolve` in `Cratis.Screenplay.Strings`) and a rendering host such as Stage, not from compiling source text alone.
- English stays the source catalog whatever the default is: still supply the `en` file.
- Stage-rendered applications look a message up as the requested tag, its parents, the default locale, its parents, then the built-in `en`; a tag already tried is skipped. With `default locale nb`, a visitor asking for `sv-SE` reads `sv-SE`, `sv`, `nb`, then `en`.

## Check catalogs across locales

Companion catalogs are checked as a family: `.<locale>.strings` files in the same directory with the same base name (`mail/invoicing.en.strings` and `mail/invoicing.nb.strings`, not `screens/invoicing.en.strings`). The check is the .NET host API `StringsCatalogValidator.Validate` in `Cratis.Screenplay.Strings`; it takes path and content pairs, so it also works on unsaved content. `screenplay`, `cratis screenplay validate`, the MCP server and editors do not run it, so a clean `.play` compile says nothing about the catalogs. Run it from a .NET host, or apply the same four checks by hand. Fix what it reports; do not suppress it, drop the key from one locale to silence it or loosen a placeholder to match.

| Code | Severity | Meaning | Fix |
| --- | --- | --- | --- |
| `PLAY1187` | Warning | A key is missing from one locale of the family. The `definedIn` argument names the first locale that has it. | Add the key to that locale with a translation. A warning because a host may fall back to another locale, not because the gap is acceptable. |
| `PLAY1188` | Error | A value uses different placeholder names from its reference value (`missing`, `extra` list the differences). The reference is the `en` catalog when it has a valid value for the key, otherwise the first locale in ordinal order that has one. | Make the translation use exactly the reference's placeholder names; correct the reference first if it is the wrong one. |
| `PLAY1189` | Error | A value has invalid message syntax. `offset` is the zero-based UTF-16 position and `reason` says what is wrong. | Fix the value at that offset: apostrophe quoting, braces, and `plural`, `selectordinal` or `select` arguments. |
| `PLAY1190` | Error | A line is not an assignment, a full-line `//` comment or blank. | Rewrite it as `key = "value"` or remove it. |

A duplicate key gets no diagnostic; the first occurrence is the one compared. A catalog without a locale segment is checked on its own.
