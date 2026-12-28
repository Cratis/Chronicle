<!-- cratis-ai-managed: skills/cratis-chronicle-protect-decision/references/csharp-decision-scope.md -->
# Scope of a guarded append in C#


## Which scope guards the append?

Prefer the inferred guard. An explicit scope must cover each protected read's source, event types and stream without narrowing them, and expect a position at or before the read's, or expect no matching event. `ExplicitScopeDoesNotCoverReads` means fix or remove the scope. `ReadChanged` means the guard was invalidated, for example by a competing write; read again before resubmitting.

Mark advisory reads `[Unprotected("display only")]` (`Cratis.Arc.Chronicle.ReadModels`). A method annotation covers body reads, not injected parameters (`ARCCHR0034`). If a body read affects a decision, name its independent append guard.

The project property becomes an assembly-level `[ReadProtection(mode)]` (`Cratis.Arc.Commands`). Put `[ReadProtection(ReadProtectionMode.Measure)]` on one command to override the assembly's mode for it; declare the assembly mode through the property, not a second attribute. Lowering a command below `On` removes its guard, so treat it like lowering the project. `Cratis:Arc:ReadProtection:<name>` takes precedence over `ReadProtection:<name>`. `Off` does not guard, `Measure` does not enforce, and a runtime ceiling can lower but never raise the declared mode. Generated metadata is required by default even on JIT. Explicitly setting `RequireGeneratedMetadata` to `false` permits compatibility only where dynamic code is supported.

Outside Arc's command pipeline, [guard the standalone append explicitly](csharp-standalone.md). Check `Admit<T>()` before depending on a finite event-log projection or unfiltered reducer. A join, [hierarchy that is not admitted](csharp-standalone.md#hierarchical-models), incompatible key, reducer filter or injected fold dependency can prevent admission. A stream read must cover that stream: use the declared stream type and ID where required, not a key-only read; reducers are not admitted for that path. Enroll a detached token in the unit that commits. Nested helpers must not complete the owner's unit. On refusal, do not degrade to a materialized read.

For a source’s filtered tail, an empty-history check, manual predicates and strategy settings see [Explicit append guards](csharp-scopes.md).

## Rule over the raw events of the command's stream

When the rule reads best over the events of the one stream the Arc command is routed to, and a competing write to that stream must refuse the command, use a stream decision instead of a read model. Declare `public Task<StreamDecision> Provide(IStreamReads reads) => reads.ForCommand();` (`Cratis.Arc.Chronicle.Streams`), take `StreamDecision decision` in `Handle`, inspect it with `decision.Has<TEvent>()` or `decision.EventsOf<TEvent>()`, and return `decision.Append(...)`. That append is guarded by the revision that was read.

- `decision.Append([])` records nothing and guards nothing; it is neither a rejection nor a revision check. Refuse with a `ValidationResult`.
- The command needs a specified event source ID, a declared stream type and a stream ID other than the default; otherwise the read fails with `StreamDecisionRequiresSpecificRoute`.
- Remove `concurrency: true` from the command's routing attributes: the decision's scope replaces automatic capture.

The full pattern, other routes and failures are in the `cratis-arc-declare-command` skill's C# guidance on deciding from event history.

## Validators outside On

Prefer `On`, with the state rule in `Handle` on a plain read-model parameter: no provider setup is needed and the read is guarded. A validator that takes a read model is only an opt-in early-feedback hint.

Outside `On` (`Off` or `Measure`), a `[ProtectedDecision]` command by default runs a discoverable validator only when it has exactly one public parameterless constructor. A validator whose constructor takes anything, including a plain read model, `DecisionRead<T>` or a service, or that has more than one public constructor, is refused with `DiscoverableValidatorRefusedInProtectedDecision`. The plain model is not the cause and swapping it for another dependency does not help; a factory or instance registered for the validator, in the host or in a spec, does not change the refusal either. Choose in this order:

1. Keep the validator input-only (parameterless) and move the state check into `Handle` on a `DecisionRead<T>` parameter.
2. Move the command to `On` and take the plain model in `Handle`.
3. Only when the validator itself must read state for early feedback outside `On`, opt into certified construction, described next.

With certified construction the validator takes `DecisionRead<T>` or `IDecisionReads` rather than plain models or raw store readers. This opt-in path requires untrimmed JIT; it does not support trimmed JIT or NativeAOT. After `AddCratisArc`, install `Cratis.Arc.DependencyInjection.ProtectedDecisionServiceProviderFactory` as the host's actual DI factory; pass `ServiceProviderOptions` if you want provider validation because host defaults do not carry over. Execute in a native child scope or let the pipeline open one. An opaque or forwarding provider cannot prove ownership.

Arc constructs a fresh transient graph with one public constructor per type. Scoped or singleton collaborators, factory/instance registrations, keyed, optional and collection dependencies are refused. To configure rules, call `services.AddProtectedDecisionValidator<TValidator>(configure)` instead of supplying an application DI factory; Arc configures the actual fresh instance before it validates. Check the real host's Execute path: a passing advisory validation call alone does not prove acceptance or commitment.
