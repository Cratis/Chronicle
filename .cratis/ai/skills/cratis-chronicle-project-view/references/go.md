<!-- cratis-ai-managed: skills/cratis-chronicle-project-view/references/go.md -->
# Bind and register the Go projection

With registered model and event handles, build `p := projections.ModelBound(model, projections.BindEvent("registered", registered), projections.FromEvent(registered))` and check `registry.AddProjection(p)`. After delivery use `reader := readmodels.For(store.ReadModels(), model)` then `instance, err := reader.Get(ctx, key)`. Check the error before `instance.Exists`. A valid zero-value model and a missing instance are different outcomes.

## Graph projections

With registered event handles, use `graphs.NewNode[Person]()` and `graphs.NewNode[Group]()` with one `chronicle:"key"` field per node. Call `From` with each creation event and `graphs.UsingKey` if its key property differs from the node's. Build `graphs.NewEdge[MemberOf](person, group).Named("MEMBER_OF")`; map the join event and removal event with `graphs.UsingSourceKey("personId")` and `graphs.UsingTargetKey("groupId")`. Check both `graphs.New("Organization", person, group, memberOf).Build()` and `registry.AddGraph(declaration)` before creating the client. Keep the graph name stable.

Neo4j is the default; select `UsingSink(graphs.InMemoryGraph)` on the graph builder for a disposable kernel. The SDK can declare views with `graphs.NewView` and `WithViews` but cannot execute them. Use Neo4j and Cypher to verify that removing one relationship leaves both endpoints and that replay restores the same relationships.
