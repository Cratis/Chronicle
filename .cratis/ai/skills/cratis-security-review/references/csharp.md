<!-- cratis-ai-managed: skills/cratis-security-review/references/csharp.md -->
# Security review in C#

## Contents

- Event log and personal data
- Identity and authentication
- Authorization
- Tenant isolation
- Exposure surfaces and host settings
- Dependencies and serialization
- Not supported in this SDK

This reference gives the C# spelling of each control in the security catalog. Host options are `ArcOptions` properties, bound from the `Cratis:Arc` configuration section (for example `Cratis:Arc:Introspection:Roles`). Type names in the examples are illustrative.

## Event log and personal data

Causation captures readable public instance command properties (not indexers), using camel-cased keys, concept values and string rendering, including serialization of complex values. Text beyond 1,024 characters is cut and marked with an ellipsis. Null or unreadable values, reserved metadata names, personal data, and values with uncertain sensitivity are omitted. `[NotAudited]` excludes a command type’s inputs or a marked property, matching constructor parameter or property type. Do not assume a complex value is recursively sanitized; exclude the containing property when it carries secrets.

```csharp
[NotAudited, Encrypted]
public record PartnerApiKey(string Value) : ConceptAs<string>(Value);

[PII("Reach the customer about a delivery")]
public record PhoneNumber(string Value) : ConceptAs<string>(Value);
```

| Control | C# spelling |
| --- | --- |
| Not-audited | `[NotAudited]` (`Cratis.Arc.Chronicle.Commands`) on the command type, property, matching constructor parameter, or the declared property type. |
| Secret-name analyzer | `ARCCHR0009`: a likely secret command value lacks audit exclusion. |
| Personal data | `[PII("details")]` on a property, parameter or concept type. `SpecialCategory` and `Criminal` classify the data; `OperationalSecret = true` only classifies a personal value that is also a secret; never add `[Encrypted]` to it. |
| Subject | `[Subject]` on an event property or parameter, an event implementing `ICanProvideSubject`, or the `subject` argument of an append. |
| Encrypted | `[Encrypted]` (subject scope), `[Encrypted(EncryptionScope.Namespace)]` or `[Encrypted(EncryptionScope.Global)]`, with optional details. |
| Key erasure | `eventStore.PII.DeleteEncryptionKeyFor(identifier)`; `eventStore.PII.AllowNewEncryptionKeyFor(identifier)` permits new writes after erasure. |
| Redaction | `eventLog.Redact(sequenceNumber, reason)`, or `eventLog.Redact(eventSourceId, reason, eventTypes)` for a source's events. |
| Marker-misuse analyzers | `CHR0026` key or subject on an event-source id; `CHR0034` personal data on an event-source id; `CHR0052` encrypted on an event-source id; `CHR0053` personal data and encrypted combined; `CHR0035` reserved subject property name; `CHR0043` key redirection carrying personal data; `CHR0046` key redirection in a passive projection. |
| Decision protection | MSBuild property `<CratisReadProtection>` per project, and the operational ceiling `Cratis:Arc:ReadProtection:MaximumMode` (`Off`, `Measure`, `On`). Adopt `Measure`, then `On`. Read-protection settings are read from configuration only; assigning them in code is ignored. |

## Identity and authentication

| Control | C# spelling and default |
| --- | --- |
| Forwarded-identity header trust | `TrustForwardedIdentityHeaders`; `false` by default, so the headers authenticate nobody. |
| Signed forwarded identity v1 | `ForwardedIdentity`: `Enabled`, `Audience`, `Keys`, `ClientCertificate`. Replay prevention is process-local. Do not equate optional v1 certificate checking with the v2 requirement. |
| On-behalf delegation | `OnBehalfOf`: `Enabled`, `Issuer`, `Audience`, `Service`, `SigningKeys`, `ClockSkew`; independent process-local assertion replay checking. This is not a verified browser credential. |
| Required scope | `[RequiresScope("scope")]` on a command, query type or method; repeatable; method and type declarations combine. |
| Approval | `[RequiresApproval]` on a command type; inherited by derived commands. |
| Identity endpoint | `/.cratis/me`, served from an `IProvideIdentityDetails` implementation (or `IdentityDetailsProvider`). Arc’s browser `IdentityProvider.clearCache()` clears display identity on logout. The legacy cookie fallback is only for 404, not 401 or 403. |
| Development tenancy | `UseDevelopmentTenancy()` on the options, only in Development. A `FixedTenantIdResolver` with `Tenancy.FixedTenantId` is valid in production for a deployment-level tenant constant. |
| System actor | `ISystemExecution.AsSystem(roles)` or `ISystemExecution.As(principal)`, each returning a scope to dispose; `[ExecuteCommandsAsSystem(roles)]` on a reactor class. |

