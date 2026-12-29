<!-- cratis-ai-managed: skills/cratis-chronicle-deploy-kernel/references/configuration.md -->
# Kernel configuration reference

## Contents

- Where settings come from
- Features
- Observers
- Per-observer retry overrides
- What happens when a definition changes
- Jobs
- Read models
- Events
- Shutdown
- Clustering
- Alerts and telemetry
- Named sinks and graphs
- Memory and back-pressure
- Constraint index repair
- Occurrences, imports and pattern capture
- Federation
- Sections with their own reference

Defaults suit most deployments. Change a setting only for the reason given.
Durations written as plain numbers are seconds.

## Where settings come from

1. Built-in defaults.
2. The file `/app/chronicle.json` in the container (camelCase keys).
3. Environment variables, which override the file.

The environment name of a setting is `Cratis__Chronicle__` followed by its
path, with `__` between segments and a zero-based index for list items. Names
are case-insensitive.

| In `chronicle.json` | Environment variable |
| --- | --- |
| `storage.type` | `Cratis__Chronicle__Storage__Type` |
| `observers.subscriberTimeout` | `Cratis__Chronicle__Observers__SubscriberTimeout` |
| `clients[0].clientId` | `Cratis__Chronicle__Clients__0__ClientId` |

Put structure in the file and secrets (connection strings, passwords, tokens)
in environment variables fed from a secret store. Every node of a cluster must
resolve the same values.

Write settings at the top level of `chronicle.json`:

```json
{
  "storage": { "type": "MongoDB" },
  "observers": { "subscriberTimeout": 60 }
}
```

Never wrap them in `Cratis` and `Chronicle` objects. The kernel places the
file under that path itself, so a wrapped setting binds to nothing and is
ignored without an error or a warning. Each such setting keeps its default or
the value from an environment variable; when a wrapped setting is one the
kernel requires, such as the TLS certificate, startup stops as if it were
missing. The `Cratis__Chronicle__` prefix belongs to environment variables
only.

### Ignored legacy settings

The kernel still accepts two settings from earlier releases and ignores them.
Remove them when you find them.

| Legacy setting | What applies now |
| --- | --- |
| `additiveEventTypeSchemaEvolutionEventStores` | Every event store accepts compatible additions to its event types. The list no longer limits that to the stores it names, and a populated list logs a startup warning. List the stores that must keep strict validation under `strictEventTypeSchemaEventStores`, with the same value on every node |
| `identityProvider.certificate` | The top-level `tls` certificate serves the kernel's token endpoint; see [Network and TLS](network-and-tls.md). The setting logs a startup warning whenever it is present. Remove it and any `Cratis__Chronicle__IdentityProvider__Certificate__*` variables |

## Features

| Setting | Default | Turn it off or on when |
| --- | --- | --- |
| `features.api` | `true` | Off for a kernel that serves gRPC clients only. Also removes the Workbench |
| `features.workbench` | `true` | Off to remove the browser Workbench but keep the API |
| `features.oAuthAuthority` | `true` | Off when an external authority issues every token |
| `features.changesetStorage` | `false` | On to enable changeset storage for projections |

## Observers

These apply to every reactor, reducer, projection and webhook observer the
kernel runs.

