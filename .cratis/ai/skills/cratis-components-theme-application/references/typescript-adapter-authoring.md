<!-- cratis-ai-managed: skills/cratis-components-theme-application/references/typescript-adapter-authoring.md -->
# Author a renderer adapter in TypeScript (React)

## Contents

- Manifest
- Presentation slots
- Atomic slots
- Adapter provider and setup attestations
- Package metadata
- Conformance
- Not stable

Edge case. Write an adapter only when a design system must present the Components primitives and none of the published adapters fits. An adapter restyles nine primitive controls and, optionally, a few whole interactions. It never turns `DataPage`, `DataTables`, `CommandDialog`, `CommandForm`, `Toolbar` or `Canvas` into vendor composites; for a vendor grid or editor, render the vendor component yourself and connect it to the generated Arc proxies.

Names such as `acmeUiLibrary`, `AcmeButtonSlot` and `@acme/components-adapter` are illustrative.

## Manifest

Build the manifest with `definePresentationUiLibrary` from `@cratis/components/renderer` and export it by name. It validates at runtime, returns a frozen copy and throws a `TypeError` on an invalid manifest.

```tsx
import {
    CRATIS_PRESENTATION_ABI_VERSION,
    CRATIS_PRESENTATION_PROFILE,
    cratisPresentationSlotIds,
    definePresentationUiLibrary,
    type CratisPresentationUiLibrary,
} from '@cratis/components/renderer';

export const acmeUiLibrary: CratisPresentationUiLibrary = definePresentationUiLibrary({
    id: 'acme',
    displayName: 'Acme renderer',
    abi: CRATIS_PRESENTATION_ABI_VERSION,
    level: 'primitive',
    profile: CRATIS_PRESENTATION_PROFILE,
    profileSlots: cratisPresentationSlotIds,
    capabilities: ['slot.render', 'parts.passthrough', 'ssr.staticRender'],
    slots: {
        'common.button': { mode: 'presentation', fidelity: 'native', render: AcmeButtonSlot },
        // …the other eight presentation slots; all nine are required
    },
});
```

| Field | Value |
| --- | --- |
| `id`, `displayName` | Adapter identity; `id` appears in diagnostics. |
| `abi`, `level`, `profile`, `profileSlots` | Always the four constants shown above. |
| `capabilities` | `slot.render`, `parts.passthrough` and `ssr.staticRender` are required. `rtl`, `forcedColors` and `motion.reduced` are optional claims; add one only with evidence. No duplicates. |
| `slots` | All nine presentation slots, each `{ mode: 'presentation', fidelity: 'native' \| 'emulated', render }`. |
| `atomicSlots` | Optional; see Atomic slots. |
| `Provider` | Optional; see Adapter provider and setup attestations. |

Use `fidelity: 'native'` when the vendor's own control renders the slot and `'emulated'` when the adapter composes it from tokens or other parts.

## Presentation slots

Each `render` is a React component that accepts the exact public props of the Components control. Components keeps behavior, state and values; the adapter supplies the presentation.

| Slot | Props type | Import from | Ref to forward |
| --- | --- | --- | --- |
| `common.button` | `ButtonProps` | `@cratis/components/Common` | `HTMLButtonElement` |
| `common.iconButton` | `IconButtonProps` | `@cratis/components/Common` | `HTMLButtonElement` |
| `common.textInput` | `TextInputProps` | `@cratis/components/Common` | `HTMLInputElement` |
| `common.textArea` | `TextAreaProps` | `@cratis/components/Common` | `HTMLTextAreaElement` |
| `common.checkbox` | `CheckboxProps` | `@cratis/components/Common` | `HTMLInputElement` |
| `common.radio` | `RadioProps` | `@cratis/components/Common` | `HTMLInputElement` |
| `common.switch` | `SwitchProps` | `@cratis/components/Common` | `HTMLInputElement` |
| `common.progress` | `ProgressBarProps` | `@cratis/components/Display` | None |
| `common.surface` | `SurfaceProps` | `@cratis/components/Common` | `HTMLElement` |

Every slot implementation must:

- Keep the typed parts: put `data-cratis-part` on each documented part and spread the matching `pt` entry there, merging `className`. `ProgressBar` has no `pt`; it exposes `root`, `indicator` and `label` through `data-cratis-part` and a root `className`.
- Keep state observable through props, native attributes and the documented `data-*` attributes, never only through a vendor class.
- Forward the ref to the native element in the table (the `<button>`, `<input>`, `<textarea>` or surface root); `common.progress` receives no ref. Keep button `type`, form participation, `name`, `value`, disabled and read-only behavior.
- Emit semantic values: a text input calls `onChange` with the next string, not a vendor event. Do not cast an incompatible vendor callback.
- Have one behavior owner: no second interactive root inside the first, and one user action produces one value change.
- Render deterministic static markup on the server, without browser globals.

