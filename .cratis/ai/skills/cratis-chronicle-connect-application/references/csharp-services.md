<!-- cratis-ai-managed: skills/cratis-chronicle-connect-application/references/csharp-services.md -->
# C#: what the connected client gives you

## Contents

- Services you can inject
- Everything on the event store
- Who and why: identity, correlation and causation
- Connection failures
- Artifact discovery and registration failures
- Federation management

Names are illustrative.

## Services you can inject

`AddCratisChronicle` (and `AddCratisChronicleClient` on a generic host) registers these. Take the narrowest one a class needs.

| Service | Lifetime | What it is |
| --- | --- | --- |
| `IChronicleClient` | singleton | The connection; opens any store or namespace with `GetEventStore(name, @namespace)` |
| `IEventStore` | scoped | The configured store in the **current namespace**, as the namespace resolver answers for this scope |
| `IEventLog`, `IConstraints`, `IEventTypes`, `IReactors`, `IReducers`, `IProjections`, `IReadModels`, `IDecisionReads`, `IPIIManager`, `IEventSources` | scoped | The same store's parts |

Never hold a scoped service in a singleton: it would pin one tenant's namespace. In a singleton, take `IChronicleClient` and open the store for the namespace in hand. Everything else below is reached through `IEventStore`.

## Everything on the event store

| Member | Purpose | Skill that teaches it |
| --- | --- | --- |
| `EventLog`, `GetEventSequence(id)`, `EventSources`, `UnitOfWorkManager`, `Occurrences`, `Seeding` | Append and read events, transactions, effect receipts, seed data | `cratis-chronicle-record-event` |
| `GetDecisionReads()` | Reads that guard a decision | `cratis-chronicle-protect-decision` |
| `Constraints` | Server-enforced append rules | `cratis-chronicle-constrain-append` |
| `EventTypes` | Registered event types and generations | `cratis-chronicle-evolve-event` |
| `Reactors`, `ReadModelReactors` | Side effects | `cratis-chronicle-react-to-fact` |
| `Reducers` | Folded state | `cratis-chronicle-reduce-state` |
| `Projections`, `ReadModels` | Read models | `cratis-chronicle-project-view` |
| `PII` | Personal-data keys and erasure | `cratis-chronicle-protect-personal-data` |
| `Subscriptions`, `Webhooks`, `ExternalServices` | Cross-store and outbound integration | `cratis-chronicle-publish-contract` |
| `Observers`, `FailedPartitions`, `Jobs` | Runtime state | `cratis-chronicle-inspect-observer` |
| `Registration`, `Discovery`, `GetNamespaces()`, `RemoveNamespace(name)` | Startup outcome and routing | this skill's main reference |
| `Identities` | Rename an actor (below) | here |
| `Patterns` | Mined behavior patterns | [Behavior patterns](csharp-patterns.md) |

`Discovery` reports what the client found before anything was sent: `store.Discovery.CountOf(ArtifactKind.Reactor)` and `OfKind(kind)` (kinds `EventType`, `Constraint`, `Reactor`, `Reducer`, `Projection`, `ReadModel`); Each artifact has `Kind`, `Id` and `ClrType` (`Cratis.Chronicle.Discovery`); `HasRun` is false until discovery has happened. Use it to prove a handler was found; `Registration` then tells whether the kernel accepted it, and `Registration.IdentityDrift` lists artifacts whose identity would silently change (`Kind`, `PreviousId`, `CurrentId`).

## Who and why: identity, correlation and causation

Every appended event records who caused it, the operation it belongs to and the chain that led to it. The client attaches all three; you only supply what it cannot know.

