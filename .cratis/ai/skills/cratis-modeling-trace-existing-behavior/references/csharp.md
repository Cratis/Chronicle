<!-- cratis-ai-managed: skills/cratis-modeling-trace-existing-behavior/references/csharp.md -->
# Trace existing behavior in a C# application

## Recover the model from code

- `cratis screenplay generate` and `cratis screenplay conform` read .NET solutions and projects (Arc, Marten, or Marten with Wolverine). Use them as described in the skill's catalog.
- **Another framework.** When the code declares its behavior through a framework those commands do not read, write a source adapter and run it in your own host: see [csharp-source-adapter.md](csharp-source-adapter.md).
- **Build-time documents.** An Arc application that references `Cratis.Arc.Screenplay.Embedded` generates its Screenplay documents while it compiles and embeds them in the assembly. A build also leaves them in a `CratisScreenplay` folder under the project's intermediate output. Reading documents an existing build already wrote is read-only; running a build is not, so the trusted-checkout rule for generation applies.
- MSBuild properties: `CratisEmbeddedScreenplayEnabled` set to `false` stops the generation; `CratisEmbeddedScreenplayOutputPath` moves where the documents are written; `CratisEmbeddedScreenplayAuthoringOnlyConstructs` set to `true` also recovers authoring-only constructs.
- **Event-model explorer.** The same package serves a read-only board at `/.cratis/event-model/`. With the `Cratis` package, `UseCratis()` maps it for a Debug build running in Development; otherwise it appears only where explicitly mapped (see `cratis-arc-host-application`, profile `cratis/application`).

Treat build-time documents and the explorer as **inferred from inspection**: they show what the code declares, not stored events or live data.