Wrappers and part order may differ from the built-in renderer. The `CommandForm` fields `InputTextField` (its `text`, `email`, `password`, `search`, `tel` and `url` types), `TextAreaField`, `CheckboxField`, `ToggleSwitchField`, `RadioGroupField` and `RadioButtonField` render through these slots, as do the predefined dialog footer buttons (the confirming button arrives as `variant='solid'`, dismissing buttons as `variant='outline'`; while busy the confirming button is `aria-disabled` and `aria-busy`, not `disabled`).

## Atomic slots

An atomic slot hands the adapter the whole interaction for one control: keyboard, focus and callbacks. Each entry is optional and is `{ mode: 'atomic', fidelity: 'native' | 'emulated', render }`. An omitted slot keeps the built-in implementation. `cratisAtomicSlotIds` lists the allowed ids; any other id is rejected.

| Slot | Props type | Adapter must |
| --- | --- | --- |
| `datatables.paginator` | `TablePaginatorProps` (`@cratis/components/DataTables`) | Treat `page` as zero-based and call `onPageChange` with the zero-based target; keep the `TablePaginatorParts`. No ref. |
| `common.numberInput` | `NumericInputProps` (`@cratis/components/Common`) | Forward the ref to the native number input; call `onChange(value, details)` with `undefined` for an empty or unparsable entry. `NumberField` renders through it. |
| `common.tooltip` | `TooltipProps` (`@cratis/components/Common`) | Open on hover and keyboard focus, close on blur and Escape; render the child unchanged when `content` is empty or `disabled`; describe the trigger with `aria-describedby` only; mark the popup `data-cratis-part='popup'` with `data-open` while open. |
| `dialogs.dialog` | `CratisDialogSlotProps` (`@cratis/components/Dialogs`) | Own the modal shell; see below. |
| `dropdown.select` | `DropdownProps<unknown>` (`@cratis/components/Dropdown`) | Own the complete select interaction with one keyboard and focus owner; keep the `DropdownParts`; call `onChange` once per user selection with the selected value (the array when `multiple`) and details carrying `source: 'user'` and the native event. Mount the popover in the overlay container (see Overlay container). No ref. |
| `display.datePicker` | `DatePickerInputProps` (`@cratis/components/Common`) | Own the segmented input and the calendar popover with one keyboard and focus owner; keep the `DatePickerInputPassThrough` parts; the public value is a `Date` or `null`, so a vendor date type stays inside the adapter; call `onChange` once per user selection with details carrying `source: 'user'` and the native event; honor `minDate`, `maxDate`, `disabled`, `readOnly` and `invalid`. Mount the popover in the overlay container. No ref. |

**Dialog slot.** The props are `DialogProps` plus `host` (`CratisDialogHost`). The adapter owns the focus trap, Escape, outside press, scroll lock and focus restoration. Components keeps the dialog stack, the result flow, the footer, busy and validity state, initial focus and the live region.

- Render the `root`, `header`, `title`, `subtitle` and `close` parts. Put `data-cratis-dialog-id={host.id}` on the root. Stack a z-index based modal with `host.zIndex`; a native modal `<dialog>` in the browser top layer can ignore it.
- Render `host.content`, `host.headerActions`, `host.footer` and `host.liveRegion` as given; they already carry their own parts.
- Attach `host.titleRef` to the title heading, give the heading an id, and set `aria-labelledby` on the root to that id.
- Render the subtitle only when `host.hasSubtitle`, with `id={host.subtitleId}`, and then set `aria-describedby={host.subtitleId}` on the root; omit the attribute otherwise.
- Render the close button only when `host.dismissal.closeButton` is true, with `host.closeAriaLabel` and `host.closeIcon`.
- Call `host.dismiss(source)` for every user dismissal, with `'escape'`, `'outside'` or `'closeButton'`. Components ignores it while the dialog is hidden or busy, or when `host.dismissal` blocks that source. An outside press counts only when it starts and ends outside the dialog.
- Pass an element inside the shell to `host.registerOverlayContainer`, so descendant dropdowns, date pickers and tooltips portal into the dialog.

## Adapter provider and setup attestations

`Provider` is an optional component Components mounts around the adapted tree. It receives `CratisPresentationUiLibraryProviderProps`: `children` and `setup`, the `rendererSetup` object the application passed to `CratisComponentsProvider`.

Use `setup` only for non-secret boolean attestations, such as "the application configured the vendor license". Declare each key by augmenting `CratisRendererSetupExtensions`:

```ts
declare module '@cratis/components/renderer' {
    interface CratisRendererSetupExtensions {
        'acme.license-configured': boolean;
    }
}
```

Credentials, license keys, themes and caches stay in a vendor provider the application mounts outside `CratisComponentsProvider`. Never put them in the manifest, `setup` or package metadata.

## Package metadata

Declare the adapter under the `cratis` key of its `package.json`, and export `./package.json`. The object is validated by the JSON Schema at `@cratis/components/schemas/ui-adapter.schema.json`; unknown properties are rejected, and every property below is required.

