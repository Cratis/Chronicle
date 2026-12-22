<!-- cratis-ai-managed: skills/cratis-arc-host-application/references/csharp-configuration.md -->
# Configure a C# Arc host

## Contents

- Where settings come from
- Core, commands and queries
- JSON serialization
- Request localization
- Routes
- Identity and discovery
- Tenancy
- Read protection
- Well-known endpoints
- Rehearsals
- Start with the symptom

## Where settings come from

| Section | Read by | Holds |
| --- | --- | --- |
| `Cratis:Arc` | `AddCratisArc`, `AddCratis` | `ArcOptions`: everything on this page. |
| `Cratis:Chronicle` | `AddCratis`, `WithChronicle()` | Chronicle client options. Arc only makes the tenant select the event-store namespace. |
| `Cratis:MongoDB` | `WithMongoDB()` | `Server` and `Database` (both required), plus the options in `cratis-arc-connect-storage`. |
| `Cratis:EntityFrameworkCore` | `WithEntityFrameworkCore()` | `ConnectionString`, `AutoDiscoverDbContexts`, `ConnectionResolution`. |

Environment variables replace `:` with `__` (`Cratis__Arc__Tenancy__HttpHeader`); list items take an index (`Cratis__Arc__Query__AllowedWebSocketOrigins__0`). Keys are case-insensitive. The options callback (`configureOptions`, or `configureArcOptions` with `AddCratis`) runs after binding and wins for what it sets. Keep secrets out of committed settings.

Keys below are relative to `Cratis:Arc`.

## Core, commands and queries

| Key | Default | Change it when |
| --- | --- | --- |
| `ExposeExceptionDetails` | `true` only in Development | Never in production. Development is the host environment, or `ASPNETCORE_ENVIRONMENT` then `DOTNET_ENVIRONMENT` without a host. |
| `CorrelationId:HttpHeader` | `X-Correlation-ID` | The gateway uses another correlation header. |
| `Calendar:TimeZone` | `UTC` | Business dates follow a zone; use an IANA id such as `Europe/Oslo`. An unknown id stops the host. |
| `Hosting:ApplicationUrl` | `http://+:5001/` | Self-hosted listener only. Use a loopback URL locally. |
| `Command:MaximumCallerAllowedSeverity` | `Warning` | Callers may allow a different validation severity through. |
| `Command:IgnoreCallerAllowedSeverity` | `false` | The caller's severity header must be ignored. |
| `Query:KeepAliveInterval` | `00:00:30` | A proxy closes idle observable-query connections sooner. Zero or negative disables it. |
| `Query:MaxQueuedEmissionsPerSubscription` | `256` | A slow client should be disconnected earlier or later; it gets a fresh result on reconnect. |
| `Query:SingleRequestSubscribe` | `false` | Server-Sent Events clients behind several replicas should subscribe in the stream's own GET (client `querySingleRequestSubscribe`) instead of instance-affine POSTs. Origins are checked against `AllowedWebSocketOrigins`. |
| `Query:AllowedWebSocketOrigins` | not set (any origin) | Set allowed frontend origins in production. Empty permits same-origin only; `*` permits any origin. Non-browser requests without Origin still pass this check: it is not authentication. |
| `QueryHealth:RequireAuthentication` | unset: anonymous in Development, authenticated elsewhere | The query-health feed needs sign-in in Development too. |
| `QueryHealth:Roles` | not set | Only some roles may read the feed. |

In the options callback use `JsonSerializerOptions` (customize the serializer), `AddJsonTypeInfoResolver(resolver)` (source-generated JSON metadata ahead of Arc's), `Artifacts.Include(assembly)` (opt an assembly's commands and queries in), `IdentityDetailsProvider` (select one provider type when several are discovered) and `ConnectionResolution` (see `cratis-arc-connect-storage`).

For example, these settings behind an HTTPS gateway keep a live-query backlog small and protect operator diagnostics:

```json
{"Cratis":{"Arc":{
  "ExposeExceptionDetails":false,
  "CorrelationId":{"HttpHeader":"X-Request-ID"},
  "Calendar":{"TimeZone":"Europe/Oslo"},
  "Query":{"AllowedWebSocketOrigins":["https://dispatch.example"],"KeepAliveInterval":"00:00:15","MaxQueuedEmissionsPerSubscription":32},
  "QueryHealth":{"Roles":"Operator"},
  "Introspection":{"RequireAuthentication":true,"IdentityDiscovery":false},
  "Command":{"IgnoreCallerAllowedSeverity":true},
  "ReadProtection":{"MaximumMode":"Measure","MeasureSampleRate":"0.25"}
}}}
```

