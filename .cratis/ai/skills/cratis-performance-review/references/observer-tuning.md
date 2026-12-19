<!-- cratis-ai-managed: skills/cratis-performance-review/references/observer-tuning.md -->
# Observer tuning

## Contents

- Delivery size and deadlines
- Concurrency, startup and activation
- Storage and retries
- Monitoring and lifecycle trade-offs

## Delivery size and deadlines

Start with an observed bottleneck: record the path, delivery duration, size,
partition skew, state size and actual gRPC limits. A larger page will not help
if the path hands over few events. `liveDeliveryBudget` defers oversized batches
without moving the cursor; if the handoff is refused Chronicle delivers live.
`maxEventsPerSubscriberCall` applies before paging for background deliveries.
A nonpositive value disables the corresponding event-count limit.

Where a client declares page bounds, Chronicle uses the tighter positive
client and kernel count and byte bounds, so a client bound above a kernel cap
takes effect only after the operator raises that cap. The byte estimate counts event JSON
and, for reducers, recently seen serialized state once per partition in each
page. It does not reserve full wire overhead or unknown states. Measure cold
and growing states and leave margin for envelope, metadata, keys and wire
encoding. An event too large for an empty page is delivered alone. A client
without page delivery receives a partition at a time, not a sequence of capped
pages. Check the background event-count cap for these clients. Neither path
replaces gRPC's send and receive limits.

A reducer page starts from the state written by its preceding page. A failed
or deferred partition stops for the rest of that delivery; successful earlier
pages stay handled. Recovery delivers the remaining events. A deadline that
expires mid-delivery discards the late reply and stops subsequent pages.

`subscriberTimeout` covers the whole delivery, not each page. For inline live
delivery it is clamped to leave five seconds before the larger Orleans response
and system-response timeouts. A shorter positive subscriber timeout wins; if
there is no room for the five-second margin, the clamp is minimally positive.
For background catch-up, replay and recovery there is no such clamp: subscriber
calls have their own one-hour Orleans ceiling. Zero removes the configured
background deadline and disables fencing, but does not remove the one-hour
ceiling or the live clamp.

On a gRPC delivery timeout, Chronicle records the failure without waiting for
the subscriber to drain inline. Retry, catch-up and replay for that partition
wait for the original subscriber activation to drain or for
`abandonedDeliveryHold` to expire after the deadline. A replacement client or
failed barrier call is not proof the original work ended. A positive hold is
at least `subscriberTimeout`; nonpositive disables the hold. Unaffected
partitions can continue. Late replies do not update state; a timeout or hold
expiry is not cancellation of user code or proof its side effects did not run.

## Concurrency, startup and activation

- **`maxConcurrentPartitions`** — effective replay and catch-up step limit is
  the smaller of this and `jobs.maxParallelSteps`; does not throttle inline work.
- **`maxConcurrentCatchUpJobs`** — limits simultaneous catch-up jobs per event
  store namespace. Excess observers wait and retry; nonpositive lifts the gate.
- **`maxConcurrentRegistrations`** — excess gRPC reactor and reducer registrations
  wait per silo before lookups. The permit covers registration, not stream
  lifetime, append or delivery. A disconnect cancels waiting; nonpositive
  disables this gate.
- **`maxConcurrentSubscriptions`** — per-silo gate shared by projection
  subscriptions and failed-partition recovery across stores. Nonpositive
  selects automatic sizing (twice the processors, clamped to 4–16). Recovery
  gets at most half the slots, with a minimum of one, and retries after jitter
  rather than queuing for a slot. Raise only if storage has headroom.
- **`subscriptionReadyTimeout`** — a readiness wait can expire while an event
  store subscription is still able to activate later; not a delivery deadline.

`durableSubscriptions: Release` records subscriptions and frees eligible idle
subscribed observers; `Shadow` records without releasing, and `Off` disables
recording. `dormantAfter` sets the idle period, zero disables release, and
`dormantKinds` narrows eligible kinds. Failed, quarantined, fenced and busy
observers stay resident. A matching append wakes a released observer;
inspection does not. `maxConcurrentWakes` limits simultaneous activations per
silo (nonpositive selects the same automatic sizing as the subscription gate).
A wake resumes in order from the stored cursor; if the gap exceeds
`dormantResumeMaxEvents`, it becomes a catch-up job. `dormantSafetyNet` checks
cursors at jittered intervals for missed wakes; `dormantSafetyNetFullWake` caps
the repeated wake backoff for observers that remain without a live subscription.

## Storage and retries

- **`statePersistenceBatchInterval`** — increase to batch more cursor writes
  when consecutive batches contain nothing subscribed; a crash then re-scans
  more skipped history without handling those skipped events twice.
- **`writeCoalescingInterval`** — maximum delay before persisting handled counts
  and follow-up failure writes. Counts stay exact but can lag. Zero writes
  through and can overload the grain's call queue at replay volume.
- **`maxRetryAttempts`** — limits automatic recovery attempts at one failed
  event before quarantine; zero is unlimited. Advancing to a later failure
  or clearing quarantine starts a fresh retry budget.
- **`backoffDelay`** — initial delay before retry; tune for recovery latency.
- **`exponentialBackoffDelayFactor`** — increase delay between repeated failures.
- **`maximumBackoffDelay`** — cap the delay so transient failures recover in time.
- **`observerRetryOverrides`** — use a fully qualified observer key when a single
  observer needs different retry settings; do not increase global retry load.
- **`quarantineOnFailedPartitionCount`** — stop an observer when enough of its
  partitions have failed; zero disables the count threshold.
- **`quarantineOnFailedPartitionPercentage`** — use a share instead of an
  absolute count when observer populations vary; zero disables the threshold.

## Monitoring and lifecycle trade-offs

- **`watchdogInterval`** — sets the rate of progress, connection and job checks on resident observers.
- **`stallWindow`** — report a stall after this long without progress while matching work waits and the tail advances. Extra tag, source-type or stream-type filters, catch-up, inactivity and disconnects exclude an observer from stall reporting.
- **`maxCatchupRecoveryAttempts`** — bounds watchdog retries of stuck catch-up preparation or recovery after clearing quarantine; nonpositive quarantines on the first retry.
- **`unseenRemovalEnabled`** — allows removal of abandoned client observer records. A returning observer replays from the start; leave disabled if return is expected.
- **`unseenRemovalAfter`** — all namespaces must have been without a client subscriber for this long before a client observer is eligible for removal.
- **`unseenRemovalSweepInterval`** — trade more frequent storage scans for faster cleanup.
- **`unseenRemovalBatchSize`** — limit how many observer records each removal-sweep read inspects.
- **`maxReceiveMessageSize`** — kernel-side inbound gRPC limit in bytes; bound append batches to fit it.
- **`maxSendMessageSize`** — kernel-side outbound gRPC limit in bytes; also check the receiving client's limit before increasing it.
- **`generationPromotion`** — when `features.projectionGenerations` is enabled, choose `OnCatchUp` for automatic promotion after readiness, `Operator` for explicit promotion, `Deployment` for a declaring-client deployment condition, or `Gated` to wait for gate release.
- **`deploymentConditionGracePeriod`** — require the deployment condition to stay satisfied before promotion.
- **`pendingGenerationAlertAfter`** — alert on a long-pending generation instead of treating the extra work as steady state.
