<!-- cratis-ai-managed: skills/cratis-specifications-observe-ui/references/typescript.md -->
# Observe a React frontend

Use this reference in the React frontend workspace, independent of which SDK hosts the backend. Example names are illustrative; use the component's real props and accessible names.

- [Storybook preview, Docs, interactions and test run](typescript-storybook.md) — the default for reusable components. Start with Preview, then Story with a play function. A story that renders offline and passes in the browser runner proves the interaction, not backend behavior.
- [Native keyboard checks and live submission](typescript-browser.md) — use browser-driven keys for actual Tab order or held-key behavior. Use the authenticated application only when the proof needs the live page, such as a command's result appearing without a reload.

Not supported by a story: real command acceptance or live query delivery — do those checks against the owning application instead. For Arc server tests, use `cratis-specifications-exercise-backend`; for view-model decisions, use `cratis-specifications-test-application-ui`.

## What ships and what the application owns

| Need | Where it comes from |
| --- | --- |
| Showcase layout: `StoryContainer`, `StorySection`, `StoryGrid`, `StoryDivider`, `StoryBadge` | `@cratis/arc.react/stories`, with `@cratis/arc.react/stories/styles.css`. These five are the whole story kit. |
| Refusal and result fixtures | Arc's own result types: `CommandResult` from `@cratis/arc/commands`, `QueryResult` from `@cratis/arc/queries`, `ValidationResult` from `@cratis/arc/validation` |
| Command, query, identity and transport fixtures; preview decorators; request interception | The application. No Cratis package ships them. |
| Play-function helpers and assertions | `storybook/test` |
| Native keys and the live check | The project's browser runner |

Do not import these; they do not exist or are for something else:

- `@cratis/components/testing` and `@cratis/components/stories`: no such entry points. `@cratis/arc.react/testing` holds only `renderWithLocale` (render under a given locale and inline catalog), and `@cratis/arc.react/testing/playwright` only `playwrightLocaleFixture(locale, acceptLanguage?)` for `test.use`; neither supplies command, query or identity fixtures.
- `@cratis/arc.testing` in a frontend story or browser check: it holds the Arc Node server's command and query scenarios and renders nothing.
- A Cratis mock backend, fake command proxy or story decorator for Arc: build the fixture as a subclass of the generated proxy or a fixed provider value, as the Storybook reference shows.