| Setting | Default | Change it when |
| --- | --- | --- |
| `observers.subscriberTimeout` | 30 | Handlers legitimately take longer than this to answer a batch. `0` waits up to an hour. The development image uses 5 |
| `observers.maxEventsPerSubscriberCall` | 100 | The most events a client or webhook gets in one call during catch-up, replay and partition recovery. Lower it when those calls are too heavy or time out. Raise it when clients declare larger pages: those paths never hand over more than this per call. `0` or less hands over storage batches as read |
| `observers.maxEventsPerPage` | 1000 | Caps the event count of every page a client reactor or reducer declares, on every path. It never makes a page larger than the path hands over. `0` or less removes the count cap |
| `observers.maxBytesPerSubscriberCall` | 4194304 (4 MiB) | Caps the size of every declared page on every path: event JSON content plus, for a reducer, the states in the page. `0` or less removes it. Keep it below the clients' gRPC receive limit, leaving room for the message envelope and metadata, or raise the clients' limit |
| `observers.liveDeliveryBudget` | 100 | A burst of appends should be handed over in smaller or larger live batches |
| `observers.abandonedDeliveryHold` | 300 | A delivery abandoned by a client should block that partition for a shorter or longer time |
| `observers.maxRetryAttempts` | 10 | Failed partitions should retry more, fewer, or forever (`0`) |
| `observers.backoffDelay` | 1 | The first retry should wait longer |
| `observers.exponentialBackoffDelayFactor` | 2 | Retries should space out faster or slower |
| `observers.maximumBackoffDelay` | 600 | The longest wait between retries should differ |
| `observers.quarantineOnFailedPartitionCount` | 0 (never) | An observer should stop entirely once this many partitions have failed |
| `observers.quarantineOnFailedPartitionPercentage` | 0 (never) | Same, as a share of the observer's partitions (`0.5` is half) |
| `observers.definitionEvolution` | `Automatic` | Who triggers replays after a projection or reducer definition change: `Automatic` applies them, `PartialOnly`/`Manual` turn them into operator recommendations; see below |
| `observers.replayOnDefinitionChange` | `false` | Reactors and webhooks should replay automatically when their definition changes |
| `observers.watchdogInterval` | 60 | Stalled observers and jobs should be detected sooner or later |
| `observers.maxCatchupRecoveryAttempts` | 5 | A catch-up that keeps failing to start should be quarantined sooner or later |
| `observers.maxConcurrentPartitions` | 32 | Replay and catch-up should run fewer steps at once. It does not limit live delivery |
| `observers.fanOutStrategy` | `round-robin` | `round-robin` keeps each partition on one client instance and preserves order. `random` gives that up |

A partition that fails keeps retrying with growing waits until it succeeds or
runs out of attempts; the other partitions of the observer continue. An
attempt that fails at a later event than the previous one made progress and
starts a fresh retry budget. Each failed attempt records a kind:

| Kind | Meaning |
| --- | --- |
| `Handling` | The handler failed. Something is wrong in the handler or its data |
| `Timeout` | The handler did not answer in time. The system was congested or the handler is slow |
| `Disconnected` | The client was gone when the events arrived |
| `Unknown` | Not classified |

Quarantine of a whole observer ends only when an operator clears it, when the
observer is subscribed again (an application client connects, reconnects or
registers a changed definition; for projections also a kernel start), or, for
a webhook, when its recovery probe succeeds. Finishing a replay or a watchdog
check does not end it.

### When deliveries time out

- `subscriberTimeout` bounds one delivery call on every path. When it elapses,
  the batch is recorded as a failed partition of kind `Timeout` and retried with
  the normal backoff.
- It is independent of `clustering.responseTimeout`: subscriber calls carry
  their own one-hour response ceiling. Do not raise `clustering.responseTimeout`
  to fix subscriber timeouts; it affects every cluster call. `0`, or a value
  above one hour, is bounded at one hour with a startup warning, and `0` also
  turns off abandoned-delivery fencing. Live delivery still waits at most five
  seconds less than the Orleans response timeout; a live batch that times out
  is recovered as a failed partition, and recovery waits up to
  `subscriberTimeout`.
- During catch-up, replay and partition recovery, a client or webhook gets at
  most `maxEventsPerSubscriberCall` events per call, and each answered call is
  checkpointed before the next. Fix `Timeout` failures there first: size it so
  events per call × handling time per event stays well below
  `subscriberTimeout`. Raise `subscriberTimeout` only if that is not enough.
