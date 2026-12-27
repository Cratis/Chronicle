<!-- cratis-ai-managed: skills/cratis-arc-write-localized-text/references/ids-and-context.md -->
# Message IDs and translator context

## Contents

- Shape of an ID
- Keep IDs stable
- Names that must not collide
- Translator context

Feature and message names below are illustrative.

## Shape of an ID

Use `app.<feature>.<name>`:

- The second segment, the feature, selects the translation file: `app.hours.title` is translated in `locales/<tag>/hours.json`. Use letters, digits, `_` and `-`.
- Shared text that no feature owns goes under `app.common.*`.
- `overrides` is reserved. Never name a feature `overrides`: the tool refuses `app.overrides.*`.
- Name the meaning, not the wording: `app.hours.saved`, not `app.hours.hoursWereSaved`. Add segments after the feature to group related messages, for example `app.hours.list.empty`.

## Keep IDs stable

- Never reuse an ID for a different meaning. Add a new ID, and remove the old one when nothing uses it.
- Changing the English wording keeps the ID. Rerun `cratis-l10n export` afterwards so translators receive the new text.
- Keep authored server failure IDs stable once released. If an ID does not resolve, the client uses the fallback for that failure type, which may be a generic message.

## Names that must not collide

The generated accessor name comes from the ID, so the build fails for:

- two IDs that map to the same accessor, for example `app.hours.sign-in` and `app.hours.sign_in`;
- an ID that is the prefix of another, for example `app.hours.list` and `app.hours.list.empty`.

Rename one ID of each pair. Prefer segments of letters, digits and `_`: the accessor replaces every other character (except `$`) with `_`, which is what makes `sign-in` and `sign_in` collide.

## Translator context

The message files hold only IDs and strings, and `cratis-l10n export` writes only the IDs with their English strings and a content revision, so the tool has no field for a description or a comment. Carry context this way:

1. **One ID per meaning.** A word that translates differently by role gets one ID per role: `app.hours.dialog.close` (the button that closes a dialog) and `app.hours.period.close` (end a period), never one shared `Close`. The same applies to `Open`, `Post`, `Order` and `Set`.
2. **Whole sentences.** A fragment has no context at all; see [ICU MessageFormat](icu-messageformat.md).
3. **A note in the handoff.** When files go to a translation service or a translator, send a short note per ambiguous message in the service's own comment or context feature, or in the delivery message: where it appears, what the placeholders hold and the length limit if there is one.

Never add a `description`, `comment` or similar key to a message file: the tool requires every value to be a string message and refuses the file otherwise.
