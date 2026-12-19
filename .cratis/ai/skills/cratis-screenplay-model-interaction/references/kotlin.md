<!-- cratis-ai-managed: skills/cratis-screenplay-model-interaction/references/kotlin.md -->
# Screenplay UI from a Kotlin project

The model is `.play` text and language-neutral; write screens, forms and interactions exactly as `SKILL.md` describes. Compile and export with the Screenplay CLI (`dotnet tool install -g Cratis.Screenplay.Tool`; it needs the .NET SDK).

Not supported in this SDK: Stage screen rendering, the programmatic UI-contract, screen-admission and action-subject APIs, and query performers. Do this instead:

- Export the stack-neutral UI contract with `screenplay export <root> --format ui --output screens.json` and build each screen in the React frontend from its `data`, `actions`, `navigation` and `layout`, calling the backend through the TypeScript proxies this SDK generates. Ignore `scene` unless the frontend uses Scene.
- Reject a `contract` value other than `screenplay-ui/1`. `route`, `queryId`, `commandId` and `modelRevision` appear only when the model also has an executable model.
- Read behavior wiring the contract does not carry (refresh, set, notify, dialogs, `on submit`) from the `.play` source.
