<!-- cratis-ai-managed: skills/cratis-platform-upgrade-application/references/csharp.md -->
# Upgrade Cratis packages in a .NET application

## Contents

- Supported runtimes
- Keep versions in one place
- Raise the packages
- Arc defaults that changed
- Secure defaults
- Read protection
- Generated identifiers
- MCP
- Verify

Names and paths in examples are illustrative.

## Supported runtimes

The current Arc, Chronicle, Fundamentals and Specifications packages target .NET 10 and .NET 11. They do not support .NET 8 or .NET 9: an application on an older runtime moves its runtime first, verifies, and upgrades Cratis in a second change. A new scaffold targets .NET 11, and the `cratis` CLI installed as a .NET tool needs the .NET 11 runtime together with the ASP.NET Core runtime of the same version.

## Keep versions in one place

Default: central package management in `Directory.Packages.props`, with transitive pinning, so every project in the solution moves together and a central version also applies to a package that only arrives transitively. Such a pin can raise a package. It cannot lower one below what another package requires: restore reports a downgrade instead.

```xml
<Project>
  <PropertyGroup>
    <ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally>
    <CentralPackageTransitivePinningEnabled>true</CentralPackageTransitivePinningEnabled>
  </PropertyGroup>
  <ItemGroup>
    <PackageVersion Include="Cratis" Version="{arc-release}" />
    <PackageVersion Include="Cratis.Arc.MongoDB" Version="{arc-release}" />
    <PackageVersion Include="Cratis.Chronicle.Testing" Version="{chronicle-release}" />
    <PackageVersion Include="Cratis.Specifications.XUnit.v3" Version="{specifications-release}" />
  </ItemGroup>
</Project>
```

Replace each `{...}` placeholder with a concrete version; never leave a floating one. A `cratis` scaffold already has `Directory.Packages.props` with major ranges (`25.*`): set concrete versions and remove `CentralPackageFloatingVersionsEnabled`. Elsewhere, check the `.csproj` for a version a failed step left floating.

## Raise the packages

Packages form groups that share one release number. Raise a whole group or none of it:

| Group | Packages |
| --- | --- |
| Arc | `Cratis`, `Cratis.Testing`, `Cratis.Arc` and every `Cratis.Arc.*` |
| Chronicle | Every `Cratis.Chronicle.*`, and `Cratis.Chronicle` itself |
| Fundamentals | `Cratis.Fundamentals` and the packages released with it |
| Specifications | `Cratis.Specifications` and its adapter package |

