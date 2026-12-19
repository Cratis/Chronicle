<!-- cratis-ai-managed: skills/cratis-platform-deliver-slice/references/csharp-verify.md -->
# Specify, gate and inspect a slice in C#


## Specifications

```csharp
public class when_issuing_a_permit_without_a_plate : Specification
{
    Slice<IssuePermit> _slice;

    async Task Establish()
    {
        _slice = new Slice<IssuePermit>(new IssuePermit(""));
        await _slice.Run();
    }

    [Fact] void should_be_rejected() => _slice.Then.ShouldBeRejected("Plate is required");
    [Fact] Task should_append_nothing() => _slice.Then.ShouldNotHaveAppendedEvents();

    async Task Destroy() => await _slice.DisposeAsync();
}
```

- `Slice<TCommand>` runs the command once through the real pipeline. It is set up with
  `GivenEvents(...)`, `GivenReadModel(...)` and `GivenCaller(principal)`. `Then` asserts the outcome:
  `ShouldBeSuccessful()`, `ShouldBeRejected(reason)`, `ShouldBeDenied()`, and the awaited
  `ShouldHaveAppendedEventsInOrder(...)`, `ShouldHaveAppendedEvent<TEvent>(id, predicate)` and
  `ShouldNotHaveAppendedEvents()`. For the acceptance,
  `ShouldHaveAppendedEventsInOrder(new PermitIssued("AB12345"))` proves exactly one event.
- `ReadModelScenario<ActivePermit>`: `await scenario.Given.ForEventSource(id).Events(...)`, then assert
  `scenario.Instance` or `InstanceForEventSourceId(id)`.
- `ReactorScenario<PermitNotifications>`: deliver with `await scenario.Given.ForEventSource(id).Events(...)`,
  then `scenario.ShouldHaveProduced<NotifyHolder>(c => c.Plate == "AB12345")`. A returned
  `CommandInvocation` is recorded as itself. Call the handler directly when it returns a synchronous
  `CommandInvocation`, because the scenario does not discover that handler without Arc's side-effect
  handlers registered in `Services`.
- Generated values are strict in specifications: an unpinned `[GeneratedValue]` parameter fails the
  command with an exception outcome. Before `Run()`, pin it with
  `_slice.Scenario.PinGeneratedValue("permitId", id)`, or call `AllowGeneration()` (with `Clock(...)`
  and `Tenant(...)` for context-aware values) to prove the factory itself.
- `CommandScenario<TCommand>` covers claims, a fixed clock, tenants and operations. Details are in
  `cratis-specifications-exercise-backend`.

## Gates

| Phase | Command | Passes when |
| --- | --- | --- |
| Backend | `dotnet build` in the application directory | No errors or warnings |
| Specifications | `dotnet test <spec-project>` | The slice's specifications executed and passed; zero is not a pass |
| Client, if generated | The same build | The slice's `.ts` files exist with the backend's names and shapes |
| Frontend, if present | `yarn lint`, then `yarn build` | No errors (use the project's package manager) |

- Every build, in any configuration, regenerates the proxies after compiling when `CratisProxiesOutputPath`
  is set. `-p:CratisProxiesSkip=true` (or `DisableProxyGenerator=true`) skips them, for example
  `dotnet build -c Release -p:CratisProxiesSkip=true`.
- Drift check without writing: build with `-p:CratisProxiesSkip=true`, then run the packaged generator
  with `--check` (exit 0 clean, 2 drift, 1 error). `cratis-arc-generate-proxies` (where installed) gives the invocation.

## Inspecting

- `/.cratis/commands` and `/.cratis/queries` are anonymous by default in Development and require
  authentication by default elsewhere. Override with `Cratis:Arc:Introspection:RequireAuthentication`,
  or set `Roles` (comma-separated) under `Introspection` to require any listed role. When the host cannot
  enforce authentication, the default protected endpoints are unmapped; explicitly requiring it for
  mapped discovery fails startup. `Introspection:Enabled=false` removes the catalogs.
- `/.cratis/event-model/` shows the model recovered from source in a Debug build running in Development.
- `cratis screenplay conform <model-root> --project <app.csproj>` compares this source structurally with
  the accepted model. The app need not run; a declaration in code missing from the model is blocking.
  - The model root is an authored document with its imports, or a folder for one application.
  - `--project` selects the solution, project or source folder; `--framework` picks the target of a
    multi-targeted project.
  - `--provider` selects `arc`, `marten` or `critter-stack` when `auto` does not resolve the provider.
  - Match the authored addresses with `--domain`, `--module`, `--skip-segments` or
    `--modules-from-namespace-roots` for Arc, and `--feature-root` for Marten or Critter Stack.
  - `--authoring-only-constructs` includes Arc declarations that are not yet executable.
  - Exit 0 means no blocking structural differences, 1 blocking defects, 2 incomplete or could not run.
  - It is structural evidence only; `contract-reconciliation.md` says what it does not prove.
- To publish a command or query as an MCP tool, use a stable snake_case name and a nonblank description:
  `[ExposeOverMcp("issue_permit", Description = "Issue a parking permit for a registration plate.")]`
  (`cratis-arc-expose-mcp-operation` where installed).
