<!-- cratis-ai-managed: skills/cratis-components-choose-control/references/typescript-markdowneditor.md -->
# MarkdownEditor in TypeScript

Import from `@cratis/components/MarkdownEditor`. `MarkdownEditor` takes only its listed props and no ref.

- `value: string` and `onChange: (value: string) => void` are required; `onBlur?: () => void`.
- `height?: number | string` (pixels or a CSS length); `initialMode?: MarkdownEditorMode` (`Write`, `Preview`; `Preview` applies only with `renderPreview`); `autoFocus`, `disabled`, `readOnly`, `invalid` are booleans; `placeholder?`, `id?` (lands on the writing area, so `<label htmlFor>` works), `className?`, and `aria-label`, `aria-labelledby`, `aria-describedby` strings.
- `formats?: readonly (readonly MarkdownFormat[])[] | false`: toolbar groups; `false` hides the toolbar. `MarkdownFormat` has `Bold`, `Italic`, `Strikethrough`, `Heading`, `Quote`, `Code`, `CodeBlock`, `Link`, `BulletList`, `NumberedList`, `TaskList`. Start from `defaultMarkdownFormats` to add or drop a group.
- `renderPreview?: (markdown: string) => ReactNode`: your renderer, never called with empty markdown; supplying it enables the preview toggle.
- `completions?: readonly MarkdownCompletion[]`: each has `trigger: string | RegExp`, `suggest(query, { signal })` returning `MarkdownSuggestion[]` or a promise of them, and optional `allowSpaces`, `minimumQueryLength`, `debounce` (milliseconds), `label`, `renderSuggestion`. Pass `signal` to your fetch so superseded searches cancel.
- `MarkdownSuggestion`: `id`, `label` and `insertText` are required; `detail` and `annotation` are optional. Only `insertText` enters the markdown.
- `uploadFile?: (file: File) => Promise<string>` resolves to the markdown that replaces the upload placeholder; `onUploadFailed?: (file: File, error: unknown) => void` runs after a rejected upload's placeholder is removed.
- `pt?: MarkdownEditorParts`, each key taking that element's attributes plus `data-*` (`MarkdownEditorPartAttributes`; `textarea` omits `value`, `defaultValue` and `onChange`): `root` (the bordered box), `toolbar`, `format` (every format button), `toggle` (the preview toggle), `textarea` (the writing area), `preview`, `status` (upload progress), `suggestions` (the list), `suggestion` (each entry).
- `labels?: MarkdownEditorLabels` overrides any of these; `defaultMarkdownEditorLabels` holds the defaults.
  - Strings: `editor` (the writing area's name when none is given), `toolbar`, one per format (`bold`, `italic`, `strikethrough`, `heading`, `quote`, `code`, `codeBlock`, `link`, `bulletList`, `numberedList`, `taskList`), `showPreview`, `showMarkdown`, `emptyPreview`, `suggestions`.
  - Function: `uploading(fileNames)`.
- `applyMarkdownFormat(value, selectionStart, selectionEnd, format)` returns a `MarkdownTextEdit` (`{ value, selectionStart, selectionEnd }`) when you add your own formatting action.
