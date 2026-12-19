<!-- cratis-ai-managed: skills/cratis-screenplay-handoff-slice/references/ordering.md -->
# Dependency waves

Read this when a handoff covers more than one slice and the recipients need an implementation order.

## Collect the edges

Tabulate **slice | owner | depends on | evidence** against the accepted full workspace. Edges point from consumer to producer. Capture all these kinds before scheduling:

- `usesFactsFrom`: event references in projections, reducers, constraints and concurrency lists.
- `reactsTo`: named event triggers.
- `decidesFrom`: reads that depend on a read-model producer.
- `asks`: command invocations and actions, including alternatives and fallbacks.
- `shows`: queries and screen navigation.
- `outsideTheModel`: imported event contracts without a local producer; track these as external prerequisites.
- `verifiedWith`: specification event or command references; opt in with `includeTestOnly` and track test dependencies separately from runtime prerequisites.

With MCP, read `dependency-graph` with `from: "slice"`, `to: "slice"`. If you set `scope`, the default edge query selects consumers in scope (outgoing prerequisites); repeat with `direction: "incoming"` to select producers in scope (downstream impact). Query `to: "context"` for imported contracts. `view: "unresolved"` lists references that did not become edges. Check `ambiguous` evidence and alternatives rather than taking the reported producer as proven. `view: "declarations"` reviews opted-in declarations; it does not replace the full edge inventory.

From the CLI, `screenplay --scope <slice>` reports **Affected scopes** of incoming direct dependent declarations, including ambiguous and unresolved name candidates. This is neither an outgoing dependency list nor a transitive closure. Read **Unresolved event consumers** and **Possibly affected** separately; they report uncertainty outside the selected declarations. When MCP is unavailable, trace outgoing references in the full accepted model and use these CLI reports to cross-check incoming impact.

The graph sees explicit slice references, not code, expression identifiers or runtime behavior. Failed compilation can leave a partial result. Add known integration and implementation dependencies; investigate unattributed references and confirm provisional edges with owners. Never mock an unresolved producer to claim acceptance.

## Build the waves

MCP `cycles` and `order` use only `usesFactsFrom`, `reactsTo` and `decidesFrom`. Check for cycles over the complete handoff table yourself, including command and UI edges and any added dependencies. Resolve cycles with owners before scheduling; do not assign mutually blocked slices to separate waves as if they were independent.

Put slices with no unmet prerequisites in the first wave, then place each remaining slice in the earliest wave after its prerequisites. Parallelize only when inputs, identities and contracts are settled. Even with no modeled edge, serialize writes to the same stream, shared contract or managed output, or give that resource one writer; record ownership and the integration check.

## Count and estimate

Count each accepted slice once at its exact address or identity, using its declared type and separating rendered from hand-written work. Do not count features, screens or drafts as slices. List separate UI, environment and integration work outside the slice count. Recount when acceptance, slices, declared types or realization change.

Estimate from completed slices of the same kind of work. Keep rendered, hand-written and external-integration work separate rather than averaging them. Give a throughput range from observed completions, or say that there is not enough history. For each wave, sum the work per owner and take the duration from the most heavily loaded owner at their real capacity, not total work divided by headcount. Record capacity and shared-owner assumptions next to the range.
