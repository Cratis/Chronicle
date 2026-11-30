---
applyTo: "**/*Grain.cs,**/Grains/**/*.cs"
paths:
  - "**/*Grain.cs"
  - "**/Grains/**/*.cs"
profile: framework
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/orleans.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Orleans conventions

Apply only in Orleans projects. In Chronicle, keep grain interfaces and implementations in `Kernel/Core`; gRPC contracts belong in `Contracts`. Use default aliases for grain interfaces and methods. To support rolling upgrades within a major release, never move or rename a grain interface or class, or change or remove an existing interface method. Follow [Chronicle's grain compatibility guidance](https://github.com/Cratis/Chronicle/blob/main/Documentation/contributing/kernel/grain-interfaces.mdx) for additive changes. Preserve persisted identities when a rename is permitted.

For kernel state, register one keyed storage provider per concern in `StorageProviderExtensions.AddStorageProviders`. Use the `WellKnownGrainStorageProviders` constant in registration and `[PersistentState]`. Wrap providers with the existing resilience pipeline. Use kernel `IStorage`, not database-driver calls; the job providers belong to Choreography and use its `IJobsStorage` instead.

Configure clustering in the host, never the grain. Follow [Choreography's hosting guidance](https://github.com/Cratis/Choreography/blob/main/Documentation/hosting/index.md) when co-hosting a silo. Localhost clustering is the single-silo default; use `CratisChoreographyOptions.Local()` for in-memory storage as well. Use `ClusteringMode.MongoDB` for multi-silo membership, or `Enabled = false` in the hosting options for tests that must run without a silo.

Use **cratis-orleans-jobs** for jobs. Configure durable jobs storage separately from clustering. `AddCratisChoreography` configures in-memory reminders even with durable clustering and enables activity propagation; do not add a second propagation registration. Keep Orleans package versions aligned.
