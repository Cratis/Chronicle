<!-- cratis-ai-managed: skills/cratis-arc-host-application/references/csharp-callers.md -->
# Gate a C# capability port

Use ASP.NET Core with `Cratis.Arc`. Assign a dedicated group port, configure the listener for it, then install **one** verified-caller configuration. Do not treat an authenticated web principal as a verified capability caller. The following fragments run inside `configureBuilder: arc => { ... }`; person directories, key material and adapters belong to the deployment.

## Select the gate

```csharp
arc.WithCapabilities(o => o.GatedEndpoints = new CapabilityEndpointSelector()
    .ForEndpointMetadata<DispatchCapability>());
```

Import `Cratis.Arc` for the builder extensions and `Cratis.Arc.Capabilities` for gate types. `EndpointGroup` defaults to `capabilities`; the group needs its own port assignment. Normally omit the selector: every request on that port requires verification. Use `ForRoutePattern(pattern)` for an exact route template, not a URL prefix. Metadata and pattern rules form a union; an empty selector is invalid and unresolved routes remain gated. Selection implies routing first; `GateAfterRouting` requests that ordering even for a whole-port gate. `AllowedPrincipalKinds` initially admits `Person` and `DelegatedActor`. For a workload-only group clear the set and add `CapabilityPrincipalKind.ClusterWorkload`. Test both an admitted and an unverified request on the group port.

Only commands, read models and query methods tagged `[EndpointGroup("capabilities")]` (or the configured group name) are exposed on that port; untagged ones are not found there. Setting `EndpointGroups:ServeDefaultGroupOnGroupPorts` also serves the untagged ones on the group port, in addition to their usual ports. Startup fails with `CapabilityEndpointGroupHasNoPort` when the group has no port, and with `CapabilityHostingHasNoCredentialInstallation` when the installation names no resource and environment, the resource has no single receiving audience, no credential verifier is registered, or the installation accepts personal access tokens but no PAT verifier is registered. Cover both failures with host-startup specs.

## Choose one credential installation

- **Signed browser hop:** identify the exact target, supply an application person directory, admit a public P-256 key and enforce replay prevention. `WithTenantHeader(name)` aligns the signed tenant header with ingress. Use `UseNonceStore<TStore>()` for shared replay state across replicas; `UseProcessLocalNonceStore()` is only process-local.

```csharp
arc.WithVerifiedCallers(c => c.ForResource("dispatch", "dispatch-api", "production")
    .UsePersonDirectory<DispatchPeople>()
    .UseSignedForwardedIdentityV2(f => f.WithRealmIssuer(issuer)
        .AddPublicKey(keyId, publicKeyPem).UseNonceStore<SharedNonceStore>()));
```

- **Cluster workloads instead:** `arc.WithVerifiedCallers(c => c.ForResource(resource, audience, environment).UseWorkloadCallers(w => w.WithOptions(new WorkloadCallerOptions { Allowlist = new(entries) })));`. Map exact namespace, service-account name and UID, target resource and environment to a service principal and its scope and permission ceilings. Installation rejects an empty allowlist or missing reviewer-token and CA files. `ApiServer`, `ReviewerTokenPath`, `CaPath` default to the in-cluster Kubernetes API and mounted service-account token and CA. `RequestTimeout` defaults to five seconds, `CacheCapacity` to 1024 and `DeletedPodRejectionLatency` to 30 seconds. Do not compose this installation with PATs or browser forwarding.
- **Personal tokens instead:** reference `Cratis.Arc.PersonalAccessTokens`. Specify a supported format key (`direct`, `studio`, or `stage-` plus the application key), receiving target and directory. The default scope ceiling is empty; allow explicit non-administrative scopes. `MaximumLifetime` defaults to 90 days. Set `ReservedLegacyPrefixes` only to reject retired namespaces. To allow owner revocation by OAuth grant, set `RevocationScope` to a scope of the form `<prefix>:pat-revoke` and keep it out of `AllowedScopes`.

```csharp
arc.WithPersonalAccessTokens(new PatOptions("stage-dispatch") { AllowedScopes = ["dispatch.read"] },
    c => c.ForResource(resource, audience, environment).UsePersonDirectory<DispatchPeople>());
```

