<!-- cratis-ai-managed: skills/cratis-engineering-effect-boundaries/references/csharp.md -->
# Effect boundaries in C#

## Append outcomes

Use the owning event sequence. When a direct append must survive an ambiguous acknowledgment, assign a stable business-operation key before the first attempt. Names in the example are illustrative; `reservationId` identifies the same reservation across retries.

```csharp
var result = await sequence.AppendOnce(slotId, new SlotReserved(reservationId), new IdempotencyKey($"reserve:{reservationId}"));
```

- `AppendOnce` keys one event; `AppendManyOnce` keys a single-source batch by zero-based position (`IdempotencyKey.ForIndex`). Use `AppendOnceWithNamedTags` or `AppendManyOnceWithNamedTags` when the append also carries named tags.
- `EventForEventSourceId.IdempotencyKey` supplies explicit per-event keys to a multi-source `AppendMany`; set it on every item if the batch will be retried after unknown commitment.
- `IdempotencyKey` takes 1–512 characters. Keep personal data out of keys; they survive erasure. Preserve the original destination, keys, payloads and order on retry.
- `SupportsIdempotentAppends` can test capability before choosing the operation. `IdempotentAppendsNotSupported` refuses unsupported keyed appends, staged keyed events, and mixing keys with receipts; do not fall back unkeyed.
- For events returned from a reactor, delivery-based keys derive from return order; preserve that order and content. When that protection is unavailable, automatically derived keys can be omitted with a warning per reactor; explicit keys are refused instead. Do not rely on that warning as a guarantee of deduplication.
- Check `HasIdempotencyConflicts` even when `IsSuccess` is true. `IdempotencyConflicts` identifies the key, existing position, stored type, requested generation and reason (`Content`, `Generation`, `Unverifiable`). Fail an unresolved conflict; do not rekey to force the write.
- Read `Outcome` for one event or `Outcomes` aligned with `SequenceNumbers` for a batch: `Appended`, `AlreadyAppended` (matched content) or `AlreadyAppendedAfterErasure` (prior write, since erased). `WasAlreadyAppended` (single) and `AllAlreadyAppended` (batch) summarize no-new-write outcomes; first check success and conflicts.
- Check `ConstraintViolations`, `ConcurrencyViolation` (single) or `ConcurrencyViolations` (batch), and `Errors`. A schema violation is in `ConstraintViolations`; `ConcurrencyCheckPerformed` tells whether the requested comparison ran.
- `IsRetryable` and `RetryAfter` describe the transient no-write refusal for `ConstraintIndexUnavailable`. Reattempt the unchanged operation after the suggested delay, with a bound.
- `AppendError.AppendOutcomeUnknown` in `Errors` or `GetAppendErrors()` on the unit is indeterminate. An exception, timeout or disconnect can also be indeterminate. Reconcile, or retry under the original key if the write was fully keyed; a correlation lookup miss is not permission to resend an unkeyed write.
- `WaitForCompletion()` waits for observers, not for an unknown append to resolve. Check success and key conflicts first; inspect timeout and failed partitions separately. If no observer service is available for a real wait, `CannotWaitForObserverCompletion` is not success.

## Prepared-content verification

- `Prepare(event)` captures the store serializer's content, including additional-information providers. Keep this plaintext snapshot only while needed; don't reserialize a reconstructed event.
- `AppendPrepared(sourceId, prepared)` writes the snapshot without rerunning serialization. Use `AppendPrepared<TSource>` or `AppendPreparedThroughEventSource` when writing through a registered event source. Use the same sequence instance for preparation, append and verification. A prepared append does not add duplicate protection.
- `VerifyContent(position, prepared, sourceId)` compares at the known position; pass the optional source to prevent comparing a different source. The position must come from independently established operation identity. This does not compare causation, routing or tags.
- `Equal` confirms the complete stored representation across stored generations, not original request bytes. `Different` proves a mismatch in type or original content. `Unavailable` is inconclusive (for example missing, redacted, erased, revised or unreleasable content, lossy conversion, or a backend that cannot establish equality; SQL reports `Unavailable`). A failed verification call is not equality either.

## Effect receipts