```json
{
    "cratis": {
        "kind": "ui-adapter",
        "id": "acme",
        "displayName": "Acme renderer",
        "abi": "^<CRATIS_PRESENTATION_ABI_VERSION>",
        "level": "primitive",
        "profile": "<CRATIS_PRESENTATION_PROFILE>",
        "category": "acme",
        "entry": "./dist/index.js",
        "export": "acmeUiLibrary",
        "slots": ["common.button", "…the other eight", "datatables.paginator"],
        "modes": { "common.button": "presentation", "datatables.paginator": "atomic" },
        "capabilities": ["slot.render", "parts.passthrough", "ssr.staticRender"],
        "ssr": "safe",
        "a11y": { "axeProfile": "wcag22aa", "evidence": "./CONFORMANCE.md" },
        "license": { "spdx": "MIT", "requiresKey": false },
        "upstream": { "@acme/design-system": "<bounded range>" }
    }
}
```

- The angle-bracket values are placeholders; JSON cannot import constants. `abi` is a caret followed by the value of `CRATIS_PRESENTATION_ABI_VERSION`, and `profile` is the exact value of `CRATIS_PRESENTATION_PROFILE`. Read both from the installed `@cratis/components/renderer` instead of copying them from an example; conformance fails when `id`, `displayName`, `abi`, `level`, `profile`, `slots`, `modes` or `capabilities` differ from the runtime manifest.
- `slots` and `modes` list every implemented slot, presentation and atomic, and must agree with the runtime manifest.
- `ssr`: `safe`, `client-only` or `hydration-risk`. `a11y.axeProfile`: `wcag21a`, `wcag21aa`, `wcag22a` or `wcag22aa`.
- `license.requiresKey: true` also requires `keyEnv` (an upper-case environment variable name); `url` is optional.
- `upstream` maps each vendor package to a bounded range: an exact version, a caret or tilde range, or a `>=lower <upper` pair.
- Declare `@cratis/components`, React, ReactDOM and the vendor packages as peer dependencies.

## Conformance

Prove the adapter with `@cratis/components.conformance`, a development dependency of the adapter project only. It needs a DOM test environment.

```tsx
// @vitest-environment jsdom
import { expect, it } from 'vitest';
import { ConformanceStatus, runConformance } from '@cratis/components.conformance';
import { acmeUiLibrary } from '@acme/components-adapter';
import packageJson from '@acme/components-adapter/package.json' with { type: 'json' };

it('conforms to its declared renderer profile', async () => {
    const report = await runConformance(acmeUiLibrary, { metadata: packageJson.cratis, document });
    const failures = report.checks.filter(check => check.status === ConformanceStatus.Failed);

    expect(failures.map(check => `${check.id}: ${check.message}`)).toEqual([]);
    expect(report.passed).toBe(true);
});
```

| Option | Purpose |
| --- | --- |
| `metadata` | The package's `cratis` metadata; it must agree with the runtime manifest. |
| `document` | DOM document for runtime checks. Defaults to `globalThis.document`; without one the run fails. |
| `axe` | Accessibility checks; on by default. |
| `wrapper` | Component receiving `children`; mount the application-owned vendor provider (theme, cache, license) here. |
| `skips` | `{ checkId, slotId?, missingCapability? }[]`. Accepted only when the declared fidelity or a missing capability justifies it; never use a skip to hide a failure. |

The `ConformanceReport` has `adapterId`, `abi`, `passed`, `summary` (passed, failed and skipped counts), `checks` and `limitations`. Each check has `id`, `family` (`ConformanceFamily`), `status` (`ConformanceStatus`: `Passed`, `Failed`, `Skipped`), `message`, and optional `slotId`, `evidence` and `skipBasis`. Each implemented atomic slot runs its own profile.

A passing report covers the declared slots in the tested environment. It does not certify every browser, theme or assistive technology, and it does not cover a vendor workflow the application composes itself.

## Not stable

Every export of `@cratis/components/renderer` whose name starts with `unstable_` can change without notice: the open manifest (`unstable_defineUiLibrary`, `unstable_composeUiLibraries`), `unstable_RendererScope`, the overlay hooks and the diagnostics classes. Avoid them in an adapter, with one exception no stable API covers yet: the overlay hooks, which every atomic slot that opens a popup needs.

### Overlay container

Applies to the tooltip, select and date picker slots.

- Read the container with `unstable_useOverlayEnvironment().getContainer()` and mount the popup or popover there, never in `document.body`. Inside a dialog the container is the dialog's own, so a nested overlay stays above the dialog and stays interactive. Defer mounting while it returns `null`.
- A tooltip also reads `unstable_useOverlayHost()` (`id`, `open`, `tooltipZIndex`). `open` turns false when the host starts closing, while its children can still be mounted. Set the popup `z-index` from `tooltipZIndex`.
- Close a tooltip immediately, with no exit transition, when the host closes, unmounts or changes `id`, and when the overlay container or the library's theme changes. Keep an exit transition only while host, container and theme are unchanged. Otherwise a stale tooltip outlives its dialog.
