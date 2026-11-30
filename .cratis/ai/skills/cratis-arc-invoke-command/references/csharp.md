<!-- cratis-ai-managed: skills/cratis-arc-invoke-command/references/csharp.md -->
# C#: execute an Arc command from a service

Prerequisite: an Arc host with the command registered; `ICommandPipeline` comes from dependency injection.

Inject `ICommandPipeline` into the service that initiates registration. In a reactor, return the command invocation instead of injecting the pipeline; see `cratis-chronicle-react-to-fact` (in `cratis/chronicle`). `Execute(command)` creates its own service scope. Await the result before recording the import as successful.

`RegisterAuthor` and `AuthorId` are the declared command and its identity. In `Features/Authors/Registration/AuthorImporter.cs`, using the `Cratis` global usings:

```csharp
namespace Library.Features.Authors.Registration;

public class AuthorImporter(ICommandPipeline commandPipeline)
{
    public async Task Import(AuthorId id, string name)
    {
        var result = await commandPipeline.Execute(new RegisterAuthor(id, name));
        if (!result.IsSuccess)
        {
            throw new InvalidOperationException($"Could not register author {id}. Correlation: {result.CorrelationId}");
        }
    }
}
```

Classify a failure as described below. Use `var preflight = await commandPipeline.Validate(command);` only for early feedback: it does not run `Provide()` or `Handle()` and does not replace checking the final result.

## When the caller owns the scope or runs a batch

- **The command must use scoped dependencies the caller already owns:** use `var result = await commandPipeline.Execute(command, services);` with the caller's scoped `IServiceProvider services`. The caller owns disposal. Otherwise let the pipeline create a scope.
- **An import spans several commands:** decide whether a failed item stops the job, gets retried, or is recorded while other items continue. One successful execution does not mean the batch committed.

## Avoid

- Do not call `Handle()` directly; the pipeline runs validation, authorization and the append.
- Do not pass the root provider or an unrelated scope to `Execute`.
- If using the server-generated ID variant of `RegisterAuthor`, execute `var result = await commandPipeline.Execute<AuthorId>(new RegisterAuthor(name));`. Check `result.IsSuccess` before reading `result.Response`.

## Classify a failure before using the response

`IsSuccess` is `IsAuthorized && IsValid && !HasExceptions`; `IsValid` alone does not establish success. Tell the failures apart, because each needs a different reaction:

| Check | Meaning |
| --- | --- |
| `!IsAuthorized` | Authorization did not succeed. Use `GetRefusal()` to distinguish a recognized denial from an unclassified failure. |
| `!IsValid` | The input or a rule was rejected; read `ValidationResults`. |
| `IsRetryable` | A temporary refusal: the same command can succeed later. |
| `IsMissingHandler` | No handler is registered. A deployment fault, not a domain refusal. |
| `HasExceptions` | Execution faulted. |

`result.GetRefusal()` returns a typed `CommandRefusal` for an authorization, constraint or rule refusal and `null` for success or a failure it cannot classify, including configuration faults and malformed inputs. Branch on it and on the typed validation data, not on rendered message text. For returned reactor commands, see "Handle a refused follow-up command" in `cratis-chronicle-react-to-fact` (in `cratis/chronicle`).

An ordinary nested Chronicle command joins the outer command's transaction even when it uses a different DI scope. A successful child result is not a commit; a later outer refusal or fault discards the child's pending events. Await the child and inspect and propagate failure. Use one outer command when the effects must be atomic; use separate top-level executions when they are independent. In a pipeline spec, let the child succeed, then refuse the outer command and assert that no child event persisted rather than checking only the child result. `Recovery` and `OperationOutcomes` are server-side observations and are not part of the HTTP response.

## Execute a command once per occurrence effect

For a leased Chronicle occurrence, inject `IOccurrenceCommandExecutor` from `Cratis.Arc.Chronicle.Occurrences` instead of calling `ICommandPipeline`. Call `Execute(command, occurrence, effectName, systemRoles)` outside any running command. Keep a stable, distinct name for each effect. The executor establishes system identity with only the roles supplied (none by default), selects the occurrence's tenant and checks that the event-store namespace matches. The kernel must support effect receipts: the receipt and returned events commit together. A recorded business refusal is terminal; authorization, concurrency and execution faults leave no receipt and can be retried after addressing the failure. Redeliver the occurrence to verify that a committed command does not append again. An external effect still needs a receiver-owned idempotency key because it is outside the transaction.

## Map a known integration refusal

Implement `Cratis.Arc.Commands.ICommandExceptionMapper`: `bool TryMap(CommandContext context, Exception exception, out CommandResult? result)` (`[NotNullWhen(true)]` on `result`). Arc discovers mappers via `IInstancesOf<ICommandExceptionMapper>` in the command scope; the first mapper returning `true` wins. Preserve `context.CorrelationId` and return a failed result so execution scopes roll back pending work. For exceptions the mapper does not own, return `false` and set the result to null; if none accept, Arc uses its default exception handling. Make only a user-correctable refusal a validation result. Decline transport and infrastructure faults so they remain exceptional. Verify mapped refusal and exceptional fallback through the pipeline, with no pending events committed in either case.
