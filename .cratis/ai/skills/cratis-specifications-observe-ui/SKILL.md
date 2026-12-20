---
name: cratis-specifications-observe-ui
description: Use when proving browser-visible behavior such as dialog focus, keyboard activation, portaled controls, or a live submission or API-arranged journey reaching the screen. Not for view-model submit, refusal, or navigation decisions; use cratis-specifications-test-application-ui instead.
---
<!-- cratis-ai-managed: skills/cratis-specifications-observe-ui/SKILL.md -->

# Observe UI behavior in a browser

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir); only the project's languages are installed.

For a Playwright journey spec that arranges prerequisites through application APIs, read [the browser-specification guide](references/browser-specification.md) (any language).

Use the browser frontend's SDK reference regardless of the backend SDK. This skill tests the rendered frontend, not the server contract; use `cratis-specifications-exercise-backend` for server acceptance and refusal rules.

## Choose the observation

- **Default: a story and its browser test run.** Use a deterministic story for a reusable component or small composition whose props and state can be supplied without the application. Verify what the composition adds: the named trigger opens the named dialog, the expected field accepts input, and dismissal removes the overlay and restores focus. Do not retest library internals.
- **Native browser check.** Use the existing browser runner for real Tab order, Shift+Tab, or a held key. A play function can test activation after explicitly focusing a trigger, but simulated traversal does not prove native tab order. A browser-mode spec also fits a composition that should not have a story.
- **Live application check.** Use the running app for a routed page that depends on real identity, commands, or live queries. Do not turn a connected page into a backend-dependent story. When delivery matters, submit a unique value in a disposable namespace and wait for its result on the same page without reloading. See Live submission in your language reference.

## What each observation proves

| Observation | Proves | Does not prove |
| --- | --- | --- |
| Story run in the browser test run, with fixtures | The composition's interaction for the fixture's data: activation, the named dialog, input, dismissal, focus return, feedback for a fixture refusal | Any backend rule, real command acceptance, live query delivery, native Tab order |
| Native browser check on the isolated preview | Real Tab and Shift+Tab order, focus containment, held-key repeat | Backend behavior; anything outside the browsers it ran in |
| Live application check | The submitted value became visible without a reload. To prove live delivery, also verify that the update came from the live query, not optimistic state, polling or a refetch. | Which backend rule decided it, the refusal branches, or delivery in another environment |
| Accessibility scan | That the scanned content has no detectable violation | Keyboard usability or focus order |
| Static story build or story typecheck | A build checks bundling; a typecheck checks types | That any play function ran or passed |

Do not present one as another:

- **A fixture refusal as a rule.** A story that shows "name already in use" proves the feedback, not uniqueness. The rule belongs to `cratis-specifications-exercise-backend`.
- **A story against a running backend.** It is neither deterministic nor a live check. Stop the backend for stories; use the live check for delivery.
- **Simulated traversal as native order.** A play function's simulated Tab does not prove the browser's tab order.
- **Two key presses as a held key.** Only a second keydown while the key is still down carries the repeat flag.
- **A reload in a live check.** A row visible after reload is evidence about the reloaded page, not live delivery.
- **A reused value in a live check.** A row left by an earlier run satisfies the wait.
- **An excluded story as a gate.** A story tagged out of the test run has executed nothing.

## Default path

1. Put the application's relevant providers, router and entry-point styles in the preview. Supply fixed props and data. Before mounting any connected composition, install deterministic identity, query, validation and command fixtures for every path it uses; block unexpected backend traffic. Done when the preview renders correctly with the backend stopped. See Preview in your language reference.
2. Put the story beside the component. Start with a controllable default; add variants only for visibly or behaviorally distinct states. Use Docs and Controls to expose public props, not app internals. See Docs, Controls and story kit in your language reference.
3. In the play function, locate the trigger by role and name; activate it. Query the named dialog from its portal container, wait for focus inside, then type into the labeled field and assert its value. Press Escape; assert the dialog is gone and focus has returned to the trigger. Keep the application's focus settings. See Story with a play function in your language reference.
4. Run the story test command and the story typecheck. Done when the new story executes and passes and the story files typecheck. A static build bundles play functions but does not run them. See Story test run in your language reference.

## Runtime behavior

- The play function runs against the mounted preview, in the interactive preview or in the story test run. Await its instrumented actions and assertions. Query the canvas for elements it owns; Components dialogs and other overlays can portal to the document body, or to the configured overlay container.
- Arc can request current identity at mount. Query hooks can fetch or subscribe, and command forms can contact server validation before submit when eager server validation is enabled. Replacing command execution alone does not isolate those paths.
- A Components dialog takes its accessible name from the title and its description from the subtitle. On open it attempts to focus confirm by default; an absent or disabled confirm is not a valid focus target. A modal contains focus and restores it to the previously focused element on close when that element still exists.
- A refused confirm stays open. The dialog's polite `status` announces the refusal and focus returns to an enabled confirm or the title. A command validation refusal instead targets the first focusable invalid field when available and announces the problem count and first message by default.
- The predefined primary button suppresses repeated Enter and Space keydowns. This is not a guarantee for a custom footer or for two separate key presses. Test any relevant repeat path with native input and a confirm that can actually activate.

