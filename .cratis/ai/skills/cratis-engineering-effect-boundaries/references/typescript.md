<!-- cratis-ai-managed: skills/cratis-engineering-effect-boundaries/references/typescript.md -->
# Effect boundaries in TypeScript

## Append outcomes

Use the server-side event sequence. Names in the example are illustrative.

```typescript
const result = await sequence.append(slotId, new SlotReserved(reservationId));
```

- Read `isSuccess`, `constraintViolations`, optional `concurrencyViolation` and `errors`; each append error has `message`. Check every result from `appendMany` before reporting a batch success. The batch's violations can be repeated across returned results; do not count them as separate writes.
- A schema, constraint or concurrency rejection calls for correction or a fresh decision. `AppendOutcomeUnknown` in the errors, an unclassified infrastructure failure or an ambiguous transport failure leaves commitment unknown. A lookup can help confirm commitment, but a miss is not proof of noncommit.
- After confirming the append, call `result.waitForCompletion()` when the consumer needs observer processing. Inspect `isSuccess` and `failedPartitions`; a timeout or cancellation can reject the promise. Use a numeric timeout in milliseconds or `WaitForCompletionOptions` with `timeoutMs` and/or `signal` when the caller needs a custom budget or cancellation. Waiting on an unsuccessful append returns a trivial success, not write or processing evidence.

Keyed appends (`appendOnce`, `appendManyOnce`) and prepared-content verification (`prepare`, `appendPrepared`, `verifyContent`) are available; keep the key stable across retries, and remember that `equal` does not prove which attempt wrote the position. Effect receipts are not supported in this SDK: delegate that guarantee to the owning service if required. For a direct unkeyed attempt, reconcile ambiguous commitment without blind retry. The append result does not expose the retry flag or concurrency-check-performed field; do not infer them from success or a generic failure. The shared request completion adapters are for ASP.NET Core; commit and inspect before sending a response in the Node server.