Provide production `IPatAuthority`, `IPatPolicy` and `IPatRecoveryEpoch` adapters. For tenant administrator revocation through `IPersonalAccessTokenAdministration.RevokeInTenant`, also provide `IPatTenantAdministrators` and `IPatTenantRevocation`. The fallbacks are unavailable, not permissive. Register exactly one unkeyed implementation per port you provide; one class can serve several ports if registered once for each. A second custom registration for a port (including an instance, factory or different lifetime) or any keyed registration makes the host refuse to start. With no custom registration the host starts but keeps the fallbacks, which refuse issuance and verification. In tests replace a registration (remove, then add) rather than adding another. The check runs when the generic host starts (`ValidateOnStart`), so a `ServiceProvider` built without starting a host skips it. `arc.UseDevelopmentPersonalAccessTokenAdapters()` from `Cratis.Arc.PersonalAccessTokens.Development` is for Development only. If signed browser callers must also issue/use tokens, configure signed forwarding and `AllowPersonalAccessTokenCallers()` inside the PAT callback, not via a second `WithVerifiedCallers` registration. For an MCP endpoint, use `arc.WithMcp()` from `Cratis.Arc.Mcp` and `cratis-arc-expose-mcp-operation` for tool selection.

Owners revoke their own tokens with `IPersonalAccessTokens.Revoke`. An OAuth grant must be non-delegated and carry the configured `RevocationScope`.

## Supply the person directory

`UsePersonDirectory<T>()` takes the application's `ICallerPersonDirectory` (`Cratis.Arc.Identity.Callers`). It maps a verified account to a person the application already knows; a caller without one is refused.

```csharp
public class DispatchPeople(IPeople people) : ICallerPersonDirectory
{
    public async Task<CallerPersonFound> Find(CallerAccountKey accountKey, CancellationToken cancellationToken) =>
        await people.FindId(accountKey.Issuer, accountKey.Subject, cancellationToken) is { } id
            ? CallerPersonFound.Found(new CallerPersonId(id))
            : CallerPersonFound.NotFound();
}
```

`IPeople` stands for the application's own lookup. Return `Found` only for a persisted mapping; never create a person here.

## Read the verified caller

Inject `IVerifiedCallerAccessor` into a command, query or tool and call `GetCurrent()`. Use it instead of claims, headers or tool arguments when the operation depends on who the verified caller is.

```csharp
var resolution = await callers.GetCurrent();
if (resolution.Caller is not { } caller) return Refuse(); // resolution.Refusal says why
```

| `VerifiedCaller` members | Meaning |
| --- | --- |
| `PrincipalKind`, `CredentialKind`, `CredentialId` | Kind of principal and credential, and a non-secret credential identifier. |
| `AccountKey`, `Person`, `Assurance` | The verified account, its person and sign-in assurance; null for service callers. |
| `ServicePrincipal` | The verified workload identity; null for people. |
| `Actor`, `GrantId` | A delegated actor and its grant. The actor does not replace the person. |
| `Client` | Client metadata; a declared label grants nothing. |
| `Resource`, `Environment`, `Tenant`, `Organisation`, `PolicyEpoch` | The bindings that were checked. A tenant binding is not tenant membership. |
| `Scopes`, `Permissions` | Ceilings, not a decision: still authorize the operation. |
| `SenderBinding` | A checked sender binding, or null. |

The result is cached for the request. Outside a request, or without a credential, `Refusal` is `CallerRefusal.NoCredential`; a bearer-shaped credential that no installation accepts gives `NoMatchingSource`. A refusal never falls back to the request's claims. Do not keep a caller for a later request.

## Check a delegation (edge case)

Only when delegated-actor callers must be checked against the application's own grants: register `DelegationBoundary` and exactly one `IDelegationAuthority` (`Cratis.Arc.Identity.Delegation`) as scoped services, then ask before the normal authorization.

```csharp
builder.Services.AddScoped<DelegationBoundary>();
builder.Services.AddScoped<IDelegationAuthority, DispatchGrants>();

// In the operation, with the caller read above:
var request = new DelegationRequest(caller, "loads:read", "dispatch", "production");
if (!await delegation.IsAllowed(request, cancellationToken)) return Refuse();
```

`IDelegationAuthority.IsAllowed(DelegationRequest, CancellationToken)` is the application's grant check; Arc ships no grant store. Take the capability, resource and environment from application policy, never from the request. The boundary answers `false` unless the caller is a `DelegatedActor` with a person, actor and grant, the resource and environment equal the caller's, and the one authority allows it. An authority that throws counts as a refusal. Nothing calls the boundary automatically.