### Verified caller installation

- **Gate the endpoint:** Use `WithCapabilities` and assign its endpoint group a port. Check `GatedEndpoints` if the gate selects routes or endpoint metadata instead of the whole group. A web principal alone does not pass this gate.
- **Signed v2 browser hop:** Install `WithVerifiedCallers` once with `ForResource(resource, audience, environment)`, `UsePersonDirectory<T>()` and `UseSignedForwardedIdentityV2`. Configure `WithRealmIssuer`, `AddPublicKey` with public P-256 material and `WithTenantHeader` if the signed tenant header differs. The immediate TLS peer must present an admitted client certificate; an envelope alone is insufficient.
- **Nonce store:** Select `UseNonceStore<TStore>()` with atomic, shared reservations for replicas; it must fail closed on unavailability. `UseProcessLocalNonceStore()` is a single-process development choice. No default is selected. Neither setting changes v1 or on-behalf replay behavior.
- **PATs:** Use `WithPersonalAccessTokens` instead of a second `WithVerifiedCallers` installation. Review `PatOptions.ResourceKey`, `AllowedScopes` and `MaximumLifetime`; require authoritative `IPatAuthority`, `IPatPolicy` and `IPatRecoveryEpoch` adapters. Store only one-way verifiers; test revocation with warmed callers and restoration without valid independent recovery evidence. If browser sessions also issue PATs, configure signed v2 and `AllowPersonalAccessTokenCallers()` in the same callback. Development adapters are not production adapters.
- **Workloads:** Use `UseWorkloadCallers` inside the one verified-caller installation, not alongside browser or PAT admission. Use a workload-only `AllowedPrincipalKinds` gate. Verify TokenReview trust, service-account namespace/name/UID, resource and environment allowlist, scope and permission ceilings, and the deleted-pod rejection window.
- See Select the gate and Choose one credential installation in `cratis-arc-host-application` for the full setup. Delegated product access still needs server-owned authorization of the represented account, actor, target, bounds and revocation state.

## Authorization

| Control | C# spelling |
| --- | --- |
| Authenticated, roles, policy | `[Authorize]`, `[Authorize(Policy = "name")]`, `[Roles(nameof(...))]` (`Cratis.Arc.Authorization`) on a type or method. `[Authorize]` also takes `Roles` and `AuthenticationSchemes`. |
| Anonymous | `[AllowAnonymous]`. |
| Policy | `IAuthorizationPolicy.IsAuthorized(context, cancellationToken)`. |
| Fallback for undeclared operations | `IFallbackAuthorizationEvaluator`. |
| Resource-aware filters | `IAuthorizationCommandFilter`, `IAuthorizationQueryFilter`. |
| Emission guard | `IGuardObservableQueryEmission.Guard(context)` returning `ObservableQueryEmissionVerdict.Allow`, `Suppress` or `DenyAndTerminate`. |
| Analyzers | `ARC0011` role given as a string literal instead of `nameof`; `ARC0019` `[AllowAnonymous]` beside `[Authorize]` or `[Roles]`; `ARC0020` ASP.NET Core authorization attribute without the ASP.NET Core integration; `ARC0021` authentication scheme without the ASP.NET Core host. |

Test guest policies with a host `FallbackPolicy` requiring an authenticated user. Use only `AddArcAuthorizationPolicy<T>(name, evaluatesAnonymous: true)` policies and/or ASP.NET policies opted in with `AddArcAnonymousAspNetAuthorizationPolicy`, without roles or schemes. Test ordinary, mixed and denied policy paths as well as guest success.

## Tenant isolation

