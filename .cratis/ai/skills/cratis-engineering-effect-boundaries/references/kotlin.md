<!-- cratis-ai-managed: skills/cratis-engineering-effect-boundaries/references/kotlin.md -->
# Effect boundaries in Kotlin

## Append outcomes

Use the event sequence in a coroutine. Names in the example are illustrative.

```kotlin
val result = sequence.append(slotId, SlotReserved(reservationId))
```

- Read `isSuccess`, `constraintViolations`, nullable `concurrencyViolation` and `errors` (`AppendError.message`). For `appendMany`, check every `AppendResult`; batch-level failures can appear in every entry, not as independent writes. Do not treat `sequenceNumberValue` alone as proof of success.
- Treat schema and other constraints as rejections to correct, and reconsider a concurrency rejection from fresh state. Treat `AppendOutcomeUnknown`, an unclassified infrastructure failure or an ambiguous transport failure as indeterminate; do not infer noncommit from a lookup miss.

Not supported in this SDK: keyed appends, effect receipts, prepared-content verification and append-result observer waits — delegate required guarantees to the owning service or verify the particular observer effect separately. The append result does not expose the retry flag or concurrency-check-performed field. Do not blindly resend to compensate for a missing result. The shared request completion adapters are for ASP.NET Core; complete and inspect the write before responding from the JVM service.