## Capability catalog

### Story setup and documentation

- Preview decorator — share Components configuration, dialog registrations, and the application's relevant providers; mount Arc only with isolated transports when the story needs its context.
- `value`, `library`, `toaster`, `overlayEnvironment` — mirror locale/messages/router, renderer selection, notifications and the portal container when behavior depends on them.
- Memory router — supply local routes without mounting the live application.
- Entry-point CSS — reuse app styles, including the chosen Components stylesheet entry points; typecheck story and preview imports separately from bundling.
- `component` and typed meta — tie args and Docs to the actual component props.
- `args` — fix reproducible inputs and supply spies for callback observations.
- `argTypes` — describe or tune Controls for particular public args when inference is not enough.
- `render` — host local state or fixture data when plain args cannot express the composition.
- `beforeEach` — install pre-render setup; return a cleanup function for story-local state.
- `autodocs` tag — expose public props and examples on the Docs page when using the Docs addon.
- `!test` tag — exclude documentation-only stories; do not use it to satisfy an interaction gate.
- `StoryContainer` — wrap a showcase; `size` selects layout, `asCard` adds a surface, and `className` adds local styling.
- `StorySection` — group related examples; `className` adds local styling.
- `StoryGrid` — align comparable examples in a responsive grid; `className` adds local styling.
- `StoryDivider` — separate showcase sections.
- `StoryBadge` — annotate showcase status with `variant` (success, warning, error or info); `className` adds local styling.
- Story kit stylesheet and `data-theme` — load showcase styling once; set a light ancestor when the surrounding preview is light.

### Observations and interactions

- `canvasElement`, `canvas`, `args`, `userEvent`, `step` — access the story root, its scoped queries, inputs, actions and named interaction steps.
- `within`, `screen` — scope queries to a field group, dialog or document; query the actual portal destination for overlays.
- `getByRole` and `getAllByRole` — prefer role and accessible name for elements present now; use `getByLabelText` for fields and text queries for non-interactive text. Reach for placeholder or test ID only without a semantic locator.
- `findByRole`, `findAllByRole`, `findByText` — retry for elements appearing asynchronously.
- `queryByRole`, `waitForElementToBeRemoved` — verify a named element is absent or wait for removal.
- `click`, `type`, `clear`, `selectOptions`, `hover`, `unhover` — simulate pointer actions, editing, native selection and hover states.
- `keyboard` and `tab` in a play function — simulate keys or traversal; use the browser runner's keyboard for native traversal and repeat.
- `expect` and `waitFor` — assert focus, visible values/text, names/descriptions, state or spy calls; retry after rendering or focus changes.
- `parameters.a11y.test` — choose report-only (`todo`), fail on violations (`error`), or opt out (`off`); it does not prove keyboard usability.
- `parameters.a11y.context` — scope axe to the relevant rendered content, including portals when needed.
- `parameters.a11y.config` — configure axe rules when a specific check is required.
- `parameters.a11y.options` — supply axe run options when the scan needs a narrower scope.
- `parameters.a11y.disable` — disable the story's accessibility check when intentionally excluded.
- `globals.a11y.manual` — prevent automatic scanning on interactive visit when manual scans are intended.

### Dialog observations

- `initialFocus` — confirm attempts the primary action; cancel targets the dismissing button or falls back to the title; content targets the title.
- `buttons` — predefined button sets enable header close, Escape and backdrop dismissal by default; custom or absent footers do not.
- `dismissable` — set the common dismissal default.
- `closeOnEscape` — override keyboard dismissal.
- `dismissOnOutsideClick` — override backdrop dismissal.
- `showCloseButton` — override header close visibility.
- `isBusy` — block dismissal and activation; a valid predefined primary action remains focusable but marked disabled to assistive technology.
- `isValid` — disable confirm when false; command form validity can also disable a command dialog's confirm.
- `refusalFeedback` — replace a dialog's refusal announcement or focus target.
- `validationAnnouncement` — supply the text for a command dialog's validation refusal; check its `status` and focus with a deterministic refusal fixture when that visible effect matters.

### Running

- Interactions panel — inspect a failing play function step by step.
- Story test run — execute selected stories in Vitest browser mode with Playwright Chromium as the evidence gate; install the browser on local and CI runners.
- `configDir` — point the story test plugin at nonstandard Storybook config.
- `storybookScript` — start Storybook from the plugin in watch mode if wanted.
- `storybookUrl` — link failed test output to a different Storybook URL.
- `tags.include`, `tags.exclude`, `tags.skip` — select or explicitly skip stories by tags.
- `disableAddonDocs` — turn it off when a test needs MDX rendering; normally keep Docs out of the test run.
- `initialGlobals` — pin toolbar globals, such as appearance, for reproducible runs.
- Browser-mode spec — mount a non-story composition with its providers and fixtures; use browser locators with retrying assertions and native keyboard input.
- Live check — use an authenticated browser harness against the running application and wait for the row without a reload.
