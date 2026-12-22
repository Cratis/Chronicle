---
title: Configure how Cratis Chronicle Server takes in registrations
description: Configure how Chronicle accepts registrations from clients, applies projections in the background, bounds the work and answers a busy kernel.
---
A client registers its artifacts every time it starts or reconnects. Chronicle accepts a projection registration durably, answers at once and applies it in the background, so a busy kernel never makes a client wait for the work behind its registration, and a client that retries does not add to that work.

## Example configuration

```json
{
  "registration": {
    "acceptAsynchronously": true,
    "claimBasedRetirement": false,
    "maxConcurrentRegistrations": 4,
    "maxQueueAgeSeconds": 20,
    "busyRetryAfterSeconds": 5,
    "maxApplyAttempts": 3,
    "applyRetryDelaySeconds": 5
  }
}
```

| Property | Type | Default | Description |
| --- | --- | --- | --- |
| acceptAsynchronously | boolean | true | Accept a projection registration with one write and apply it afterwards. Every [storage provider](storage.mdx) keeps registration intents: MongoDB, SQL and in-memory. Set it to false to apply each registration before answering it. |
| claimBasedRetirement | boolean | false | Store which registrant registered each projection, so a client's full registration can retire projections the same registrant registered before a kernel restart but now omits. While off, a full registration only retires what the same registrant registered since the kernel activated the event store. |
| maxConcurrentRegistrations | number | 4 | How many distinct projection registrations one event store applies at the same time. The rest wait in arrival order. Identical registrations share the one in flight |
| maxQueueAgeSeconds | number | 20 | How long a registration waits for a place before it is answered with a retryable "unavailable" response carrying a `retry-after` trailer, instead of waiting for the 30 second call timeout |
| busyRetryAfterSeconds | number | 5 | The `retry-after` the busy response carries |
| maxApplyAttempts | number | 3 | How many times an accepted registration is applied before it is recorded as failed |
| applyRetryDelaySeconds | number | 5 | Seconds between those attempts. A failing registration waits; the registrations behind it do not |

Watch `cratis.chronicle.registration.pending` and `cratis.chronicle.registration.oldest_pending_age` (see [OpenTelemetry](open-telemetry.md)) to see whether accepted registrations are being applied: an age that keeps growing means the backlog is not draining.

## Counting registrations

`cratis.chronicle.registration.received` counts each client request once, even an empty batch. `definitions_received` counts the definitions in those requests. `outcomes` counts answers by kind and outcome. `duration` measures time to answer, stopping at acknowledgement for deferred projections and at establishment for reactor and reducer handshakes. A phase histogram records only phases that ran, including time spent in a phase that threw.

| Kind | Possible answers |
| --- | --- |
| `event_types` | `applied`, `unchanged`, `refused`, `failed` |
| `constraints` | `applied`, `unchanged`, `refused`, `failed` |
| `read_models` | `applied`, `unchanged`, `refused`, `failed` |
| `projections` | `accepted_pending`, `joined`, `ignored`, `cancelled`, `applied`, `unchanged`, `refused`, `failed` |
| `reactors`, `reducers` | `applied`, `refused`, `failed`, `cancelled` |

For projections, a recent repeat is `ignored`, a full comparison that finds nothing to do is `unchanged`, and retiring orphaned projections counts as `applied`. A projection request that attaches to earlier work is `joined`, not another application. Deferred projection applications record entered phases and `deferred_completions` (`applied` or `failed`) after saving a terminal result, not a second answer to the request. These completion counts are not exactly-once across restarts.

A gap between `received` and `outcomes` can mean requests are still in flight, were lost before the decision, or reached an older silo that does not record the outcome. Compare totals across the participating silos rather than expecting each silo to receive and answer the same calls. Grain calls without a matching client marker are not counted as client requests or outcomes: this excludes kernel and save-path registrations. Event-type validation or authorization that rejects an Arc command before its handler is also excluded.

## What the kernel does

The kernel keeps one *registration intent* for each registrant that registers a full set of projections, and one for each distinct content of a partial registration. An intent holds the content hash, the content, a revision and its state: `Pending`, `Applied` or `Failed`.

- A registration that repeats what was last accepted for the same key changes nothing and touches no downstream grain.
- A newer full set from the same registrant replaces an intent that has not been applied yet.
- One worker per event store applies the pending intents in the order they were accepted. A kernel restart, or the loss of a silo, resumes the intents that were not applied: the worker is restarted when the event store is activated and from the silo supervisor every 30 seconds.
- Event types and constraints are not deferred. Appends depend on them, so registering them still returns after they are stored.
- A projection observes nothing until its registration has been applied; it then receives every event from its own position, in order.

## Asking where a registration is

`GetRegistrationStatus` on the projections service returns `Pending`, `Applied` or `Failed` for a registrant, with the latest and the last applied revision and, for a failure, why it failed. A registration that could not be applied after `maxApplyAttempts` stays `Failed` and is written to the log as an error; registering it again unchanged retries it. The .NET client waits for the status after it registers, with short calls, and throws `ProjectionRegistrationNotApplied` for a failure.

## Upgrading

Enable `registration.claimBasedRetirement` only when the data stores have never held registrant records, or when those records were removed after the last older kernel that could write to them had stopped. Stopping and starting the kernel does not establish that by itself: records from an earlier version stay in the data store. Do not enable it while any older kernel is running, because it can reuse a projection identifier without clearing the old registrant record.

This is a stop-start release for the grain contracts: the kernel adds the `IRegistrationInbox` grain and `IProjectionsManager.RegisterShared` takes a cancellation token. Stop every node, then start the new version. The client gRPC contract only gains `GetRegistrationStatus`; older clients keep working and are answered earlier, and a newer client talking to an older kernel does not wait for a status the kernel cannot give.