For a cross-assembly query, call `options.Artifacts.Include(typeof(DepotStatus).Assembly)` and inspect `IncludedAssemblies` for explicit inclusions. To bound HTTP request bodies on ASP.NET Core use `builder.WebHost.ConfigureKestrel(k => k.Limits.MaxRequestBodySize = 1_048_576)`; verify oversized requests are rejected at the intended boundary.

## JSON serialization

`JsonSerializerOptions` in the options callback is the serializer for the generated command and query endpoints: add converters or change settings there. Other endpoint kinds have their own options:

| Endpoints | Configure | What Arc does to it |
| --- | --- | --- |
| Generated commands and queries | `options.JsonSerializerOptions` in `AddCratisArc` | Uses it as is. |
| Controllers | MVC's JSON options, after `AddCratisArc` returns: `builder.Services.PostConfigure<Microsoft.AspNetCore.Mvc.JsonOptions>(...)` | Still sets its own naming policy, removes the first `JsonStringEnumConverter` and appends its converters. Use it for other settings such as null omission and number handling. |
| Plain minimal APIs | ASP.NET Core's `ConfigureHttpJsonOptions` | Adds concept converters only; naming, enums and dates stay ASP.NET Core's. |

- `ConfigureHttpJsonOptions` never changes a generated command or query endpoint.
- Configure MVC after `AddCratisArc` returns, not inside its `configureBuilder` callback: settings made there run before Arc's own setup and are overridden.

## Request localization

Arc can pick the UI language per request, so validation messages and other resources come back in the caller's language. It is opt-in: without `Localization`, Arc negotiates nothing and adds no header. The client side is in `cratis-arc-react-bind-slice`, `references/typescript-localization.md`.

```csharp
builder.AddCratisArc(configureOptions: options =>
{
    options.Localization = new()
    {
        SupportedUICultures = ["en", "nb-NO"],
        DefaultUICulture = "en"
    };
});
```

| Key under `Localization` | Default | Meaning |
| --- | --- | --- |
| `SupportedUICultures` | required | Distinct canonical .NET culture names such as `nb-NO`. |
| `DefaultUICulture` | required | Used when no provider selects a culture. Must be one of the supported names. |
| `Providers` | `AcceptLanguage` only | Where the language comes from, in priority order: `QueryString` (`?ui-culture=nb-NO`), `Cookie` (`.AspNetCore.Culture`) and `AcceptLanguage`. An unsupported value falls through to the next provider. |
| `FormattingCulture` | invariant | One fixed culture for number and date formatting in every request. |

- Invalid options stop startup: an empty list, a duplicate, a non-canonical name or a default outside the supported list. A `Providers` list that is set must be non-empty and without duplicates.
- Default: leave `Providers` unset and let `Accept-Language` decide. Set `Providers`, for example `["QueryString", "Cookie", "AcceptLanguage"]`, only when a user must be able to choose a language that differs from the browser's.
- A language tag matches a supported culture exactly, through a supported parent, or through its only supported regional variant: `nb` selects `nb-NO` when that is the only supported `nb` culture.
- The caller's language never selects the formatting culture or a time zone. JSON formats follow the serializer.
- Responses carry `Content-Language`, and `Vary: Accept-Language` when that provider is on. With the cookie provider on, responses are marked as not to be stored by caches.
- Observable-query streams carry the language in the reserved query parameter `_cratisUiCulture`, because browser stream APIs cannot set the header. The Arc client adds it only when the frontend has a language configured. On a stream request a value that exactly names a supported culture wins over the providers; otherwise the providers decide as usual. Do not name a query argument that.
- `UseCratisArc()` installs the middleware ahead of Arc's endpoints. Call `app.UseCratisRequestLocalization()` earlier only when middleware or routes before Arc need the culture; it is not installed twice. The self-hosted listener behaves the same and needs no call.
- One policy per pipeline: do not combine this with `app.UseInvariantCulture()` or ASP.NET Core's `UseRequestLocalization`. Arc throws an `InvalidOperationException` instead of running two policies.
- The selected language is `CultureInfo.CurrentUICulture` while the request runs. Arc restores the previous cultures afterwards and never changes the host-wide defaults. Work started from inside a request can inherit the request's culture: set the culture explicitly in background work whose output language matters.
- Give validation messages as lambdas, so a shared validator resolves them per request and not once:

