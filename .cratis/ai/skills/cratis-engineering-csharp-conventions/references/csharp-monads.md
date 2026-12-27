<!-- cratis-ai-managed: skills/cratis-engineering-csharp-conventions/references/csharp-monads.md -->
# Monads

## Contents

- Select the outcome
- Factories on each outcome type
- Generic factory shortcuts
- Conversion operators
- Reading and branching
- Serialization infrastructure

## Select the outcome

Use `Cratis.Monads` from `Cratis.Fundamentals`; these types do not require Arc, Chronicle or dependency injection. Use named factories and handle every expected case. `Catch` represents a captured exception; it does not execute or catch a throwing call for you.

| Type | Use when |
| --- | --- |
| `Result` | Success or failure alone is enough. |
| `Result<TError>` | The caller needs a refusal reason but no success payload. |
| `Result<TResult, TError>` | The caller needs either the resulting value or a refusal reason. |
| `Option<TValue>` | Ordinary absence needs no reason; use `None()`, not a null option. |
| `Catch` | A throwing dependency returns no value, and its exception must be represented as an outcome. |
| `Catch<TResult>` | A throwing dependency returns a value. |
| `Catch<TResult, TError>` | A throwing boundary can succeed, refuse normally, or fault unexpectedly. |

## Factories on each outcome type

| Factory | Creates |
| --- | --- |
| `Result.Success()` | Success without a payload. |
| `Result.Failed()` | Failure without a reason. |
| `Result<TError>.Success()` | Success for an operation with typed refusals. |
| `Result<TError>.Failed(TError error)` | Typed refusal without a success payload type. |
| `Result<TResult, TError>.Success(TResult value)` | Success carrying the result. |
| `Result<TResult, TError>.Failed(TError error)` | Refusal instead of a result. |
| `Option<TValue>.Some(TValue value)` | Presence; does not validate the payload or reject a nullable payload. |
| `Option<TValue>.None()` | Ordinary absence. |
| `Catch.Success()` | Completed call without a value. |
| `Catch.Failed(Exception error)` | Captured exception from a call without a value. |
| `Catch.Faulted(Exception exception)` | Same exception case as `Failed`, named to emphasize a fault. |
| `Catch<TResult>.Success(TResult value)` | Completed call carrying the result. |
| `Catch<TResult>.Failed(Exception error)` | Captured exception instead of a result. |
| `Catch<TResult>.Faulted(Exception exception)` | Same exception case as `Failed`, named to emphasize a fault. |
| `Catch<TResult, TError>.Success(TResult value)` | Completed call carrying the result when a normal refusal is also possible. |
| `Catch<TResult, TError>.Failed(TError error)` | Typed refusal, not an exception. |
| `Catch<TResult, TError>.Failed(Exception error)` | Captured exception, not a typed refusal. |
| `Catch<TResult, TError>.Faulted(Exception exception)` | Same exception case as `Failed(Exception)`; use to distinguish it from the refusal overload. |

## Generic factory shortcuts

These return the same types and cases as the matching factories above. Use them when spelling the case on `Result` or `Catch` reads more clearly; provide generic arguments the compiler cannot infer.

| Factory | Creates |
| --- | --- |
| `Result.Success<TError>()` | `Result<TError>` success without a payload. |
| `Result.Failed<TError>(TError error)` | `Result<TError>` typed refusal. |
| `Result.Success<TResult, TError>(TResult value)` | `Result<TResult, TError>` success with a result. |
| `Result.Failed<TResult, TError>(TError error)` | `Result<TResult, TError>` typed refusal. |
| `Catch.Success<TResult>(TResult result)` | `Catch<TResult>` success with a result. |
| `Catch.Failed<TResult>(Exception error)` | `Catch<TResult>` captured exception. |
| `Catch.Faulted<TResult>(Exception exception)` | Same `Catch<TResult>` exception case. |
| `Catch.Success<TResult, TError>(TResult value)` | `Catch<TResult, TError>` success with a result. |
| `Catch.Failed<TResult, TError>(TError error)` | `Catch<TResult, TError>` typed refusal. |
| `Catch.Failed<TResult, TError>(Exception error)` | `Catch<TResult, TError>` captured exception. |
| `Catch.Faulted<TResult, TError>(Exception exception)` | Same `Catch<TResult, TError>` exception case, with no typed-refusal overload. |

## Conversion operators

Prefer named factories if case types could overlap; choose distinct types for distinct cases. Prefer the case readers to explicit extraction: an extraction cast throws if you select the inactive case, so use one only where the other case is impossible, as with `GetValue()`/`GetResult()`. Plain `Result` has no payload conversions.