- **Identity (default):** in ASP.NET Core the signed-in user is used: claim `sub` is the subject, `name` the display name, `preferred_username` the user name. Without those the event records `Identity.NotSet`. Outside a request the default is `Identity.System`.
- **Identity for background work:** supply your own provider with `configure: b => b.WithIdentityProvider(provider)`. Derive from `BaseIdentityProvider` (`Cratis.Chronicle.Identities`) and call `provider.SetCurrentIdentity(new Identity(subject, name, userName))` at the start of a job and `ClearCurrentIdentity()` at its end; the value flows with the async call. Pass `OnBehalfOf: otherIdentity` to record delegation.
- **Keep `Subject` stable.** It identifies the actor; `Name` is only for display. When a person's name changes, call `await store.Identities.Rename(subject, newName)`: existing events and read models show the new name because they refer to the identity, not a copy.
- **Correlation:** one ID per logical operation, read from `ICorrelationIdAccessor.Current` (`Cratis.Execution`). To start a new one for a background job, register `new CorrelationIdAccessor()` yourself with `configure: b => b.WithCorrelationIdAccessor(accessor)` and call `accessor.Modify(CorrelationId.New())` at the start of the job; the value flows with the async call.
- **Causation:** an ASP.NET Core request (its route) and an Arc command are recorded for you. For your own unit of work use `using var scope = client.CausationManager.BeginScope("ImportBatch", properties)`; disposing it removes the link. `Add(type, properties)` leaves the link on the chain for every later append in the same flow, so prefer the scope. `properties` is an `IDictionary<string, string>`: never put secrets or personal data in it.
- **Reading who caused an event:** `GetMetadataAt` returns `CausedBy` as a `ResolvedIdentity` (`Subject`, `Name`, `UserName`, `Resolution`, `OnBehalfOf`). The name is looked up at read time, so a rename shows on the next read, also for events appended before it. `OnBehalfOf` is the next link of the chain and is resolved separately. Check `Resolution` (`IdentityResolution` in `Cratis.Chronicle.EventSequences`) before showing a name:

  | `Resolution` | Meaning | `Name` |
  | --- | --- | --- |
  | `Resolved` | The identity exists and has a display name | The current name |
  | `NameUnavailable` | The identity exists but its display name is empty | `null` |
  | `Missing` | The stored identity no longer resolves | `null` |
  | `NotSet` | No identity was recorded | `null` |
  | `System` | Chronicle's own system identity | `null` |

  The read never substitutes the subject for a name it cannot give: choose your own placeholder for a `null` name. A `Resolved` name is whatever was recorded, and that can itself equal the subject, for example when a caller was recorded without a display name, so do not treat `Name` as proof of a human-readable name. `InitiatorType` on the metadata classifies the first link: `Agent` when it acts on behalf of another identity, otherwise `User`; `System` for Chronicle's system identity; `Unknown` when it is missing, not set or the well-known unknown identity. An application's own service identity is **not** `System`: it classifies as `User` or `Agent`, so recognise service identities by their subject, never by display name. `cratis-chronicle-record-event` (`references/csharp-history.md`) owns the metadata read itself.

## Connection failures

The client reconnects by itself. Do not write a reconnect loop; decide only what the failed call should do.

| Exception | Meaning | React |
| --- | --- | --- |
| `ConnectionTimedOut` | No kernel answered within `ConnectTimeout`, which can also happen on the first connection when keep-alive is disabled | Fail the operation; retry later |
| `ConnectionUnavailable` | A connect attempt failed moments ago, so this call fails immediately instead of waiting | Same; do not retry in a tight loop |
| `IncompatibleServerException` | Client and kernel releases do not fit | Align releases; never retry |
| `CallDeadlineExceeded` (`Cratis.Chronicle.Connections`) | A unary call passed its deadline (`DefaultCallDeadline`, 60 s); the kernel may have committed a write | Read state before retrying; retry only keyed or idempotent writes |
| `MissingServerAddress`, `InvalidServerAddress`, `InvalidUserInfo`, `NoSrvRecordsFound` | The connection string is wrong: no host, unparsable host, a `/` or `?` in credentials that is not percent-encoded, or a service-discovery name with no records | Fix configuration |
| `ClientCredentialsRequireTls`, `InsecureTokenEndpoint`, `TokenEndpointDiscoveryFailed` | Client credentials need TLS; a token endpoint or authority must be an absolute `https` URL; the authority exposed no token endpoint | Fix configuration; never fall back to plaintext |
| `CertificateDoesNotExist`, `InvalidCertificateOrPassword`, `CertificateAuthorityDoesNotExist`, `InvalidCertificateAuthority` | A configured certificate file is missing or unreadable | Fix the deployment secret |

