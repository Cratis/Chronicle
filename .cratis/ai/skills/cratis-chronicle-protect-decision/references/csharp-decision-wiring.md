<!-- cratis-ai-managed: skills/cratis-chronicle-protect-decision/references/csharp-decision-wiring.md -->
# Guarded commands that are wired wrong in C#


## Failures that mean the command is wired wrong

Tell the two kinds of refusal apart first:

- **A stale or incomplete read** arrives as `ReadChanged` (a guarded read was no longer current at commit: a competing write, or a revision or redaction of the sequence's history) or `ReadIncomplete` (the fold did not reach a consistent position, with or without a competing write; Chronicle attempts it up to three times). Both are a `400` validation result with reason `concurrencyViolation`. `ReadIncomplete` always carries its name as detail; `ReadChanged` carries it only under `On`. Nothing was written and the command is never re-run for you: keep the input, read fresh state and resubmit deliberately.
- **A wiring defect** is every failure in the table below. It is thrown as an exception and, with the default HTTP mapping, surfaces as a server error (`500`) that no retry fixes. An exception response mapping can change the status, not the cause. Change the code; never catch and retry it.

The failures below are code defects, not competing writes. Most are raised under `On`; a row says so where another mode applies.

| Failure | Cause | Fix |
| --- | --- | --- |
| `ReadRefusedWhileReadsAreProtected`, `DetachedReadWhileReadsAreProtected` | The command read state through a path that cannot be guarded | Take the model as a `Handle` parameter. Only when no binding can express the key or stream, follow [Last resort: a manual decision read](csharp-decision.md#last-resort-a-manual-decision-read). For a guarded state check outside `On`, use `DecisionRead<T>` as in [Validators outside On](csharp-decision-scope.md#validators-outside-on). Mark only a read that does not drive acceptance `[Unprotected("why")]` |
| `ImmediateAppendWhileReadsAreProtected` | The command appended directly instead of through its commit | Return the event from `Handle`, or append through `IEventLog.Transactional` |
| `ReadOfSourceWithStagedEvents` | A source was read after events for it were staged; the read cannot see them | Decide once in the outer command and pass the value down |
| `ReadAfterProtectedCommit` | A read ran after an aggregate `Commit()` | Read before committing; return the commit result last |
| `ReadAndAggregateOnSameSource` | A protected read model and an aggregate use the same event source ID label at runtime, even if their stream or source types differ. Under `On`, analyzer `ARCCHR0033` warns earlier, but only when an automatically injected aggregate and read-model parameter statically resolve to the same key; the runtime check is authoritative | Decide from the aggregate's state, or mark a read that does not decide `[Unprotected("why")]`. A protected read of a different event source ID may stay beside the aggregate |
| `DecisionReadConflictsWithConcurrencyScope` | Without enforcement (`Off` or `Measure`), one source has both a decision read and an explicit concurrency scope. Under `On` a scope that covers the read is accepted instead (see "Which scope guards the append?") | Remove the explicit scope, or do not decision-read that source |
| `DeclaredRoutingNotCoveredByExplicitScope` | An explicit scope is narrower than the concurrency the event source declares | Widen the scope or remove the declared concurrency |
| `DecisionReadRequiresUnitOfWork` | A decision read ran with no ambient unit of work | Read inside the command or an owned unit |
| `ProtectedUnitOfWorkRequiresOwner` | Command code called `Commit()`, `Rollback()` or `Dispose()` on the unit of work. Arc owns the command's unit and is the only one allowed to complete it, so that a decision cannot be committed half-guarded | Return the events from `Handle` and let Arc commit; never complete the unit yourself |
| `ReadModelInjectedOutsideDecision` | Under `On`, a read model was resolved through dependency injection anywhere other than `Handle` or a validator constructor, for example in a command filter or a service. A declared per-stream model and a type marked `[Unprotected]` are not refused there | Take the model as a parameter of `Handle` or of the `CommandValidator<T>` constructor and move the rule there. If it is only context, mark the read-model type `[Unprotected("why")]` |
| `ReadModelStreamNotOnCommandRoute` | A per-stream model parameter whose declared source or stream is not the command's route, or the command has no explicit stream ID. Refused in every mode, not only `On` | Route the command to the model's source and stream with an explicit stream ID. If the decision needs a stream outside that route, follow [Last resort: a manual decision read](csharp-decision.md#last-resort-a-manual-decision-read) |
| `ConcurrentNestedCommandsUnderReadProtection` | A nested command started while another nested command of the same outer command was still running, and one of the commands involved has read protection `On` | Await nested commands one after another |
| `NestedEarlyCompletionUnderReadProtection` | A nested command committed the outer command's unit (an aggregate `Commit()`) | Commit in the outer command |
| `DiscoverableValidatorRefusedInProtectedDecision` | Outside `On`, a `[ProtectedDecision]` command has a discoverable validator without exactly one public parameterless constructor and certified construction is not set up. Under `On`, Arc did not construct the validator for this invocation: it has a scoped, singleton, factory or instance registration | Outside `On`, follow Validators outside On. Under `On`, let convention discovery register the validator as transient |
| `CommandCannotBeBothProtectedAndUnprotected` | `[ProtectedDecision]` and `[Unprotected]` on one command | Keep one |
| `ConflictingReadProtection` | `[ReadProtection]` with `On` or `Measure` and `[Unprotected]` on one command | Keep one |
| `ConflictingContributionsOnLabel`, `ConflictingExplicitScopes` | Two explicit or aggregate guards on one event source contradict each other: the same predicate with two expectations, or a no-check scope mixed with a checked one | Reconcile them into one expectation per predicate, or remove the no-check scope. Guards with distinct predicates may share a source; do not drop an independent guard |
| `ReservedConcurrencyScopeLabel` | A scope label starts with `$read-protection/` | Use another label |
| `ReadProtectionRequiresTheDefaultConcurrencyStrategy` | A custom concurrency strategy is configured and the commit appends an event to a source that a protected read also guards. A protected read of a source the commit does not write to does not trigger it | Use the default strategy for commits that write to a source they read under protection |
| `ReadDependencyTargetMismatch` | A guard belongs to another event store, namespace or event sequence than the unit that commits | Read and write in the same store, namespace and sequence |
| `SourceLessReadNotSupported` | A read with no event source | Read a source-keyed model |
