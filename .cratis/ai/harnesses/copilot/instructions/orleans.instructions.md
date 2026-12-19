---
applyTo: "**/Kernel/**/*.cs,**/Choreography/**/*.cs,**/Choreography.*/**/*.cs,**/*Grain.cs,**/Grains/**/*.cs"
paths:
  - "**/Kernel/**/*.cs"
  - "**/Choreography/**/*.cs"
  - "**/Choreography.*/**/*.cs"
  - "**/*Grain.cs"
  - "**/Grains/**/*.cs"
profile: framework
audience: engineering
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/orleans.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Orleans conventions

## Grain contracts only grow within a major release

- Never move or rename a grain interface or class, or change or remove an existing interface method, because rolling upgrades run old and new silos side by side; a break needs a major release with a full stop.
- Extend a grain by adding a method, keeping the old one forwarding to it, raising the interface `[Version]` (imported with `using`, not qualified) and regenerating `OrleansContracts.txt`.
- Give a `[GenerateSerializer]` payload type that crosses silos an explicit alias as a string literal of its full name, such as `[Alias("Cratis.Chronicle.Concepts.Auditing.Causation")]`, and keep that string after a permitted CLR rename; the alias, not the CLR name, is its wire identity.
- Keep Chronicle grain interfaces and implementations in `Kernel/Core` and gRPC contracts in `Contracts`.

## Kernel state

- Register each kernel storage provider in `StorageProviderExtensions.AddStorageProviders` with `AddKeyedSingleton(WellKnownGrainStorageProviders.X, CreateResilientStorageFor<TStorage>)`, because only that registration routes it through the resilience pipeline. Give each new kind of state its own constant instead of reusing another concern's key, and bind grain state to it by how the grain holds the state: `[StorageProvider(ProviderName = WellKnownGrainStorageProviders.<Name>)]` on the class for a `Grain<TState>`, and `[PersistentState(nameof(<StateType>), WellKnownGrainStorageProviders.<Name>)]` on each injected `IPersistentState<TState>` constructor parameter. A grain that holds both uses both.
- Reach storage through kernel `IStorage`, never through database driver calls from a grain or a storage provider; the storage backend is chosen behind it. Jobs are the exception: their providers belong to Choreography and take its `IJobsStorage`, registered under Choreography's own `WellKnownGrainStorageProviders.Jobs` and `.JobSteps`.
- Tune storage retries in the `Chronicle:ResilientStorage` configuration section, never with a retry loop in a grain.

## Kernel grain map

- Before adding a grain, extend the one that already owns the concern: `INamespaces`, `IProjectionsManager`, `IReducersManager`, `IReadModelsManager`, `IEventStoreSubscriptionsManager` and `IWebhooks` are one grain per event store, keyed by the event store name.
- Key a grain scoped more narrowly with its key record, never a hand-built string: `EventSequenceKey` for `IEventSequence`, `ObserverKey` for `IObserver`, `ProjectionKey` for `IProjection`, `ReadModelGrainKey` for `IReadModel` and `ReadModelReplayManagerGrainKey` for `IReadModelReplayManager`.

## Hosting, jobs and reminders

- Choose clustering in the host, never in grain code. Run more than one kernel replica only with `MongoDB` or `Sql` clustering (`Cratis__Chronicle__Clustering__Type`) and the same storage and cluster id on every replica, because a second `Localhost` replica on shared storage only waits for the first one's single-writer lease.
- Never copy the kernel's MongoDB reminder setup into a Choreography host, which uses in-memory reminders, and keep `Microsoft.Orleans.Reminders` aligned with `Microsoft.Orleans.Server`.
- Never add a second activity propagation registration after `AddCratisChoreography`, because every call then emits duplicate spans; register host-owned propagation before it.
- Keep job and job-step grain class names distinct within a silo or give each a stable `[GrainType]`, and configure durable jobs storage separately from clustering.

State ownership, communication and hosting choices: `orleans`. Jobs, steps and their storage: `cratis-orleans-jobs`.