With keep-alive enabled, background connection recovery lets the host boot before its kernel; readiness belongs to the health check. Without keep-alive, including the short-lived preset, handle an initial connection timeout. All these exceptions are in `Cratis.Chronicle.Connections`.

## Artifact discovery and registration failures

These are mistakes in the application's own types, not connection problems: fix the code, never retry.

| Exception | Cause | Fix |
| --- | --- | --- |
| `TypeImplementsMultipleProjectionInterfaces` | Discovery found a class implementing `IProjectionFor<>` for more than one read model; the message lists them | One projection class per read model |
| `TypeMustImplementOnlyOneReducer` | Discovery found a class implementing more than one `IReducerFor<>` | One reducer class per read model |
| `VariantReadModelsCannotBeRegisteredExplicitly` | `Projections.Register<T>()` was called for a model-bound variant or a global handler of one, or the callback of `Projections.Register<T>(define)` declares a variant | Let discovery register variants; they are wired together with their siblings |
| `TypeBasedArtifactRegistrationNotSupported` | A custom `IReactors` or `IReducers` implementation was called through a `Type` overload it does not implement: `Register`, `GetStateFor` or `Replay` on either, or `GetHandlerFor` on `IReactors` | Implement the `Type` overloads on the custom registry, or use the built-in one |

Analyzer CHR0057 warns about the first two at build time; treat it as an error.

## Federation management

Federation lets two independently operated kernels exchange public events. Operators normally set it up in the Workbench. The CLI has no federation commands. `cratis-chronicle-deploy-kernel` owns the model and the kernel configuration. The same operations exist on the client for automation:

| Member on `IChronicleClient` | Operations |
| --- | --- |
| `Federation`, connected to the kernel that issues enrollments | `Create(subject, instance)` returns a single-use, expiring `FederationEnrollmentCode` (`Id`, `Code`, `ExpiresAt`); `Revoke(enrollmentId)` also revokes every certificate issued from it; `GetEnrollments()`; `GetIssuedCertificates()` |
| `Federation`, connected to the kernel being enrolled | `Redeem(code)` gives that kernel its certificate without a restart and returns `Identity`, `Serial`, `NotAfter`, `Endpoint` and `AlreadyEnrolled`; redeeming again with the same issuer changes nothing. `GetStatus()` reports the enrollment. `ConfigureDial(eventStore, logicalSource)` after `Redeem` starts the link without `Federation:Dial` configuration or a restart, is remembered across restarts and is idempotent; configuration that enables dialing wins |
| `FederationPolicies`, connected to the kernel that accepts links | `Set(subject, entry)`, `Suspend(subject)`, `Resume(subject)`, `Revoke(subject)`, `RevokeDirection(subject, direction)`, `GetPolicies()`, `GetLinks()`, `GetLink(subject)` |

A policy entry is `new FederationPolicyEntry(FederationDirection.AcceptorOutbound, "dispatch", "production", AllPublic: false, EventTypes: ["parcel-cleared"])`. `Set` governs one direction (`AcceptorOutbound` or `AcceptorInbound`) and leaves the other as it is. `Suspend` refuses the subject's links at once and can be resumed; `RevokeDirection` refuses one direction until it is set again; `Revoke` is **permanent**: the subject needs a new ID to be admitted again. A failed command throws. The code is a one-time secret shown only in the result of `Create`: hand it over out of band and never log it. Every call acts on the kernel the client is connected to and needs administrator rights there.
