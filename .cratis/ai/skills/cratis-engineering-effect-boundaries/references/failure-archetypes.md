<!-- cratis-ai-managed: skills/cratis-engineering-effect-boundaries/references/failure-archetypes.md -->
# Failure archetypes at effect boundaries

Use the matching row to choose a failure injection. Assert the result at the
boundary, not just a later symptom. Keep the positive case as well so an
operation that always fails cannot pass the specification.

| Boundary | Choose this probe when | Required observation |
| --- | --- | --- |
| Publication | A remote write can conflict or fail after another step succeeds | Inject a conflict or rejection; success requires independently verified publication. Otherwise report failure or the exact incomplete state. For an already-exists or conflict result, verify the published identity and its expected contents or digest before treating it as an idempotent outcome; fail on mismatch or when publication cannot be verified. A status code alone never proves a duplicate. |
| Generator | Some expected outputs can be skipped | Omit or reject one input; reconcile expected and generated artifacts and surface the missing output. An empty input selection cannot prove generation worked. Example: remove a required generator input and reject the stale proxies left from a prior run. |
| Renderer | A fallback can omit or substitute content | Trigger the fallback; assert the caller gets either failure or a typed degraded outcome distinguishing it from complete output. Example: assert the fallback signal when substitute output replaces the real render. |
| Host startup | A dependency or hosted service can fail to start | Make startup throw; assert the host does not report ready. Verify readiness after a clean start as a separate case. Example: fail a hosted service and probe readiness, so a supervisor cannot route to a host whose service failed. |
| Storage | Multiple implementations expose the same operation | Run the same constraint specification against every provider. A provider that cannot honor the operation must fail explicitly, not return an empty success. Example: plant a duplicate key in the shared provider spec so a lax test store that accepts the append is caught. |
| Fan-out | Some writes can succeed while others fail or time out | Fail one target and lose the outcome of another; preserve target identity and distinguish attempted, successful, failed, and indeterminate counts in the result. Example: skip a named repository and inspect the target-level result, so a skipped target left stale is not reported as propagated. |

Names in the examples are illustrative. These are tests to plant, not claims that a current release has the defect.

## Chronicle recovery probes

- **Lost append acknowledgment:** let the first batch commit but drop the reply. Retry with the original keys, content and order; assert every effect exists once. For an unkeyed or partly keyed batch, delay the first write so a correlation lookup misses, and assert recovery does not blindly resend it.
- **Unsettled receipt:** deliver the unsettled outcome with the ordinary retry flag false. Assert the caller looks up or reuses the same effect key and returns the winning response, not a new write or terminal refusal. For a protected no-event decision, invalidate a scope and assert no receipt was stored.
- **Unverifiable content:** when stored content cannot be compared, assert the caller does not accept it as a verified duplicate. Cover known equal and different content separately.
- **Already-started response:** fail request completion after headers have been sent. Assert the caller cannot receive a replacement failure response; on the pre-response path, assert a failed commit replaces the pending success result.

## Backend window parity

When two providers implement the same windowed read, such as
`IEventSequenceStorage.GetWindow` on the MongoDB, SQL and in-memory providers,
prove they return the same events:

- Seed distinguishable events, read through each supported provider, and assert
  the identical ordered IDs for bounded, descending and filtered windows.
- Assert that omitted filters, the unrestricted sentinels (`EventSourceId.Unspecified`,
  `EventSourceType.Unspecified` and `EventSourceType.Default`, `EventStreamType.All`,
  `EventStreamId.Default`) and
  empty type and tag sets all return the same ordered IDs as one another.
- Cover an empty match, bounds that are inclusive in both read directions,
  reversed bounds (an empty window, not an error) and an invalid (zero or
  negative) limit, which is rejected with a named error.
- A provider that does not support an operation rejects it explicitly; a
  successful empty cursor is a lie.
- Run the released contract specification against each provider instead of
  copying its assertions.

An optional output is not a partial failure when the contract calls it optional
and the caller can observe its absence. Do not quietly reclassify an expected
output as optional to make a failing check pass.