| Control | C# spelling and default |
| --- | --- |
| Resolution | `Tenancy`: `ResolverType`, `HttpHeader`, `QueryParameter`, `ClaimType`, `BaseDomain`, `FixedTenantId`. |
| Membership | Implement `ITenantMembership.IsMember(principal, tenantId)` and register it explicitly, e.g. `builder.Services.AddScoped<ITenantMembership, YourMembership>()`. Convention-based registration does not supply the hook; with none registered, tenant selection alone succeeds and nothing is checked. It must be synchronous with no I/O (load grants into trusted claims during authentication); every registered implementation must allow the tenant; the unset tenant is checked too. |
| Strict denial | `Tenancy.StrictValidatorMembership = true` makes a `TenantMembershipDenied` thrown in any validator reject as unauthorized. Off by default; turn it on for multi-tenant hosts. |
| Ingress-validated tenant | `Tenancy.IngressValidatesTenant` only silences the startup warning; it changes no request handling. |
| Duplicate headers | `Tenancy.RequireDuplicateHeaderPreservation` refuses hosts that cannot preserve duplicate header values for header or subdomain tenancy. |

## Exposure surfaces and host settings

| Control | C# spelling and default |
| --- | --- |
| Discovery | `Introspection.Enabled` (catalogs), `Introspection.IdentityDiscovery` (users, tenants, identity schema), `Introspection.RequireAuthentication`, `Introspection.Roles`. Unset authentication is anonymous in Development and required elsewhere; a host with no way to authenticate leaves discovery unmapped outside Development. |
| Exclude from discovery | `[ExcludeFromDiscovery]` on a type or method. |
| Opt-in artifacts and groups | `[assembly: ArtifactsRequireOptIn]`; `[EndpointGroup("name")]`; `EndpointGroups.Ports`, `RoutePrefixes`, `ServeDefaultGroupOnGroupPorts`. |
| Explicit-query read models | `[ReadModel(RequireQueryAttribute = true)]`, then `[Query]` on each exposed method. |
| Query health | `QueryHealth.RequireAuthentication` (unset: anonymous in Development, required elsewhere) and `QueryHealth.Roles`. |
| Event-model viewer | `EventModelViewerOptions`: `Enabled`, `RequireAuthorization`, `AuthorizationPolicy`. Unset maps it only in a debug build running in Development. |
| Exception details | `ExposeExceptionDetails`; follows the Development default unless set. Leave it `false`. |
| Live-query origins | `Query.AllowedWebSocketOrigins`; unset accepts any browser origin. |
| Caller validation severity | `Command.MaximumCallerAllowedSeverity` (Warning), `Command.IgnoreCallerAllowedSeverity`; `[AllowCallerValidationSeverity(maximum)]` on a command; `[BlockOnValidationSeverity(severity)]` on a command or assembly. |
| MCP installation | `WithMcp` and `MapArcMcp` with capability hosting and verified callers. Audit tool registration, gate placement and `IMcpToolAuthorizer`; see `cratis-arc-expose-mcp-operation`. |
| MCP profile | `McpOptions.Profile`: `PatOnly` by default; `OAuthOnly` or `Combined` only when the host installs matching verification. |
| MCP resource | For OAuth admission, `PublicOrigin`, `Resource` equal to that origin plus `Path`, and `AuthorizationServers` identify the protected resource. Verify published `ScopesSupported`, enforced `ReadScope`, `WriteScope`, `WriteScopes`, and `AllowedOrigins`. |
| MCP exclusive tools | `ExclusiveTools` stays enabled to serve the Arc catalog. Disabling it replaces the catalog with server-registered tools; review those tools and their authorization independently. |
| Storage command-body logging | MongoDB `LogCommandBodies`; keep it off. |

## Dependencies and serialization

- No `BinaryFormatter`, and no `XmlSerializer` or `DataContractSerializer` whose target type comes from input.
- Newtonsoft.Json keeps `TypeNameHandling.None`; any other value lets the payload name the type to create.
- `System.Text.Json` polymorphism lists its derived types explicitly (`[JsonDerivedType]` or a resolver over a fixed set).
- No `Type.GetType`, `Assembly.Load` or `Activator.CreateInstance` on a caller-supplied name.
- `dotnet list package --vulnerable --include-transitive` reports no high-severity advisory for changed dependencies.

## Not supported in this SDK

- Required tenant as a switch: reject `TenantId.NotSet` in your `ITenantMembership` instead.
