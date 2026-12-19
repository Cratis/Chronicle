<!-- cratis-ai-managed: skills/cratis-screenplay-specify-outcome/references/csharp.md -->
# Screenplay specifications in C#

## Embedded specification runs

Use `screenplay specs` for ordinary work. In a .NET host with a `SemanticCompilation`, call `new SemanticSpecificationRunner().Run(compilation, specificationId)` for a source-aware result. Use `RunWithCancellation` for caller cancellation. Check both `Passed` and `Execution`; an unsupported execution is not a domain refusal. `Failures` contains deterministic comparison failures, and `Invocations` records reaction calls in order. With an already admitted plan, call `Run(plan, specificationId)` instead.

For an authoring tool that inspects a case table, use `SpecificationExamples.ExpandAll(specification, declarations, scope)` rather than `Expand`, which refuses tables. Expansion gives effective fixtures, not execution results.

## Host body execution

The standalone `screenplay` tool has no body provider. For supported specification forms that need an attached body, embed the evaluator only in a .NET host that can admit and run the resolved, content-verified bodies. A run that needs such a body and cannot execute it is unsupported, not passed.

Not supported in this SDK's specification runner: queries implemented by a performer. Binding omits those scenarios even when a host supplies a provider. Use a backend specification (`cratis-specifications-exercise-backend`, profile `cratis/application`) and verify the intended tests actually ran and passed.

### Wiring

- Pass an `ISemanticBodyExecutionProviderFactory` and the resolved `SemanticImplementationBody` items to `SemanticEvaluator` or `SemanticSpecificationRunner`. The factory's `CreateAsync(application, bodies, cancellationToken)` returns the provider.
- To serve MCP with a configured runner, call `ScreenplayMcpServer.RunConfigured(new ScreenplayMcpRun(root, factory, cancellationToken), input, output)`.
- The factory supplies one provider for each execution or selected specification run. Validations, policies, handlers, reaction bodies and reducers share it. Screenplay disposes it before returning, including after failures and cancellation. A commit that needs reducer work or an opaque policy asks for a fresh provider. If the factory fails, the body is unsupported, never false.

### Provider results

`ISemanticBodyExecutionProvider` answers each kind of body with its own result:

- `ValidateAsync` returns `SemanticValidationBodyResult.Valid()`, `Invalid(messages)` with the rejection messages in order, or `Unsupported(diagnostic)`.
- `AuthorizeAsync` returns `SemanticPolicyBodyResult.Allow()`, `Deny()` or `Unsupported(diagnostic)`. Without a provider, an opaque operand is unsupported if evaluated. Gates evaluate in authored order: a portable denial on the left of `and` or allowance on the left of `or` can settle the gate before the opaque operand is reached. If evaluation reaches an unsupported operand, the gate is unsupported, not a denial; a later operand cannot rescue it.
- `ReduceAsync` returns `SemanticReducerBodyResult.Next(state)` with a complete next state, `Delete()` or `Unsupported(diagnostic)`. `Next(SemanticValue.Null)` does not delete. Unsupported work returns the original world, never a partial fold.
- For `HandleAsync`, check the whole result before anything is appended: the declared event identities, payloads and destinations. A malformed result or a refused admission is unsupported, not a domain rejection.
- `EvaluateAsync` evaluates an attached rule; `ReactAsync` runs an attached reaction. `PerformAsync` is a provider operation, not a route for running performer-query specifications.

### Faults and cancellation

- A handler fault the host admits raises `SemanticCommandBodyFaultException` with a typed kind.
- If you request cancellation through the run token, `OperationCanceledException` propagates. Cancellation you did not request becomes a typed `Cancelled` fault.
- None of these is a domain rejection or an authorization denial.

### What stays with the host

- Screenplay ships no C# body executor. A handler that declares its events with `may produce` is a separate result contract, so confirm the host admits it.
- The host owns API admission, isolation and resource limits; `pure` is not a sandbox.
- A body uses only the context it is given.
