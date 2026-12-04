---
applyTo: "**/for_*/**/*.cs, **/when_*/**/*.cs"
paths:
  - "**/for_*/**/*.cs"
  - "**/when_*/**/*.cs"
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/specs.csharp.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# C# specs

Name spec projects `<Source>.Specs`. For new projects use `Cratis.Specifications.XUnit.v3` and follow the repository's xUnit v3 project setup. Keep established runners in existing projects. Run an executable suite with the binary for the configuration and target framework you built. For a project configured to run under VSTest instead, use `dotnet test <project> --no-build`.

- Use `Establish` for setup, `Because` for the one action, and `should_*` methods for observations. Use `[Fact]` for xUnit facts and follow the existing runner's discovery convention elsewhere (for example, `[Test]` in NUnit or TUnit, or parameterless `should_*` methods without an attribute in the native runner). Put shared setup in `given/`: `all_dependencies` creates substitutes and a derived context can construct the subject. The lifecycle runs setup base-first; never call base lifecycle methods explicitly. A shared context has no `Because` or observations.
- Keep shared xUnit lifecycle enabled. Eligible facts share one instance; facts must not mutate it, even through a helper. Use `[PerFactSpecificationLifecycle]` on a class only when isolation genuinely requires it. Do not suppress lifecycle diagnostics; check teardown failures as well as fact results. When migrating a runner, account for all previously discovered cases and skips.
- Use NSubstitute at collaborator boundaries and `Cratis.Specifications` assertions. Match ordered collections in order unless the contract is unordered. When changing a widely substituted interface, check the whole affected spec project.
- Reuse `GlobalUsings.Specs.cs` where present. Prefer expression-bodied single-statement facts and the concept's own sentinel over a convertible empty primitive.
- Await observable completion with a deadline. Do not sleep or poll to give the system time to catch up. A deliberately slow test double, infrastructure retry backoff or an interleaving aid is not a completion signal; state its purpose. In Chronicle specs, distinguish observer readiness from processing the event you asserted.

Use **cratis-specifications-isolate-behavior** and **cratis-specifications-exercise-backend** to choose the boundary and scenario APIs.
