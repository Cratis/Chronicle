<!-- cratis-ai-managed: skills/cratis-screenplay-onboard-workspace/references/typescript.md -->
# A Screenplay editor in a web application

Use `@cratis/screenplay-language` when a web page must host a Monaco editor for `.play` text. It gives highlighting, completions, hover and diagnostics in the browser, with no .NET process. For editing on a developer machine, install the VS Code extension instead (see the skill's catalog).

## Contents

- Register the language
- What the editor checks
- Highlight a construct of your own (edge case)
- Read a model from TypeScript tooling

## Register the language

```typescript
import * as monaco from 'monaco-editor';
import { languageId, register, screenplayDarkThemeName } from '@cratis/screenplay-language';

register(monaco);

monaco.editor.create(element, {
    language: languageId,
    theme: screenplayDarkThemeName,
});
```

- `register(monaco)` is the single entry point: it registers the `screenplay` language for `.play`, the tokenizer, the completion, hover and quick-fix providers, the diagnostics watcher and both themes. Calling it again for the same Monaco instance does nothing.
- `monaco-editor` is a peer dependency; the package never bundles it.
- Themes: `screenplayDarkThemeName` and `screenplayLightThemeName`.

## What the editor checks

Editor diagnostics carry the compiler's `PLAY` codes, so a squiggle and a CLI diagnostic for the same condition agree. They cover a subset of the compiler's checks, listed in Screenplay's editor diagnostics reference; semantic binding and executable readiness stay with the C# compiler. **A clean editor is not a valid model.** Run the `screenplay` gate before treating the text as accepted.

Quick fixes include `PLAY0479` (replace the retired `?` suffix with `optional`, once or for the whole document), `PLAY0471` (remove a redundant event `id` line) and `PLAY1229` (remove either the `choose` or the `parameter` line for an input both chosen and bound).

**Insert suggested read-only agents block** answers no diagnostic: invoke Quick Fix on the first line of an application-scope `.play` file (not one imported into a module or feature). It appears only when the application has eligible queries and no `agents` block. Review the inserted allowlist with `cratis-screenplay-accept-model`.

## Highlight a construct of your own (edge case)

```typescript
import { registerSubLanguage } from '@cratis/screenplay-language';

registerSubLanguage('workflow', {
    tokens: [[/\b(?:start|step|end)\b/, 'keyword']],
    completions: [{ label: 'step', insertText: 'step ${1:Name}', documentation: 'A workflow step.' }],
    hovers: { step: 'A step executed in sequence.' },
});
```

- `tokens` are Monarch rules applied inside the construct's indented body; strings, numbers, comments and context variables are inherited.
- `completions` are offered inside the construct (`insertText` takes Monaco snippet syntax); `hovers` maps a keyword to one line of documentation.
- It can be called before or after `register(monaco)`.

This is a reading aid only. It does not add the construct to the language: the compiler still reports an unknown construct keyword inside a slice as warning `PLAY0029` and skips its body, and rejects one anywhere else.

## Read a model from TypeScript tooling

`@cratis/screenplay-language` is the only Screenplay package on npm. The Screenplay documentation also describes a TypeScript compiler, `@cratis/screenplay-compiler` (`parse`, `parseFolder`, visitors), and `@cratis/screenplay-event-models` (`toEventModelDocument`). Both are private packages inside the Screenplay repository: `npm install` cannot resolve them, so never add them to an application's dependencies.

To read a model from a Node script or build step, run the `screenplay` tool and parse its output: `screenplay <root> --format json` for diagnostics, `screenplay export <root> --format esm|openapi|ui` for the model's contracts (options in [command selection](cli.md)). The TypeScript compiler parses and reports part of the validation, but it cannot bind or execute a model. The `screenplay` check is the source-validation gate either way; `screenplay export <root> --format esm` proves that the model binds, and `screenplay specs <root>` executes its specifications.