| Conversion | Case |
| --- | --- |
| Implicit `TError` → `Result<TError>` | Typed refusal. |
| Explicit `Result<TError>` → `TError` | Extract the typed refusal. |
| Implicit `TResult` → `Result<TResult, TError>` | Success with a result. |
| Implicit `TError` → `Result<TResult, TError>` | Typed refusal. |
| Explicit `Result<TResult, TError>` → `TResult` | Extract the success value. |
| Explicit `Result<TResult, TError>` → `TError` | Extract the typed refusal. |
| Implicit `TValue` → `Option<TValue>` | Presence. |
| Implicit `OneOf.Types.None` → `Option<TValue>` | Absence; prefer `None()`. |
| Explicit `Option<TValue>` → `TValue` | Extract the present value. |
| Explicit `Option<TValue>` → `OneOf.Types.None` | Extract the absence marker; prefer testing `HasValue`. |
| Implicit `Exception` → `Catch` | Captured exception. |
| Explicit `Catch` → `Exception` | Extract the captured exception. |
| Implicit `TResult` → `Catch<TResult>` | Success with a result. |
| Implicit `Exception` → `Catch<TResult>` | Captured exception. |
| Explicit `Catch<TResult>` → `TResult` | Extract the success value. |
| Explicit `Catch<TResult>` → `Exception` | Extract the captured exception. |
| Implicit `TResult` → `Catch<TResult, TError>` | Success with a result. |
| Implicit `TError` → `Catch<TResult, TError>` | Typed refusal. |
| Implicit `Exception` → `Catch<TResult, TError>` | Captured exception. |
| Explicit `Catch<TResult, TError>` → `TResult` | Extract the success value. |
| Explicit `Catch<TResult, TError>` → `TError` | Extract the typed refusal. |
| Explicit `Catch<TResult, TError>` → `Exception` | Extract the captured exception. |

## Reading and branching

| Member | Use when |
| --- | --- |
| `IsSuccess` on every `Result` and `Catch` | Test the success case; false alone does not distinguish typed refusal from exception on three-case `Catch`. |
| `HasValue` on `Option<TValue>` | Test presence, not the content of the value. |
| `TryGetValue(out value)` on `Option<TValue>` | Read only inside the presence branch. |
| `GetValue()` on `Option<TValue>` | Require the presence case. |
| `TryGetResult(out result)` on `Result<TResult, TError>` and both generic `Catch` types | Read only inside the success branch. |
| `GetResult()` on those same types | Require the success case. |
| `TryGetError(out error)` on both generic `Result` types and `Catch<TResult, TError>` | Read only inside the typed-refusal branch. |
| `GetError()` on those same types | Require the typed-refusal case. |
| `TryGetException(out error)` on every `Catch` | Check for a captured exception and read it. |
| `GetException()` on every `Catch` | Require the exception case. |
| `RethrowError()` on every `Catch` | Rethrow the captured exception with its original stack trace; does nothing on success or on a typed refusal, so a refusal needs its own branch. |
| `MatchCase(...)` on every type except plain `Result` | Fold all cases into one result. |
| `SwitchCase(...)` on every type except plain `Result` | Run one action for the active case. |
| `TryGet...Case(out ...)` (`TryGetValueCase`, `TryGetNoneCase`, `TryGetSuccessCase`, `TryGetResultCase`, `TryGetErrorCase`, `TryGetExceptionCase`) | Test and read one named case. |

`Get...` throws on an inactive case. Prefer the `...Case` members to the inherited OneOf `Match`, `Switch` and `OneOf.Types.None` surface, which the library plans to deprecate. For `MatchCase` and `SwitchCase`, branch order is present then absent for `Option`, success then refusal for typed `Result`, and success, typed refusal (if present), then exception for `Catch`. Success with no value and ordinary absence pass `Unit`, which the branch can ignore.

## Serialization infrastructure

Use named factories and readers for application outcomes. The following hooks are for serializers and proxies, not for normal outcome handling:

- `IMonadValue.CaseIndex`: read the zero-based index of the active case.
- `IMonadValue.Value`: read the active payload or case marker as an object.
- `MonadTypes.IsMonad(Type)`: recognize a supported case-backed monad, including open generic definitions; not plain `Result`.
- `MonadTypes.GetCaseTypes(Type)`: get a closed monad's case types in index order.
- `MonadTypes.Create(Type, int, object?)`: reconstruct a closed monad from a case index and payload.
