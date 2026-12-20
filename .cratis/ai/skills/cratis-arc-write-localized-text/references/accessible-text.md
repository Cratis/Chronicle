<!-- cratis-ai-managed: skills/cratis-arc-write-localized-text/references/accessible-text.md -->
# Accessible names and announcements

## Contents

- Messages with their own IDs
- Names
- Announcements
- Components text

Message IDs below are illustrative.

## Messages with their own IDs

An `aria-label`, a `title`, an alternative text, a placeholder, a tooltip and a live announcement are user-facing text. Each is a whole message with its own ID, written and translated like any other. An icon-only button has the name `app.hours.save.label`, not a reuse of the visible text of another control.

## Names

- Never build a name from a visible string plus a suffix such as `${t('app.hours.save')} button`. Write `app.hours.save.label` as one sentence the language can phrase for itself, with the placeholder it needs: `"Save hours for {person}"`.
- Mark text in another language than the UI with its own `lang` attribute.

## Announcements

A status or alert message is one message with its values, for example `"{count, plural, one {# entry saved} other {# entries saved}}"`. Never announce a message built from a count and a noun. Do not put markup in it: it prints as text.

## Components text

Accessible names and overlay text owned by Cratis Components come from the Components catalog, not from your message files. Supply them through `value.catalog` or reword one through `value.messages`; see `cratis-components-theme-application`. Checks for names, focus and announcements are in `cratis-components-accessibility`.
