---
applyTo: "**/*.tsx, **/*ViewModel.ts, **/Components/**/*.ts"
profile: application
paths:
  - "**/*.tsx"
  - "**/*ViewModel.ts"
  - "**/Components/**/*.ts"
audience: public
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/react.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# React

- Call the backend through generated proxies, never raw `fetch`, since copied routes and types drift. Compose slices on a page only through their exported components, never their internals, so each slice stays removable. See `cratis-arc-react-bind-slice`.
- Call hooks unconditionally; gate a query with `Query.when(condition).use(args)`, since a skipped hook breaks React's hook order.
- Render unauthorized, refused and failed results apart from pending and empty, since an empty list hides a refusal. Show a neutral failure message, never exception text or stack traces, which expose internals. Let observable queries show accepted writes; a locally patched list drifts from the read model. Edge case: for a gesture that must show its result in the same frame, such as a drop or a paste, see `cratis-arc-react-bind-slice` (`references/typescript-instant-feedback.md`). A command built there with `new` instead of `use()` does not get the host's locale: before executing, call `setRequestDefaults({ locale: arc.localeStore, httpHeadersCallback: arc.httpHeadersCallback })` on it with `arc` from `useContext(ArcContext)`.
- Bind live collections with the observable query's `.use()` hook; Suspense and raw `subscribe` do not apply delta updates. Render `useSuspense()` inside a `QueryBoundary`, which supplies the fallback and catches failures.
- On sign-in, sign-out or account switch, change the credentials first, then `refresh()` the identity (`clearIdentity()` on sign-out) and call `reconnectQueries()` before caller-scoped data renders: the identity calls touch only the identity, while reconnecting drops cached results and live connections that still belong to the old caller. Reserve a full page load for identity-provider redirects or an intentional app reset. See `cratis-arc-react-bind-slice`.
- Set the UI language with the `locale` prop on `<Arc>`, never a hand-written `Accept-Language` header: the header replaces the language Arc sends, and a native WebSocket or EventSource handshake cannot carry it, so a live stream carries its language in its URL. With a locale set, that is the active language by default; a header override replaces it only when it is one valid language tag, and a preference list is left out of the URL, so the stream stops following the UI language. See `cratis-arc-react-bind-slice` (`references/typescript-localization.md`).
- Read a command form's values through the form's own instance (`useCommandInstance()` beneath the form) and submit through the form: its own submit, or, for a plain `CommandForm` only, the form handle's `execute()` (`formRef`) for a button outside it. Submit a `CommandStepper` only through its own Submit: its `formRef` reaches the inner form and skips the stepper's before-execute step and confirmation. Calling the instance's `execute()` skips the form's custom field errors and result callbacks; calling the command's `use()` beside the form creates a second instance that can submit different values from those on screen. See `cratis-components-submit-form`.
- Keep view models plain classes. Mark one with constructor parameters `@injectable()` and type each dependency as a class or explicit token, never a bare interface, which compiles away and cannot be resolved. Release subscriptions in `detached()`, or they outlive the view. Wrap a child that reads view-model state itself in `observer` from `@cratis/arc.react.mvvm`, or it will not re-render. Keep `@cratis/eslint-plugin-arc` recommended rules on; they reject hooks in view models and direct `mobx-react` imports. See `cratis-arc-react-separate-view-model`.
- Ask confirmation through the shared confirmation hook or `IDialogs`, never `window.confirm`, and act only on `DialogResult.Yes` or `Ok`, since dismissal resolves to `Cancelled`. Start a busy indicator without awaiting it, since its promise settles only on close, and close it in `finally`, since users cannot dismiss it. See `cratis-components-coordinate-feedback`.
