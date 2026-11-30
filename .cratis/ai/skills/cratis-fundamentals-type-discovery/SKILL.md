---
name: cratis-fundamentals-type-discovery
description: Use when a .NET handler set, strategy set or dispatcher must discover every implementation of an abstraction. Not for choosing dependencies across application modules (use cratis-application-growth).
license: MIT
---
<!-- cratis-ai-managed: skills/cratis-fundamentals-type-discovery/SKILL.md -->

# Discover implementations in .NET

When a consumer needs every implementation, inject `IInstancesOf<T>` from `Cratis.Types`. Use a concrete, non-generic implementation of an interface or abstract class. Discovering a set avoids maintaining a second list in the composition root. For one chosen service, inject that service's interface instead; for a sequence returned as data, use an ordinary collection type.

1. Reference `Cratis.Fundamentals` in projects that contribute implementations; its NuGet package carries the discovery analyzer. Arc's `AddCratisArc()` already configures discovery and convention bindings. **Choose explicit host setup when** using a plain .NET host: call `services.AddTypeDiscovery()`, `services.AddBindingsByConvention()` and `services.AddSelfBindings()` before building the provider (`Cratis.DependencyInjection` and `Microsoft.Extensions.DependencyInjection`). A project reference to Fundamentals source doesn't bring the analyzer: see [discovery diagnostics](references/diagnostics.md) if the host can't see a contributor.
2. Implement the contract. Leave the lifetime unspecified for a transient; use `[Scoped]` for a scope-bound implementation or `[Singleton]` for an implementation safe to share across scopes and concurrent calls. Both attributes are in `Cratis.DependencyInjection`. Keep the consumer within a scope if it resolves scoped implementations.
3. Enumerate the discovered set in the operation. In this example, neither the consumer nor its implementations needs a manual registration in an Arc host:

   ```csharp
   using System.Linq;
   using Cratis.Types;

   namespace Reports;

   public interface IReportSection
   {
       string Heading { get; }
   }

   public class TotalsSection : IReportSection
   {
       public string Heading => "Totals";
   }

   public class ReportOutline(IInstancesOf<IReportSection> sections)
   {
       public string[] GetHeadings() => sections.Select(section => section.Heading).ToArray();
   }
   ```

   The set resolves concrete self-bindings, not `IEnumerable<T>` interface registrations. Remove old manual registrations only after checking that no other consumer needs them. Each enumeration resolves instances from the captured provider, so a singleton consumer cannot safely resolve scoped implementations. Materialize once when an operation needs to reuse the same resolved instances. Do not rely on discovery order as business precedence; apply an explicit order when it matters.
4. Build and exercise the behavior through the host. Assert the expected contributions, not just that iteration completed: an empty set can otherwise pass a fan-out spec. If a contribution is missing or enumeration throws, use [discovery diagnostics](references/diagnostics.md).

**Choose `IImplementationsOf<T>` when** the consumer needs only type metadata. It enumerates `Type` without constructing the implementations, so concrete self-bindings aren't needed for that enumeration.