```csharp
RuleFor(command => command.Name).NotEmpty().WithMessage(_ => ValidationMessages.NameRequired);
```

`ValidationMessages` stands for the application's resource class.

## Routes

Keys are under `GeneratedApis`. The MSBuild properties configure proxy generation and must describe the same routes; they do not configure the running host.

| Key | Default | Matching build property |
| --- | --- | --- |
| `RoutePrefix` | `api` | `CratisProxiesApiPrefix` |
| `SegmentsToSkipForRoute` | `0` | `CratisProxiesSegmentsToSkip` |
| `IncludeCommandNameInRoute` | `true` | Inverse of `CratisProxiesSkipCommandNameInRoute` |
| `IncludeQueryNameInRoute` | `true` | Inverse of `CratisProxiesSkipQueryNameInRoute` |
| `EnableQueryHttpMethod` | `true` | None. Set `false` when infrastructure rejects the HTTP `QUERY` method. |

`EndpointGroups:Ports`, `EndpointGroups:RoutePrefixes` and `EndpointGroups:ServeDefaultGroupOnGroupPorts` (`false`) place groups of endpoints on their own ports or prefixes.

## Identity and discovery

| Key | Default | Change it when |
| --- | --- | --- |
| `TrustForwardedIdentityHeaders` | `false` | A trusted ingress authenticates callers and replaces the identity headers. Required before the header scheme authenticates anyone. |
| `Introspection:Enabled` | `true` | A deployed host needs no command, query and structure catalogs. |
| `Introspection:IdentityDiscovery` | `true` | A deployed host needs no user list, tenant list or identity-details schema. |
| `Introspection:RequireAuthentication` | unset: anonymous in Development, authenticated elsewhere | Rarely. When authentication is required by default but the host cannot enforce it, the discovery endpoints stay unmapped with a warning. |
| `Introspection:Roles` | not set | Only some roles may read discovery; this requires sign-in in every environment. |
| `ForwardedIdentity:Enabled`, `:Audience`, `:Keys` (`KeyId`, `SecretBase64`), `:ClientCertificate:*` | off | The ingress signs the identity it forwards. Once on, unsigned forwards establish no identity. |
| `OnBehalfOf:Enabled`, `:Issuer`, `:Audience`, `:Service`, `:SigningKeys` (`KeyId`, `PublicKeyPem`), `:ClockSkew` (`00:00:30`) | off | Support staff or agents act on behalf of a user and both identities must be kept. |

`Introspection:TrustForwardedIdentityHeaders` also enables header trust; leave both switches off unless the ingress boundary is enforced. Both forwarding modes also need `TrustForwardedIdentityHeaders`. Set `Roles` to a comma-separated list; any listed role suffices.

## Tenancy

| Key | Default |
| --- | --- |
| `Tenancy:ResolverType` | `Header` (`Query`, `Claim`, `Subdomain`, `Fixed`, `Development`) |
| `Tenancy:HttpHeader` | `x-cratis-tenant-id` |
| `Tenancy:QueryParameter` | `tenantId` |
| `Tenancy:ClaimType` | `tenant_id` |
| `Tenancy:BaseDomain` | empty; required for `Subdomain` |
| `Tenancy:FixedTenantId` | `development` |
| `Tenancy:IngressValidatesTenant`, `Tenancy:StrictValidatorMembership`, `Tenancy:RequireDuplicateHeaderPreservation` | `false` |

`DevelopmentTenantId` aliases `FixedTenantId`; set only `FixedTenantId`. The `cratis-arc-isolate-tenant` skill explains each and when to set it.

## Read protection

Runtime policy lives under `Cratis:Arc:ReadProtection`; for each key it wins over the root `ReadProtection` section. Set it through configuration, not the options callback. `MaximumMode` defaults to `On` (no cap) and can only lower the mode declared at build time with `CratisReadProtection`. `RequireGeneratedMetadata` defaults to `true`. `StartupAdmissionCheck` defaults to `Default`. In Measure mode, `MeasureSampleRate` defaults to `0.1`, `MeasureTailTimeout` to `250` ms, `MeasureScanTimeout` to `5000` ms and `MeasureScanLimit` to `500` events.

