---
applyTo: "**/for_*/**/*.cs, **/when_*/**/*.cs, **/when_*.cs, **/given/**/*.cs"
paths:
  - "**/for_*/**/*.cs"
  - "**/when_*/**/*.cs"
  - "**/when_*.cs"
  - "**/given/**/*.cs"
audience: public
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/specs.csharp.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# C# specs

- Name spec projects `<Source>.Specs`. In a separate spec project, mirror the slice's relative path under the project root, `<Source>.Specs/<Feature>/<Slice>/`, and put the spec folders there (for example `for_<Unit>/` or `when_<behaviour>/`). Start a new one on `Cratis.Specifications.XUnit.v3`; keep an existing project's runner with its matching adapter package, which wires the lifecycle into that runner.
- Keep an existing co-located layout: where the application project already compiles specs beside its slices, extend it and add no separate spec project, not even for running-kernel specs. Its setup is the project's own, not universal: some exclude only the spec folders from non-Debug builds and run through the application's entry point, others also exclude flat `when_*.cs` files and run with `dotnet test`. Read the project's exclusion patterns and run command, place spec files only where the exclusion reaches, and use the suite's established filter to keep infrastructure out of ordinary runs.
- Write `Establish` for setup, `Because` for the one action and `should_*` facts marked with the runner's fact attribute (none on the native runner). `Given`/`When` are aliases: one name per phase per class. A `given/` context holds `Establish` only; `all_dependencies` creates the substitutes. Lifecycle runs base-first, so never call a base lifecycle method.
- Keep the shared lifecycle: facts share one instance and may run concurrently, so they only read, even through a helper (no assignment, `Add`, `Returns`, `Dispose` or second action); every mutation goes in `Establish` or `Because`. Use `[PerFactSpecificationLifecycle]` only when isolation genuinely requires it.
- Return `Task`, never `async void`, from facts and lifecycle methods, and await every `Task`-returning `Should*`: a discarded assertion can never fail.
- Fix numbered `CRSPEC` diagnostics (`CRSPEC0001` onward), `CHR0039` and `CHR0082` at the cause; never suppress them in code or with `NoWarn`. Lower one rule's severity in `.editorconfig` only for a deliberate, documented exception. The one `NoWarn` exception is `CRSPECEXP01`, which only acknowledges the experimental shared-resources API: when the project uses that API, or another source generator trips it in generated code and cannot be updated, suppress it project-wide with `<NoWarn>$(NoWarn);CRSPECEXP01</NoWarn>`.
- Assert with `Cratis.Specifications` `Should*` and `Catch.Exception`, not another framework's `Assert`. Substitute collaborators with NSubstitute, preferring a real implementation to specifying a substitute's defaults. Give each independent outcome its own `should_*` fact with one primary assertion; match ordered collections in order unless the contract is unordered; prefer a concept's own sentinel (`NotSet`) to a convertible empty primitive.
- In Chronicle specs, use `WaitTillReachesEventSequenceNumber` for a named observer's progress; `WaitTillActive` and `WaitTillSubscribed` prove readiness only.
- Check that the kernel append succeeded before awaiting `WaitForCompletion()`; an append that never reached the log has nothing to wait for. Require successful completion from the observers affected by the append: a deadline returns `TimedOut` instead of throwing. Do not use this wait on in-memory appends; they have no observer completion surface.
- Reuse `GlobalUsings.Specs.cs` without repeating its imports; alias a type a namespace shadows (CS0118) with a `using` placed last.
- Run a built suite without rebuilding and check its exit status and teardown result, not only passing facts. After changing a widely substituted interface, build the whole spec project; after a runner migration, account for every previously discovered case and skip.

Mechanism, packages and runner options: `cratis-specifications-isolate-behavior`; scenarios: `cratis-specifications-exercise-backend`, whose `references/csharp-colocated.md` covers specs kept beside the slice; run commands and filters: `run-tests`.
