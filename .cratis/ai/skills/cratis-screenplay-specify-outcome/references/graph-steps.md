<!-- cratis-ai-managed: skills/cratis-screenplay-specify-outcome/references/graph-steps.md -->
# Specify graph state and query results

## Contents

- Graph state by identity
- Graph query results
- Graph query authorization

## Graph state by identity

Use `given graph` for state that already exists before the action. It accepts only the `has` forms. Under `then graph`, assert the nodes and edges the action affects. When isolation is the promise, assert the unaffected neighbors too. A `has` line checks only the properties listed beneath it.

Suppose `PersonRemoved` removes one node from `Organization`. Seed two distinct `Person` nodes:

```play excerpt
specification RemovingOnePerson
  given graph Organization
    has node Person "6fa459ea-ee8a-4ca4-894e-db77e160355e"
    has node Person "0f8fad5b-d9cb-469f-a165-70867728950e"
      name = "Grace"
  when append PersonRemoved
    for "6fa459ea-ee8a-4ca4-894e-db77e160355e"
  then graph Organization
    no node Person "6fa459ea-ee8a-4ca4-894e-db77e160355e"
    has node Person "0f8fad5b-d9cb-469f-a165-70867728950e"
      name = "Grace"
```

When `TAGGED` edges use `identified by role` and `Untagged` removes the role-specific edge, seed alternatives via the real projection so removal can't pass by deleting every edge between those endpoints:

```play excerpt
specification RemovingOnlyOneRole
  given Joined
    for "6fa459ea-ee8a-4ca4-894e-db77e160355e"
    groupId = "0f8fad5b-d9cb-469f-a165-70867728950e"
    role = "reader"
  given Joined
    for "6fa459ea-ee8a-4ca4-894e-db77e160355e"
    groupId = "0f8fad5b-d9cb-469f-a165-70867728950e"
    role = "editor"
  when append Untagged
    for "6fa459ea-ee8a-4ca4-894e-db77e160355e"
    groupId = "0f8fad5b-d9cb-469f-a165-70867728950e"
    role = "reader"
  then graph Organization
    no edge TAGGED from "6fa459ea-ee8a-4ca4-894e-db77e160355e" to "0f8fad5b-d9cb-469f-a165-70867728950e" identified by "reader"
    has edge TAGGED from "6fa459ea-ee8a-4ca4-894e-db77e160355e" to "0f8fad5b-d9cb-469f-a165-70867728950e" identified by "editor"
```

- Use the graph's declared labels and identity types.
- Put properties only beneath `has node` or `has edge`. A negative assertion names the identity, not properties.
- A malformed step is `PLAY0875`. A step that names an undeclared graph, node or edge is `PLAY0876`.

## Graph query results

Use `then query <GraphQuery>` against the graph after setup and any `when append`. Keep graph assertions separate from read-model assertions and command actions. Supply `arguments` for the query's declared `by` and filter parameters. Repeat `result` for each expected row (none means zero). Rows are matched without regard to order, with an exact count. By default compare only stated properties; add `exactly` to also check for extra properties (unasserted null properties of collecting result rows are ignored). Collected lists compare element by element in order; use `item` blocks for their records, `<property> none` for an empty collection and `<property> = null` for an absent single collected row.

For a query that returns each Depot and collects the Bays reachable by `HAS_BAY`, assert a populated collection and one empty collection. Seed the graph directly to isolate the query; use events instead to prove the projection as well.

```play excerpt
specification ListingDepotsAndTheirBays
  given graph DepotNetwork
    has node Depot "north"
    has node Depot "south"
    has node Bay "north-a"
      capacity = 4
    has edge HAS_BAY from "north" to "north-a"
  then query DepotsWithBays
    result
      id = "north"
      bays
        item
          id = "north-a"
          capacity = 4
    result
      id = "south"
      bays none
```

## Graph query authorization

From ESM v83 a graph specification carries `given caller` and `then denied`. The runner checks the query's policy against the request arguments before it runs the graph query, so a policy can compare a caller claim with a query argument. For `query MyFeed` with `by reader Username` and a policy `require claim "userName" matches reader`:

```play excerpt
specification SeeingMyOwnFeed
  given caller
    authenticated
    claim "userName" = "alice"
  given graph Social
    has node User "alice"
    has node User "bob"
    has node Article "intro"
      title = "Intro"
    has edge FOLLOWS from "alice" to "bob"
    has edge WROTE from "bob" to "intro"
  then query MyFeed
    arguments
      reader = "alice"
    result
      slug = "intro"
      title = "Intro"
      author = "bob"

specification NotSeeingSomeoneElsesFeed
  given caller
    authenticated
    claim "userName" = "mallory"
  given graph Social
    has node User "alice"
  then query MyFeed
    arguments
      reader = "alice"
  then denied
```

`then denied` checks that the policy refuses the query, not that it returns no rows. Graph query parts take request arguments: a graph query cannot declare a caller-sourced `by` part (`PLAY1240`).

### Policies that read recorded state

The runner also decides a policy that `reads` a view. The state comes only from the events in the specification's `given` and `when append` steps, projected into the view. `given graph` seeds the graph and nothing else, so a query that returns rows often needs both. With this policy on `query RelatedArticles` and its `by slug String`:

```play excerpt
policy OwnsTheArticle
  reads ArticleSummary as article by slug
  require authenticated and article.author == $identity.id
```

```play excerpt
specification TheAuthorSeesRelatedArticles
  given caller
    authenticated
    id "alice"
  given ArticlePublished
    slug = "intro"
    author = "alice"
  given graph Topics
    has node Article "intro"
  then query RelatedArticles
    arguments
      slug = "intro"
    result
      slug = "intro"
```

- Pair it with the same specification for another caller and `then denied`. Keep the event in that denial: without an instance the policy denies everyone, so the specification would pass without testing the comparison.
- `given readmodel` in a graph specification is `PLAY0268`. An older runner ignores the block without a diagnostic and always denies a state-reading policy, so its `then denied` proves nothing. If the caller who should be allowed is denied there too, update the tool.
- A failure that says "authorization was not evaluated" means the state could not be built, for example because a reducer body did not run. It is neither an allow nor a denial.
