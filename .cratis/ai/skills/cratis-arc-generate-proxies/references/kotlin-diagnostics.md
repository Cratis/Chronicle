<!-- cratis-ai-managed: skills/cratis-arc-generate-proxies/references/kotlin-diagnostics.md -->
# Arc build diagnostics in Kotlin

## Contents

- Commands
- Read models and queries
- Contract types and validation
- Build setup and interoperability

Arc discovers commands, read models and validation rules at compile time. A declaration it cannot describe is reported against that declaration with a stable `ARCKSP` code. An error stops generation for the whole module: no endpoints, no manifest and no TypeScript clients are produced until it is fixed. A warning compiles, but usually means Arc ignores something you expected it to pick up. Fix the declaration; do not suppress the code. Writes to a Chronicle-backed read model are reported by detekt, not KSP: add `detektPlugins("io.cratis:arc-detekt:<version>")`, enable `arc: WriteToReadModel`, run `detektMain`, and list models built by `IProjectionFor` or `@Reducer` under `models`.

## Commands

| Code | Meaning | Fix |
| --- | --- | --- |
| `ARCKSP0100` (warning) | A type has a `handle` function and public properties but no `@Command`; it is ignored. | Add `@Command`, or rename the function if the type is not a command. |
| `ARCKSP0101` | The command is not a public, top-level, concrete, non-generic class. | Move it to the top level and make it a plain public class. |
| `ARCKSP0102` | `handle` is missing, overloaded, not a public instance function or otherwise unusable. | Declare exactly one public instance `handle`. |
| `ARCKSP0103` | `provide` is overloaded or has an unusable shape. | Declare at most one `provide`. |
| `ARCKSP0104` | A `handle` or `provide` parameter cannot be supplied. | Use a concrete dependency type or a value produced by `provide`. |
| `ARCKSP0105` | The return type cannot be turned into a result. | Return one of the documented `handle` return shapes. |
| `ARCKSP0106` | More than one `@CommandKey`. | Keep one, or implement `CommandKeyProvider` for a derived key. |
| `ARCKSP0107` (warning) | A value returned by `provide` is taken by no `handle` parameter. | Add the parameter or stop providing the value. |
| `ARCKSP0108` | `@AllowAnonymous` is combined with `@Authorize` or `@Roles` on the same declaration, or repeated on both the class and the operation. | Keep one intent per declaration; put the exception on the operation and the rule on the class, or the reverse. |
| `ARCKSP0109` | The return type holds more than one possible client response. | Return one response; let the server consume the other values. |
| `ARCKSP0110` | An event-metadata annotation on the command has a blank or unsafe value. | Supply a nonblank value or remove the annotation. |

## Read models and queries

| Code | Meaning | Fix |
| --- | --- | --- |
| `ARCKSP0200` | The read model is not a public, top-level, concrete, non-generic class. | Move it to the top level and make it a plain public class. |
| `ARCKSP0201` | A query function is not a public, non-generic `@JvmStatic` companion function (extension functions are not supported). | Declare it in that shape. |
| `ARCKSP0202` | Two query functions on one read model share a name. | Give each query a unique name. |
| `ARCKSP0203` | A query parameter has an unsupported type or no name. | Use a scalar, concept, enum or supported model, or mark a dependency `@FromServices`. |
| `ARCKSP0204` | The return type does not contain the enclosing read model in a supported shape. | Return the model, a collection, a page or a supported stream of it. |
| `ARCKSP0205` | `@QueryTransport` disagrees with the return type (observable declared without a stream, or the reverse). | Remove the annotation or return the matching type. |
| `ARCKSP0206` | A `@Path` is invalid, or two queries resolve to the same route. | Give each query a distinct route. |
| `ARCKSP0207` | Two functions produce the same fully qualified query name. | Rename one. |
| `ARCKSP0208` | `QueryRequest` or `QueryContext` is nullable, generic or declared twice. | Declare each at most once, exact and non-null. |
| `ARCKSP0209` | A Kotlin default value sits on a parameter Arc always supplies (a service, `QueryRequest` or `QueryContext`), or more than six caller parameters have defaults. | Remove the default. |
| `ARCKSP0210` | A Spring `Pageable` or `Sort` parameter is nullable, generic, repeated, or the query does not return a Spring Data `Page`. | Declare each once and return `Page<T>`. |

## Contract types and validation

| Code | Meaning | Fix |
| --- | --- | --- |
| `ARCKSP0300` | A type reachable from a contract cannot be represented in the client: a computed or renamed command member, an unsupported map, a star projection or an unknown shape. | Use backed properties and supported types; see the wire-types reference. |
| `ARCKSP0301` | A Jakarta constraint cannot be mirrored, or its bounds contradict each other. | Use a supported constraint with consistent bounds. |
| `ARCKSP0302` | An `ArcEnum` value cannot be determined or two sources disagree. | Add or correct `@ArcEnumValue` on each entry. |
| `ARCKSP0303` | `@DerivedType` has a missing or blank identifier. | Supply a stable nonblank identifier. |
| `ARCKSP0304` | `@DerivedType` is on an interface or another unsupported target. | Annotate the concrete implementations. |
| `ARCKSP0305` | A property is typed as a concrete class that has `@DerivedType` subclasses. | Type it as an interface or abstract base. |
| `ARCKSP0306` | `@ExportedType` is on a nested or local type, or on something other than a class, enum or interface. | Move the type to the top level. |
| `ARCKSP0307` | An identity details provider is not bound to one concrete details type. | Implement the provider with a concrete details class. |
| `ARCKSP0308` | A fluent validator is not a public, final, top-level class over one concrete model. | Reshape the validator class. |
| `ARCKSP0309` | A fluent rule cannot be reproduced in the client. | Use literal rules on a direct member; move other logic to a server-only validator. |
| `ARCKSP0310` | The compiled metadata for fluent validation is missing or inconsistent. | Apply the Arc Gradle plugin to the module that declares the validator and rebuild. |
| `ARCKSP0311` | `@IgnoreValidation` is on a member Arc cannot identify unambiguously. | Put it on one direct property. |

## Build setup and interoperability

| Code | Meaning | Fix |
| --- | --- | --- |
| `ARCKSP0001` | A generator option is invalid or unreadable. | Let the Arc Gradle plugin configure the generator; correct the `cratisArc` block instead of passing options by hand. |
| `ARCKSP0002` | Declarations were still unresolved when processing ended, so no artifact module, metadata or manifest was generated. | Make the listed types resolvable in this compilation; use KSP 2.3.14 or later. |
| `ARCKSP0400` (warning) | A declaration behaves differently across Java and Kotlin, for example a Kotlin parameter default that callers never get to omit. | Follow the message; usually remove the default or make the type explicit. |
| `ARCKSP9999` | An unclassified generator failure. | Read the message; if the declaration looks valid, reduce it to a minimal case and report it. |