## Well-known endpoints

| Endpoint | Serves |
| --- | --- |
| `/.cratis/me` | The signed-in caller's identity and details. 401 without a principal, 403 when the details provider refuses entry. |
| `/.cratis/commands`, `/.cratis/queries`, `/.cratis/structure` | Discovery catalogs (`Introspection:Enabled`). |
| `/.cratis/users`, `/.cratis/tenants`, `/.cratis/identity-details/schema` | Development rosters and the details schema (`Introspection:IdentityDiscovery`). |
| `/.cratis/queries/health` | Query-health feed (`QueryHealth:*`). |
| `/.cratis/queries/ws`, `/.cratis/queries/sse` (+ `/subscribe`, `/unsubscribe`) | Shared observable-query transports used by the frontend. |
| `/.cratis/event-model/` | Event-model viewer, when mapped. |

A catalog lists every included operation to whoever may read it; discovery access is separate from permission to execute.

## Rehearsals

A rehearsal is a stage inside the production deployment that an authorized request selects (`x-cratis-rehearsal`). Declare it in `AddCratisArc`'s `configureBuilder` callback with `arc.WithRehearsal("Staging", r => r.AvailableFor<Rehearsers>().Authorize("RehearsalUsers").Grants("Preview"))`. Outside Development, direct selection requires `Switching:AllowRehearsalSwitching` set to `true` and a caller who passes the rehearsal's access checks. A rehearsal with neither an availability check nor an authorization policy is not selectable through those checks. With forwarded identity enabled, Arc requires verified rehearsal proof instead of trusting the request header.

Its configuration lives at `rehearsals:<Name>:<key>` and falls back to production key by key. An integration that talks to another system in a rehearsal (a partner's sandbox) must read it per rehearsal, or a rehearsal request reaches production:

- Options: `builder.Services.AddRehearsalOptions<PartnerApiOptions>("PartnerApi")`, read through `IRehearsalOptions<T>.Current`. `IOptions<T>` stays production.
- A client holding its configuration: `builder.Services.AddPerRehearsal("PartnerApi", (services, section) => new PartnerClient(section["BaseUrl"]!))` creates one instance per rehearsal; resolving `PartnerClient` gives the current rehearsal's. A reactor handling a rehearsal's event uses `IRehearsalInstances<PartnerClient>`.
- Raw values: `IRehearsalConfiguration`.

## Start with the symptom

- **Build succeeds but no proxies appear:** check `CratisProxiesOutputPath` (empty means generation is off) and `CratisProxiesSkip`.
- **Generated requests return 404:** compare the generated route with the running endpoint and the four matching settings above; then check discovery with `/.cratis/queries` or `/.cratis/commands`.
- **Requests go to the wrong path behind a gateway:** in React, use `apiBasePath` for the deployment prefix, not the `/api` already in the proxy route. Match the path the ingress sends to the host. When the ingress keeps the prefix, call `app.UsePathBase("/workbench")` before `app.UseCratisArc()` (the self-hosted `ArcApplication` has the same `UsePathBase`), and give the frontend router the same base. When the ingress strips the prefix, the host needs no path base; the frontend still does.
- **Everyone is anonymous with `AddCratis()`:** the header scheme ignores forwarded identity until `TrustForwardedIdentityHeaders` is on; startup logs a warning naming the setting.
- **Discovery returns 404 or challenges:** check which introspection switches are on and what authentication and roles they require. Outside Development the host needs an authentication mechanism or the endpoints are not mapped.
- **The query-health feed refuses access:** check `QueryHealth:RequireAuthentication` and `QueryHealth:Roles`, not the discovery settings.
- **Observable queries disconnect while idle:** compare `Query:KeepAliveInterval` with the proxy's idle timeout.
- **Startup rejects the time zone:** use an IANA id for `Calendar:TimeZone`.
- **Startup fails naming MongoDB `Server` or `Database`:** both are required once `WithMongoDB()` is called; check that the values reach the host.
- **Self-hosted host fails resolving `IActionDescriptorCollectionProvider`:** the project references `Cratis.Arc`; use `Cratis.Arc.Core` alone.
- **A setting has no effect:** check the key and its provider, then look for an options callback overriding it. For read protection, check the namespaced runtime key and the compiled mode separately.
