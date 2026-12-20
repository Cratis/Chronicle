<!-- cratis-ai-managed: skills/cratis-application-growth/references/move-and-untangle.md -->
# Move whole slices and replace dependencies

## Path-only moves

| Move | Steps (each a separate commit; build and run specs after each) |
| --- | --- |
| **1 → 2** | Create the module folder, `git mv` the related feature folders under it, add its `README.md`. |
| **2 → 3** | Create the module project and frontend package; `git mv` the module folder into them; reference only what the [layer table](stages.md#allowed-references) allows. Add the module declaration and register its routes, navigation and settings by convention. |
| **3 → 4** | At the first cross-module need, create `<Module>.Contracts` in the owning module and point the consumer at it. Replace the direct reference; never keep both. |

- `git mv` for files; no behavior change, rename or refactor in a move commit.
- Keep the persisted assembly identity if stored names are assembly-qualified. Inspect discovery and bindings after extracting a project, even if names did not change.
- A folder whose namespace no longer matches goes into the namespace allowlist until the rename window.
- Never add `InternalsVisibleTo` or a seam to make a move compile. Replace the dependency before attempting a move that would otherwise need one.
- Large reshapes split into lanes: one worktree and branch per module or engine, each owning disjoint
  folders, merged into one integration branch. Re-run every gate after each merge; when two lanes both
  shrank a baseline, record the merged value, never the larger one.


## Replace a dependency

For each dependency that points up or sideways, pick one fix:

| The dependency is | Fix |
| --- | --- |
| A same-host question or request to another module | Owner-defined in-process service interface in the owner's `.Contracts`, bound through the host's dependency injection; after extraction, an explicit service API; only the owner accesses its read model |
| A request across a service boundary | Explicit service API; no dependency on the other host's implementation or read model |
| "Tell me when" | Owner-published public event in `.Contracts`; use the outbox → inbox path for cross-store delivery |
| A module needing an external provider | Port in the module's `.Contracts`; each `Integration.<Provider>` project implements it |
| Platform code that knows a module | Discovery interface in the platform; the module implements it |
| Technical code with no domain | Move it to Infrastructure (or Components for UI) |

**Dissolving a catch-all project** (`Global`, `Shared`, `Common`): measure what other projects actually
import from it, folder by folder. Each cluster that several modules use becomes a platform project with
one purpose (shell and tenancy into the host or a `Tenancy.Contracts`, an engine into its own project
with contracts); everything else moves into the module that owns it. Delete the project when it is empty.


## Pitfalls

| Symptom | Cause | Fix |
| --- | --- | --- |
| Observers replay from the start, side effects repeat | A namespace or type name changed an observer identity | Restore the intended stored ID and sequence; account for effects already emitted before retrying |
| `IFoo` not resolved, or the wrong implementation wins | A contract and implementation no longer share the convention's scope, or composition registered competing bindings | Register the pair explicitly before convention binding so convention registration can skip it |
| 404 from the frontend or a script after a rename | Convention-based Arc routes can follow the namespace | Regenerate proxies; replace hard-coded routes; update reverse-proxy rewrites |
| A generated proxy lost members after a split | A project that only references a type emitted a copy over the owner’s proxy | Generate each project into its own package; map referenced assemblies with `AssemblyToPackageMapping`. See the `cratis-arc-generate-proxies` skill (in `cratis/arc/csharp`). |
| API docs, authorization or Release stripping silently stopped applying | Code keyed on a namespace or path | Replace name keys with explicit declarations or one shared pattern |
| Module B does not compile without module A's internals | Hidden coupling | Contract or lower project; never `InternalsVisibleTo` |
| Gate baseline keeps growing | Moving and refactoring in one step | Split the commit; fix the dependency, not the baseline |
