<!-- cratis-ai-managed: skills/cratis-components-choose-control/references/markdown-and-icon-fields.md -->
# Markdown and icon fields

Language-neutral props and behavior of `MarkdownEditor` and `IconPicker`. Typed signatures are in the language reference.

## Markdown field (MarkdownEditor)

- **MarkdownEditor** — controlled markdown with a formatting toolbar. `value`, `onChange` (text), `onBlur`, `placeholder`, `height` (320 px when the container leaves height to content), `initialMode` (`MarkdownEditorMode.Write` or `Preview`), `autoFocus`, `disabled`, `readOnly`, `invalid`, `formats` (groups of `MarkdownFormat`, or `false` for no toolbar), `renderPreview` (your markdown renderer; the preview toggle appears only with it), `completions`, `uploadFile` (resolves a file to the markdown to insert), `onUploadFailed` (file and error), `labels` (every rendered or announced text), `id`, `aria-*`, `className`, `pt` (box, toolbar, buttons, writing area, preview, upload status, suggestions).
- **MarkdownFormat** — eleven formats, `Bold` to `TaskList` (see your language reference); each toggles, except `Link`, which only inserts a link. Control/Command+B, +I and +K apply bold, italic and link.
- **MarkdownCompletion** — `trigger` (a string after whitespace or at line start, or a pattern ending at the caret whose `query` group, first group or whole match is the query), `allowSpaces`, `minimumQueryLength` (0), `debounce` (150 ms), `suggest` (query and cancellation `signal` → suggestions with `id`, `insertText`, `label`, `detail`, `annotation`, now or later; stale or rejected answers are dropped, empty closes the list), `label`, `renderSuggestion`. Choosing inserts `insertText`.
- **Helpers** — default formats and labels, applying a format to text: see your language reference.

## Icon field (IconPicker)

- **IconPicker** — searchable popout over an application-supplied catalog. `value` (`library`, `key`, optional `variant`; `null` when empty), `onChange` (a chosen icon only, never a clear), `catalog`, `allowed` (list of values or a predicate over entries; others stay visible but unselectable), `readOnly`, `disabled`, `invalid`, `validationMessage` (implies invalid unless `invalid` is set), `placement` (`bottom start` default; `bottom`, `top`, `start` and `end` variants), `compactGroupSize` (12 per category before "Show all"), `labels`, `id` (the trigger), `aria-*` (the selected icon's name is appended), `className`, `pt`.
- **IconPickerCatalog** — `libraries` (`id`, `name`, `version`, `attribution`), `icons` (identity plus `name`, `categories`, `tags`, `aliases`, `deprecated`, `renderPreview`), `status` `ready` (default), `loading` or `error`, `error` message. A new `icons` list rebuilds the search index; a selection absent from a ready catalog shows as missing.
- **Helpers** — comparing, persisting and formatting values; checking allowed catalog entries: see your language reference.
