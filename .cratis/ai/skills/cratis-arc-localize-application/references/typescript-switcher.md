<!-- cratis-ai-managed: skills/cratis-arc-localize-application/references/typescript-switcher.md -->
# Language switcher and switch verification

## Contents

- Add the switcher
- Accessibility
- Verify a switch on an open route
- Avoid

Language tags and labels below are illustrative.

## Add the switcher

Under `<Arc locale>`, `LanguageSelector` from `@cratis/components/Localization` needs no props. It lists Arc's supported languages by their own names (for example `English`, `norsk bokmål`), with no flags, and asks Arc to switch without a reload. It renders nothing when it has no options, for example when `<Arc>` has no locale and you pass no props.

```tsx
<Arc locale={locale}>
    <ArcComponentsProvider catalogRegistry={components} toaster>
        <LanguageSelector />
        <App />
    </ArcComponentsProvider>
</Arc>
```

- `variant="segmented"` renders a native radio group instead of a native `select`.
- `labels={{ fr: 'Français' }}` replaces one language's displayed name.
- For application-owned state, pass `value`, `options` and `onChange` (the mounted `CratisComponentsProvider` then needs `value.locale` from the same state).
- For a custom control, read `useLanguage()` (`language`, `options`, `setLanguage`) and keep the accessibility rules below. Without Arc, `LanguageProvider` is the controlled source.
- Outside React call `await locale.setLanguage(tag)`. It returns `false` when the tag is unsupported, its catalog fails to load or a newer request supersedes it; `setLocale(tag)` is fire-and-forget.

## Accessibility

- The control has an accessible name. The default comes from the Components `languageSelector.label` message, so it follows the UI language. For a custom name, set `label` or `pt.root['aria-label']`, or link visible label text with `pt.root['aria-labelledby']`. Only the native select can use a visible `<label>` associated with `pt.root.id` through `for`; that association does not name the segmented radiogroup. Keep the name in the catalog, not a literal in code.
- Each option carries its own `lang` and `dir`, so a screen reader pronounces a language name correctly; keep that on a custom control.
- The native `select` announces its own change, so no live region is needed; do not add one.
- Keyboard: the `select` works with the platform keys. `segmented` moves between languages with the arrow keys and keeps focus on the control after a switch.
- A switch must not move focus away or reload. Do not announce it by stealing focus; the document `lang` updates with the root.
- Automated results are not certification: check keyboard-only use, a screen reader, zoom reflow and right-to-left layouts by hand. See `cratis-components-accessibility`.

## Verify a switch on an open route

Switching rereads the open route in the new language: queries refresh, live subscriptions reconnect, and local React state and input values stay. Prove that on a route with a form:

1. **Open route.** Open a route with visible texts, a Components control and a form. Switch. Done when every visible text, the paginator or other Components labels and the `<html lang>` value use the new language, and an untranslated key shows English instead of its ID.
2. **Unsaved draft.** Type into fields without submitting, then switch. Done when the values, focus order and field errors remain, the form is not submitted again and its validation is not rerun.
3. **Late refusal.** Submit a command that the server refuses, switch before or while the reply arrives, then let it arrive. Done when the refusal shows once in the new language (from its message ID or its mapped descriptor, with foreign-language text carrying its own `lang`) and the form still holds the draft. Switch back and confirm it reformats again.
4. **Streams.** With a live query open, confirm the connection re-established and data is shown in the new language where the server localizes it.
5. **Reload.** Reload. Done when the stored choice (`storageKey`) or the initial language wins, and a refusal's language matches the screen.
6. **Fallback.** Remove one translated key or the optional pack in a scratch build. Done when English appears for it without errors, then restore.

A custom `fieldContainerComponent` or `errorDisplayComponent` receives `errorLanguage`; apply it to the error text, not the surrounding controls.

## Avoid

- Reloading the page to switch.
- Remounting the root on a switch: the draft is lost.
- Rendering `result.message` or branching on message text instead of message IDs and descriptors.
- Showing the language name in the current UI language only; it must be readable by someone who cannot read the current one.
- Flags as language icons.