- Client page bounds (`[BatchSize]` in C#) split one delivery into pages that
  share that delivery's `subscriberTimeout`, so they do not fix a `Timeout` on
  their own.
- A timeout abandons the wait, not the work. For gRPC reactors and reducers the
  partition stays fenced for up to `abandonedDeliveryHold` after the deadline
  before recovery resends, and late results are discarded. The hold is not
  cancellation: keep external side effects idempotent.

### Removing observers no client uses

A renamed or deleted reactor or reducer keeps its observer, state, failed
partitions and jobs in Chronicle. Set `observers.unseenRemovalEnabled` (default
`false`) to remove client-declared reactors and reducers once no client has
been subscribed to them in any namespace for `observers.unseenRemovalAfter`
(default 7 days; zero or less also means 7 days). Every silo sweeps once per
`observers.unseenRemovalSweepInterval` (default 1 hour).

- A removed observer that comes back registers as new and handles the whole
  history again, so a reactor's side effects repeat. Set the period above the
  longest expected client absence, or leave the feature off.
- Projections, webhooks, event store subscriptions and kernel observers are
  never removed, and a reducer's read-model data is kept.
- An observer is skipped while subscribed, while not disconnected (replaying,
  catching up, quarantined), and while it has failed partitions or unfinished
  jobs. Resolve those first.
- An observer with no recorded last-seen time gets its clock started by the
  first sweep, so it is removed only a full period later.
- Each removal is logged at `Information` and counted in the
  `chronicle.observers.unseen_removed` metric, possibly by more than one silo.

## Per-observer retry overrides

Use `observerRetryOverrides` for an observer that calls a slow or
rate-limited dependency instead of loosening the global settings. Each entry is
keyed by the full observer key `<observer id>#<event store>#<namespace>#<event sequence id>`:

```json
{
  "observerRetryOverrides": {
    "<observer id>#my-store#Default#event-log": {
      "maxRetryAttempts": 3,
      "backoffDelay": 5,
      "exponentialBackoffDelayFactor": 1.5,
      "maximumBackoffDelay": 120
    }
  }
}
```

- Matching is exact and case-sensitive, with no wildcards. An observer id alone
  matches nothing, and an entry that matches nothing is ignored without a
  warning. An observer that runs in several namespaces needs one entry per
  namespace. Get observer ids from `cratis chronicle observers list`.
- `maxRetryAttempts` (`0` = unlimited, not negative), `backoffDelay` (seconds,
  greater than 0), `exponentialBackoffDelayFactor` (finite, at least 1) and
  `maximumBackoffDelay` (seconds, greater than 0). An omitted property inherits
  from `observers`; every other observer setting always comes from `observers`.
- The kernel validates entries at startup and refuses to start on an invalid
  one, including a key without four parts.
- Values are read at startup: restart the kernel to change them, even when
  `chronicle.json` is mounted. Retries already scheduled keep their time.
  Lowering `maxRetryAttempts` does not quarantine partitions that are already
  failing; after a restart, partitions above the new limit are not recovered
  automatically and need manual intervention.
- Webhooks ignore these overrides and use `webhooks.retry`.
- The environment form is
  `Cratis__Chronicle__ObserverRetryOverrides__<key>__MaxRetryAttempts`. Some
  shells and orchestrators reject `#` in variable names; use `chronicle.json`
  then.

## What happens when a definition changes

When an application registers a changed projection or reducer, the kernel
compares it with the stored definition and picks the smallest correct action:

| Classification | When | Effect |
| --- | --- | --- |
| No action | The newly consumed event type has no events yet | Nothing to rebuild |
| Partial replay | A reducer adds event types that only occur after the events it already handled, for each event source | Only the new event types are applied |
| Full replay | A projection adds event types that already have events, or a mapping, key, join, child structure, filter or reducer code changed | The read model is rebuilt from the first event |

`observers.definitionEvolution` decides who triggers it:

| Value | Behaviour | Use when |
| --- | --- | --- |
| `Automatic` | Applies every classification on registration | Default. Rebuilds are cheap enough to run on deploy |
| `PartialOnly` | Applies no-action and partial replays; a full replay becomes a recommendation | Full rebuilds are expensive and must be scheduled |
| `Manual` | Every replay becomes a recommendation | Operators approve all rebuilds |

No-action plans never create recommendations under any policy. Explicit
partition replay of a namespaced observer is not affected by the policy.

For a namespaced projection or a reducer, a recommendation waits until an
operator performs it (Workbench **Recommendations** screen, or
`cratis chronicle recommendations perform`). Until then the read model keeps its
previous shape. Follow the replay job's progress before relying on the rebuilt
read model.

A projection whose read model is shared by namespaces (scope `Global` or
`Both`) is never rebuilt by a definition change. For `Global`, even under
`Automatic`, a required full replay becomes an explanatory recommendation, and
performing it is refused. For `Both` under `Automatic`, the kernel attempts the
replay and refuses it before progress or the shared sink changes; that refused
attempt leaves no recommendation. Under the other policies a `Both`
projection gets an ordinary recommendation, which is refused when performed. There is no supported coordinated rebuild across namespaces. A
refused replay job ends `Failed`; do not keep resuming it. Reactors and webhooks do
not rebuild state; `observers.replayOnDefinitionChange` decides whether they
replay.

## Jobs

Replays, catch-up and other long work run as jobs made of steps.

| Setting | Default | Change it when |
| --- | --- | --- |
| `jobs.maxParallelSteps` | processor threads minus 1, at least 1 | Replays starve live traffic (lower it) or the node has headroom (raise it) |
| `jobs.maxActiveStepsPerJob` | 4 × `jobs.maxParallelSteps` (or its default), at least 32 | A large catch-up holds too much memory (lower it), or short steps leave the parallel slots idle (raise it) |

The effective parallelism is the smaller of `jobs.maxParallelSteps` and
`observers.maxConcurrentPartitions`. `jobs.maxActiveStepsPerJob` is not parallelism: it is how many of one job's steps
are loaded in memory at once. The job starts the next step each time one finishes, and the rest wait in storage.
Raising it adds no parallelism; it only keeps enough steps loaded that short steps do not leave the parallel slots idle.

## Read models

| Setting | Default | Change it when |
| --- | --- | --- |
| `readModels.maxBatchSize` | 500 | Replay writes to the sink should be batched smaller or larger |
| `readModels.replayedVersionsToKeep` | 1 | More or fewer previous versions of a replayed read model should be kept for reverting. `snapshotsToKeep` is an alias |

A replay builds into `replay-<container>`, promotes it when it has caught up,
and renames the previous container to `<container>-<yyyyMMddHHmmss>-<guid8>`
(a revert container). Each completed replay is recorded as an occurrence.

- Retention counts occurrences per event store, namespace and read model, and
  runs only when the next replay of that read model starts (read models owned
  by the kernel use `0` and run it again after promotion). There is no
  age-based, startup or scheduled pass, so up to `replayedVersionsToKeep` + 1
  tracked revert containers can exist, and one for a read model that is never
  replayed again stays. An empty replay creates no revert container but still
  records an occurrence that takes a retention slot, so the previous real
  revert container can be deleted sooner than the count suggests.
- Chronicle never removes a revert container from a replay that ended with
  failed partitions (that replay is not recorded), or a leftover
  `replay-<container>` (only the next replay of that read model clears it;
  never drop it while that read model replays).
- To reclaim untracked revert containers, delete them by hand. List the
  tracked container and revert container names with
  `cratis chronicle read-models occurrences <type>` (or the
  `replayed-read-models` collection on MongoDB, `ReplayedReadModels` table on
  SQL). Delete only a container named `<container>-<yyyyMMddHHmmss>-<guid8>`
  that is not listed. Some SQL databases shorten long table names, so a
  physical name may not match the recorded one: match those tables by hand,
  not by exact name, and keep any you cannot match with certainty. Never
  delete the live container.
- `rollbackWindow` and `maxFollowingRetiredGenerations` belong to projection
  generations and do not affect this retention.

## Events

| Setting | Default | Change it when |
| --- | --- | --- |
| `events.causationPropertyRetention` | `Retain` | `Omit` stops storing the property values of each event's causation chain, when they may carry sensitive data or grow storage |

## Shutdown

| Setting | Default | Change it when |
| --- | --- | --- |
| `shutdown.drainTimeout` | 8 seconds | In-flight work needs longer to finish on stop |

The kernel leaves its cluster in an orderly way on `SIGTERM`. Give the
container a stop grace period comfortably above `shutdown.drainTimeout` plus
`shutdown.hostShutdownReserve` (13 seconds by default; 30 seconds is a sound
floor); a platform that kills after 10 seconds cuts the stop short.

## Clustering

| Setting | Default | Meaning |
| --- | --- | --- |
| `clustering.type` | `Localhost` | `Localhost` is one node. `MongoDB` and `Sql` form a multi-node cluster through the storage database |
| `clustering.clusterId`, `clustering.serviceId` | `chronicle` | Identity of the cluster; identical on every node, different between clusters sharing a database server |
| `clustering.siloPort` | 11111 | Node-to-node port |
| `clustering.gatewayPort` | 30000 | Gateway port |
| `clustering.gatewayEnabled` | `true` | Off when nothing connects through the gateway |
| `clustering.advertisedIP` | detected | The address other nodes should use, when detection picks the wrong interface |
| `clustering.responseTimeout` | 30 seconds | Node-to-node call timeout |
| `clustering.roles.eventSequences`, `clustering.roles.observers` | `true` | `false` makes this node leave itself out when it is the node that places new event sequences or observers. Best-effort only: a node knows just its own roles, so another node can still place that work here. Treat roles as a scheduling hint, never promise that a node will not run the work, and size every node to host any workload |
| `clustering.defunctSiloCleanupPeriod`, `clustering.defunctSiloExpiration` | 1 hour, 3 hours | Cleanup of dead membership entries only |

`Sql` clustering needs PostgreSQL or SQL Server storage; `MongoDB` clustering
needs MongoDB storage. SQLite and in-memory storage are single-node. Two
`Localhost` kernels on the same database do not form a cluster: a single-writer
lease lets only one of them serve. The other stays not ready, or reports
`Standby` with standby on.

### Start-before-stop rollouts of a single node

Run one `Localhost` replica and keep the lease enabled. Some platforms start
the replacement and wait for it to be ready before stopping the old instance:
Azure Container Apps in single-revision mode, Cloud Run, and a one-replica
Kubernetes rolling update with `maxSurge: 1` and `maxUnavailable: 0`. There
the replacement waits for the lease, never becomes ready, and the rollout times
out. Set `clustering.singleWriterLease.standby` to `true`
(`Cratis__Chronicle__Clustering__SingleWriterLease__Standby=true`). It matters
only when the readiness probe (on Cloud Run, the startup probe) targets the
readiness path: `/health` or `/health/ready`, moved by `healthCheckEndpoint`.
Handover on Cloud Run is unverified; test a rollout first. Do not disable the
lease or add a replica to get past the timeout. Platforms that stop the old
instance first (`Recreate`, or `maxSurge: 0`) need no standby. What standby
costs:

- The replacement answers readiness with 200 and the body `Standby` while it
  waits for the lease and until its startup completes, unless another
  readiness check is unhealthy. That 200 does not mean it accepts traffic: it
  processes nothing until it holds the lease and has started, and application traffic gets HTTP 503 with
  `Retry-After` or gRPC `Unavailable`. Clients must retry through the whole
  handover, including the replacement's startup and rehydration, which can
  take minutes on a large store.
- Readiness no longer gates the rollout: the old instance stops before the
  replacement has shown it can start, so a broken release takes the service
  down. Validate images in staging against a copy of production data, and
  keep the previous image or revision ready to redeploy.
- `standbyStartupTimeout` (default 10 minutes) bounds how long readiness
  reports `Standby` after the lease is taken. Past it, readiness reports
  `Unhealthy` (503); startup is not aborted and the kernel keeps the lease. Set it above your longest startup, including
  rehydration of the largest store.
- `acquireTimeout` (default 2 minutes) still bounds the wait for the lease;
  the kernel exits when it expires. Set it to cover the platform's time to stop
  the old instance plus `ttl` (default 30 seconds).

## Alerts and telemetry

`alerts.enabled` (default `true`) raises alert incidents for observer
conditions such as a failing partition; `alerts.conditions.<name>.raiseAfter`
(default 5 minutes) and `.enabled` tune one condition, and
`alerts.excludeObservers` lists observer ids or `*` / `?` patterns to leave
out. Open incidents are also exported as a gauge (`chronicle_alerts_open_incidents`
in Prometheus under the default names). Exporting telemetry and writing alert
rules are taught by the `cratis-observability` skill.

## Named sinks and graphs

Without a `sinks` section, read models are stored through the `storage`
connection and graphs in the `neo4j` server. Add `sinks` when read models or
graphs must live in other servers than the events, or in several. A read model
or graph chooses a named sink in application code; see your language
reference.

| Setting | Meaning |
| --- | --- |
| `sinks.readModels` | Name of the configuration used by read models that name no sink. Empty keeps the `storage` connection |
| `sinks.graphs` | Name of the configuration used by graphs that name no sink. Empty keeps the `neo4j` server |
| `sinks.configurations.<name>.type` | `MongoDB` or `SQL` for read models, `Neo4j` for graphs |
| `connectionDetails` or `connectionDetailsFile` | MongoDB or SQL connection string, inline or from a mounted secret file; set one, not both. The SQL engine is read from the connection string |
| `server` or `serverFile`, `userName`, `passwordSecret` or `passwordFile` | Neo4j bolt URI and credentials. `passwordSecret` is the **name** of the configuration key that holds the password, never the password |
| `databaseMode` | Neo4j: `PerNamespace` (default, one database per event store and namespace) or `Single` (everything in `singleDatabase`, default `neo4j`) |
| `databasePrefix`, `createIfMissing` | Neo4j database name prefix; create a missing database on first use (default `true`) |

The top-level `neo4j` section takes the same Neo4j options for the default
graph server.

```json
{
  "sinks": {
    "graphs": "relations",
    "configurations": {
      "reporting": { "type": "SQL", "connectionDetailsFile": "/secrets/reporting" },
      "relations": { "type": "Neo4j", "server": "bolt://graph.internal.example:7687", "userName": "chronicle", "passwordFile": "/secrets/graph-password" }
    }
  }
}
```

The environment form is
`Cratis__Chronicle__Sinks__Configurations__<name>__Type`.

## Memory and back-pressure

All three are on by default; change them only against a measured problem.

| Section | What it does | Tune when |
| --- | --- | --- |
| `memory` | Work that needs much memory briefly, such as reducing a large read model, reserves from a budget (`budgetPercentOfAvailableMemory`, default 40) and waits up to `maximumWaitSeconds` (120) when it is full | Large reductions exhaust the heap, or wait too long on a generously sized node |
| `registration` | Accepts a projection registration durably, answers at once and applies it in the background (`acceptAsynchronously`). At most `maxConcurrentRegistrations` (4) apply per event store; one that waits longer than `maxQueueAgeSeconds` (20) gets a retryable unavailable answer with a retry-after of `busyRetryAfterSeconds` (5) | Many services reconnect at once after a rollout and registrations time out |
| `overload` | Marks a node degraded on its readiness endpoint and to connected clients when calls queue beyond `maxPendingCalls`, `maxRunningCalls` or `maxOldestPendingCallAgeSeconds`, until it stays under them for `recoverySeconds`. A degraded node stays in service | The degraded report fires on normal load, or too late |

A projection observes nothing until its registration has been applied; it
then receives every event from its own position.

## Constraint index repair

When a constraint-index write fails or runs out of time, the event sequence
repairs the index from the event log; the committed append is not failed.
Until the index is repaired, an append of an event type it governs can
return `ConstraintIndexUnavailable` and write nothing; retry it unchanged.
Keep the defaults unless storage latency calls for a change.

| Setting | Default | Allowed | Trade-off |
| --- | --- | --- | --- |
| `updateAttempts` | 3 | 1–10 | Each retry delays the append; more attempts mean fewer repairs |
| `attemptTimeout` | 1 second | above zero | How long Chronicle waits for one index write. When it does not finish in time, the attempt is cancelled and the wait abandoned, though storage may still complete the write. Lower for fast storage, raise for slow or distant storage |
| `postCommitBudget` | 2 seconds | above zero | Time to update indexes after an append commits; the rest is left to repair |
| `timerTurnBudget` | 2 seconds | at least 500 ms | One timer-driven repair turn; a catch-up turn gets this minus 250 ms |
| `appendRepairBudget` | 5 seconds | at least 500 ms | Added to the append that triggers the repair; more means faster convergence and slower appends |
| `appendRepairInterval` | 5 seconds | not negative | Minimum time between repairs started by appends; zero lets every append repair |
| `poisonThreshold` | 5 | at least 2 | Consecutive identical failures at the same event position before it is settled as poison. Only non-transient failures count, and only in an attempt where another storage call succeeded; lower settles sooner but may settle a failure that would have cleared |

The kernel refuses to start when a value is out of range, and the error names
the setting, for example `ConstraintIndexRepair.UpdateAttempts`. One append
turn can take up to about `timerTurnBudget` + 2 × `attemptTimeout` +
`appendRepairBudget` + 2 × `postCommitBudget` + 4 seconds: 17 seconds with the
defaults. Keep it well below `clustering.responseTimeout` (30 seconds).
Startup does not check the sum; recompute it before changing either.

## Occurrences, imports and pattern capture

| Section | What it controls |
| --- | --- |
| `occurrences` | Durable occurrence delivery, retried independently of observer retries: `maxInFlight`, `maxAttempts`, and the backoff trio `backoffDelay`, `exponentialBackoffDelayFactor`, `maximumBackoffDelay` (seconds); `maxAttempts` 0 never gives up |
| `imports` | Bulk event import sessions: an idle import is abandoned after `stagingRetention` (24 hours); `maxChunkEvents` and `maxChunkBytes` bound one staged chunk, `commitChunkSize` one append on commit |
| `patternDetection` | Pattern capture is on for every namespace (`enabled`). `overrides` turns it on or off per `<event-store>` or `<event-store>/<namespace>`; the namespace entry wins. Events appended while it is off are never captured, so switching it on later leaves a gap |

## Federation

Federation lets separate kernels exchange **public** events across networks.
The consuming kernel dials the producing kernel, so the consumer needs no
inbound port. It is off by default and never uses the main port.

| Setting | Meaning |
| --- | --- |
| `federation.enabled` | Opens the federation listener and runs consumer bindings. `false` stops every link |
| `federation.port` | Listener port, default 35100. Must differ from the main and health ports |
| `federation.certificatePath`, `certificatePasswordPath` | PKCS#12 certificate for the listener and a **file** holding its password. Required for pinned federation; with `federation.hosted.enabled` and no path, the kernel issues its own listener certificate. The main TLS certificate is never reused |
| `federation.grants.<name>` | Producer side: which peer (`clientPin`) may read which `eventStore` and `namespaces`, and either `allPublic` or a list of `eventTypes` |
| `federation.certificates.<name>` | Consumer side: a named client certificate, `path` and `passwordPath` |
| `federation.bindings.<name>` | Consumer side: maps the `logicalSource` name application code uses to an `endpoint` (HTTPS), the peer's `serverPin`, the name of a `clientCertificate`, `remoteEventStore` / `remoteNamespace` and `targetEventStore` / `targetNamespace` |
| `federation.limits` | Per-link batch size, event rate and byte rate |

- A link is one direction. Each side configures its half independently: the
  producer a grant, the consumer a binding.
- Peers are identified by a pin, `sha256:<base64 of the SHA-256 of the
  certificate's public key>`, not by a shared certificate authority. The
  listener requires a client certificate.
- A grant never delivers private event types, whatever it lists, nor any
  event whose schema declares personal-data or `[Encrypted]` properties: the
  producer skips it and moves on. Undeclared personal data is not detected.
- The consumer's `targetEventStore` must have a different name from the
  producer's store: an event whose origin is the receiving store is rejected.
- The kernel refuses to start when federation is enabled without a
  certificate (unless hosted federation issues one) or when the port collides
  with another listener.
- Grants and bindings can also be changed at runtime from the Workbench
  Federation page. A revoked grant no longer authorizes later pulls, but
  another active grant that covers the same peer, store and namespace still
  does. A pull already authorized is not checked again. Runtime
  state wins: configuration only seeds a grant or binding whose name has no
  history yet. Once it has any (its first seeding, a runtime change, removal or
  revocation), editing configuration and restarting changes nothing and never
  brings back a removed or revoked entry; change it at runtime.
- `federation.hosted`, `federation.enrollment` and `federation.dial` serve
  hosted federation, where one kernel is the certificate authority for many
  customer kernels and enrols each with a one-time code instead of a pin. See
  the [option index](kernel-options.md).

## Sections with their own reference

| Section | Reference |
| --- | --- |
| `port`, `tls`, `forwardedHeaders`, `health`, message sizes, `encryptionCertificate` | [Ports, TLS, proxies and health probes](network-and-tls.md) |
| `storage` (including `connectionResolution`), `compliance` | [Storage](storage.md) |
| `authentication`, `clients` | [Authentication](authentication.md) |
| `webhooks`, `externalServices` | [Webhook and external service delivery](webhooks.md) |
| `workbench.basePath` | The `cratis-chronicle-web-workbench` skill |