1. Raise the Arc group. `Cratis` brings Arc, the Chronicle client with its ASP.NET Core integration, Swagger and the proxy generator, in versions that fit each other.
2. Put the Chronicle packages you reference directly (testing, Aspire) on the Chronicle client release that `Cratis` brings. That pair is the default. To use another Chronicle release, read the declared dependencies of both `Cratis` and the Chronicle package (Chronicle's testing package declares its own Arc requirement), go below neither, and verify the scenarios afterwards. A pin below a version the graph requires makes restore report a downgrade.
3. Raise the remaining groups.
4. `dotnet restore`, then `dotnet build` the solution. Read the resolved Chronicle client version from the restore result: it decides which kernel the application may meet (kernel order in the skill's default path).

`dotnet list package --outdated` shows what is behind; it does not know the groups, so do not take its list one package at a time.

## Arc defaults that changed

Arc's upgrade notes are organised by what the application relies on. Check each row; skip the rows that do not apply.

| The application relies on | What changed | Section |
| --- | --- | --- |
| Identity from forwarded headers set by an ingress, or anonymous access to discovery endpoints on a deployed host | Forwarded identity headers are not trusted, and discovery requires authentication outside development | Secure defaults |
| Commands, validators or `Provide` that take a read model, without a declared read-protection mode | Read protection is on, with strict key coverage | Read protection |
| Identifiers created inside `Handle`, or the removed identity-source API in command specs | Generation moves to a server-owned `Handle` parameter that specs pin by name | Generated identifiers |
| Arc's MCP endpoint | Renamed APIs, and the capabilities port is gated without extra configuration | MCP |

## Secure defaults

- **Forwarded identity headers.** The host ignores the forwarded identity headers until it is told to trust them. Without trust they authenticate nobody: endpoints that need a user answer 401 unless another authentication scheme authenticates the caller. An ASP.NET Core host that registers the forwarded-identity handler logs a warning at every startup that names the setting. First confirm that every request reaches the host through an ingress that strips caller-supplied identity headers and sets its own; only then set `Cratis:Arc:TrustForwardedIdentityHeaders` to `true`. If the host is reachable without that ingress, leave it off and configure an authentication scheme that validates the caller. The setting and the ingress are in `cratis-arc-host-application`, `references/csharp-identity.md`, and `cratis-authproxy-configure`.
- **Discovery endpoints** (the command and query catalogs and identity discovery; not command or query invocation and not `/.cratis/me`). In development they stay anonymous. Outside development an anonymous request gets 401; when the host has no way to authenticate callers the endpoints are not mapped at all and answer 404. Default: leave the setting unset and make deployed tools authenticate. If no deployed tool reads discovery, turn it off. Allow anonymous discovery only as a deliberate, explicit choice. Settings are in `cratis-arc-host-application`, `references/csharp-configuration.md`.

Check both in the environment you deploy, through the real ingress. Never switch a deployed host to the development environment to restore the old behaviour.

## Read protection

The project property `CratisReadProtection` has three values:

| Value | Effect |
| --- | --- |
| `On` | Enforces: guarded reads are fresh, the append is refused when what the command read has changed, and a read-model parameter that cannot be guarded is refused |
| `Measure` | Reports what `On` would have refused; enforces nothing |
| `Off` | No protection: an injected read model is a plain read |

An application that never declared a mode used to run as `Off` and now runs as `On`. A declared mode, on the project or on a command, is kept.

Default when upgrading:

1. Set `<CratisReadProtection>Measure</CratisReadProtection>` in each project and run the specs and a realistic workload.
2. Fix what it reports: give each read its lookup key, and mark a read that is deliberately advisory.
3. Remove the property, or set it to `On`.

Alternative: set `Off` explicitly to keep the previous behaviour when the upgrade must ship before the adoption work. Treat it as a dated debt, not as a setting.

Two things change with the default and are easy to miss:

- **Key coverage is strict.** A command without generated read-model key metadata fails at startup instead of falling back to reflection, and a composite key part without an accessor throws. Enable the Arc source generator or register the accessors; the opt-outs are for runtimes that allow dynamic code.
- **Guarded reads cost more.** Under `On` each guarded read folds that key's events again instead of returning the stored state, so the cost grows with the key's history, on every read. Measure the protected read with a realistic history before turning `On` for a model that folds years of events on one key. Split the key (by period, per order, per booking) only when the business invariant is independent in each partition; otherwise keep every fact the decision needs in the same protected history, because the guarded read does not see the other partitions. For a pure uniqueness rule, use a uniqueness constraint.
- **Command specs.** Replacing or mocking the read-model reader no longer gives a protected read its state; the model can arrive as `null`. Arrange the state through the command scenario's own `Given`.

How to select keys, mark advisory reads and read the measurement: `cratis-chronicle-protect-decision`, `references/csharp-decision-scope.md`. Scenario setup: `cratis-specifications-exercise-backend`, `references/csharp-command-results.md`. Runtime policy keys: `cratis-arc-host-application`, `references/csharp-configuration.md`.

## Generated identifiers

A handler that creates a server-owned identifier inside `Handle` still works, but a spec cannot control the value, and the identity-source API that specs used to queue identities is removed. Move the generation to a `[GeneratedValue]` parameter of `Handle`; scenarios pin the value by the parameter's name. Set an explicit name on the attribute when pins must survive a rename of the parameter. An analyzer reports the generation patterns it recognises (a concept created or wrapped directly in `Handle`, not raw primitives, helpers outside `Handle` or nested functions) and offers a fix, so also search by hand. The fix does not update direct callers of the handler. The pattern is in `cratis-arc-declare-command`, `references/csharp-handle.md`.

## MCP

Applies only to a host that exposes Arc's MCP endpoint. Some registration and type names changed, with obsolete forwarders for part of them: build with warnings visible and replace every obsolete call now. With no explicit endpoint selection, Arc gates every route on the capabilities port except the OAuth protected-resource metadata route, which stays anonymous so clients can find out how to authenticate. A health or readiness probe on that port now needs a verified caller. Move probes to another port, or select the gated endpoints explicitly. Details: `cratis-arc-expose-mcp-operation`, `references/csharp.md`.

## Verify

- Build with analyzers enabled and no suppressed obsolete warnings.
- Run the specs of every command that takes a read model.
- On a deployed-like host, through the ingress: an authenticated request succeeds, a request that bypasses the ingress with its own identity headers is refused, and discovery answers as decided.