- `OccurrenceContext.EffectKey(name)` identifies the work by occurrence and effect name. Use a stable, distinct name per effect and keep the target namespace stable. The lease fences delivery transitions, not receipt writes; a receipt protects Chronicle writes, not calls to other services.
- `eventStore.Occurrences.GetEffectReceipt(key)` reads the winner, or returns `null` on a miss. Recover the stored outcome and response without issuing another append if only the result is needed.
- `IUnitOfWork.UseEffectReceipt(key, response)` enrolls one key before commit. Omit the response unless a duplicate caller needs it; when supplied it is plaintext JSON capped at 64 KiB UTF-8, so do not include personal data or credentials. Unsupported receipt capability fails closed with `EffectReceiptsNotSupported`.
- Inspect `IUnitOfWork.EffectReceipt` after completion: `Recorded` is a new receipt, `AlreadyRecorded` returns the winner without new events. Read `Receipt` for the winning outcome and response; do not use the losing attempt's response.
- `RecordEffectReceipt(key, new NoEvents())` records an eventless terminal result when no read needs protection. `RecordEffectReceipt(key, refused)` accepts a `Refused` with reasons for a terminal business refusal; it cannot record `Appended` or validate scopes.
- For a no-event decision that still needs protected reads checked, keep the scopes enrolled in the unit, call `UseEffectReceipt`, and commit with no events. The protected receipt and validation are one operation; a failed check records no receipt. With no effective scopes to check, the unit records `NoEvents` without an append.
- `EffectReceiptUnsettled` can appear in append errors without `IsRetryable`, or as a failed receipt-only write. Look up the winner or repeat the original receipted operation with the same effect key. A miss is still indeterminate. Never store a terminal refusal to settle it.

## Request completion

- Register the request unit with `AddUnitOfWork` (also registered by `AddCratisChronicle`). Middleware commits after the downstream pipeline by default; a commit refusal is logged, not returned as a replacement response by default.
- In MVC or Razor Pages, opt into `ChronicleAspNetCoreOptions.UnitOfWork.ReportFailuresBeforeResponseStarts` so the result filter commits a normally completed handler before result execution. Handler short-circuits and handled exceptions observed by its filters roll back. If no handler filter ran, the middleware owns completion unless already claimed. Do not stage events in filters that run after the completion filter (`UnitOfWorkResultFilter.CompletionOrder`).
- For a minimal API, opt the endpoint in with `WithUnitOfWork()`; it commits before returning the handler's result and rolls back and rethrows when the handler throws. Neither adapter takes over an existing claim or buffers a directly written response.
- For custom ownership, get `IUnitOfWorkCompletionOwnershipFeature` from request features and `Claim()` or `TryClaim(...)` before writing. Call the claim's `Commit()` or `Rollback()` and use its `Result`; repetition returns the same result. The middleware never commits for the claimant and rolls back an unfinished claim.
- Inspect `UnitOfWorkCompletionResult.Outcome`: `Committed`, `Failed`, `RolledBack` or `Unknown`. Inspect `ConcurrencyViolations`, `DecisionConflicts`, `ConstraintViolations`, `Errors` and `Exception`; a technical `Unknown` is not a rollback. An explicit unsettled receipt or unknown append error remains indeterminate even if categorized as `Failed`.
- `IUnitOfWorkCompletionFeature.CommitAsync()` is the simpler early-commit option for an unclaimed request when only the completed unit is needed. Inspect `GetConcurrencyViolations()`, `GetConstraintViolations()` and `GetAppendErrors()` on the returned unit before writing. The call that encounters a technical failure rethrows it; do not interpret a subsequent call as confirmation.
- Standard failure reporting maps conflicts to 409, constraints without conflicts to 400, and append errors without violations or a technically unknown adapter commit to 500. Use the correlation ID for reconciliation. Middleware can only substitute problem details when reporting is enabled and the response has not started; for streaming or direct writes, complete and inspect before sending anything.

## Arc command results

`ToCommandResult()` maps append errors to `ExceptionMessages`, constraint and concurrency violations to `ValidationResults`, and preserves the correlation ID. A transient refusal (`IsRetryable`) becomes a retryable command result with the kernel's `RetryAfter` (HTTP 503 with `Retry-After`) unless the append also reported violations. Idempotency-key conflicts are not carried: check them on the original result before mapping. Check the command result's `IsSuccess`, `IsRetryable` and `IsMissingHandler`; never turn a retryable failure into authorization denial or success.
