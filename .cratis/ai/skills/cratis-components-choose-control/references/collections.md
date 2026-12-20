<!-- cratis-ai-managed: skills/cratis-components-choose-control/references/collections.md -->
# Choosing and removing collection items

## Remote ComboBox search

Treat the selection and the typed text as two pieces of state: `value` is the selected option key or `null`; `inputValue` is the search draft. For a server-side search:

1. Own the draft with `inputValue` and `onInputChange`, and set `filter` to `none` so the control shows exactly the options you supply.
2. Debounce the draft (a few hundred milliseconds) before starting a search, so typing does not send a request per keystroke. Set `loading` while a search runs and replace `options` with its result.
3. Publish a result only if its request still matches the current draft; cancel or ignore the previous request, so a slow earlier response never overwrites a newer one.
4. On failure, set `failure` to display content (text, not an error object) for the current request only. While `loading` is on or `failure` is set, the list shows that message instead of options, so clear `failure` (unset, not empty) when the next search starts. Keep `emptyMessage` for a genuine empty result, not a denied or failed load.
5. Opening the list explicitly (its button, ArrowDown, or focus with `openOnFocus`) shows every option you currently supply, not only matches of the text; typing narrows again. Choosing an option sets the draft to its label.
6. For "add new", set `action`. Its handler receives the draft text, selects nothing and is not awaited: track busy state and failures yourself, create the item, add it to `options`, then set `value` to its key.

Done when typing narrows the list from the server, a stale response never replaces a newer one, and the stored value is the chosen key.

## Tag lists

`TagGroup` emits the whole next list on every add or remove. Enter, a `separators` character (`,` unless set) or leaving the entry field commits the draft; Backspace in an empty entry removes the last tag. It trims entries, ignores empty ones, and refuses duplicates unless `allowDuplicates` is set; that setting governs additions only, so duplicates already in `value` still render and can be removed one by one. Removing one of several equal tags removes that occurrence only. Pasting text that contains a separator adds each piece.

`editable` off hides the entry field but still allows removal. Use `disabled` when the user may change neither, or show the values with `Tag` or `Chip` from Display when the list is display-only. Domain validation and persistence stay in the application; a tag list posts nothing to a surrounding form.

## A value or a panel

| | `ToggleGroup` | `Tabs` |
|---|---|---|
| The choice is | a value: a period, a mode, a filter | a panel of content to show |
| Arrow keys | move focus; Space or Enter selects | change the selected tab; its panel follows |
| Empty selection | never; hold a value, not an empty one | never; hold a tab id |
| Belongs in a form | as owned state (it posts nothing) | no |

If the choice changes a view rendered elsewhere, it is a value: use `ToggleGroup`. Neither callback navigates; update the owning state explicitly.
