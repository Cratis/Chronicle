<!-- cratis-ai-managed: skills/cratis-chronicle-project-view/references/typescript.md -->
# Map fields on the Node model

Decorate the model with `@fromEvent(BookAdded)` and its title field with `@setFrom(BookAdded)`. Include the model in artifact discovery before opening the store. In a disposable namespace, query `await store.readModels.getInstances(Book)` and match the expected book ID. Check both a missing book and two distinct books after replay; an empty materialized collection is not proof that the producer rejected an append.

## Variants

Choose variant shapes for mutually exclusive stages of one keyed entity. Assume `IssueCreated`, `PullRequestCreated`, `BuildCompleted` and `TitleChanged` are registered events, and append them under the same work item source ID.

```typescript
import { entersOn, fromEvent, globalFor, setFrom, variantOf } from '@cratis/chronicle';

export class WorkItem {} // identity only, not a read model

@variantOf(WorkItem, 'id')
@entersOn(IssueCreated)
@fromEvent(IssueCreated)
export class BacklogItem {
    id = '';
    title = '';
}

@variantOf(WorkItem, 'id')
@entersOn(PullRequestCreated)
@fromEvent(PullRequestCreated)
@fromEvent(BuildCompleted)
export class PullRequestItem {
    id = '';
    title = '';

    @setFrom(PullRequestCreated)
    pullRequestUrl = '';

    @setFrom(BuildCompleted)
    buildStatus = '';
}

@globalFor(WorkItem)
export class WorkItemTitleMapping {
    @setFrom(TitleChanged)
    title = '';
}
```

Discover both shapes and the shared mapping. Fields set by the shared mapping must exist on each variant. Non-entry events update an existing row only. In a disposable namespace append `IssueCreated`, then `BuildCompleted`, and wait for delivery before asserting no `PullRequestItem` exists. Append `PullRequestCreated` then another `BuildCompleted`; confirm the row now exists with the new status.

## Graph projections

Import the graph decorators from `@cratis/chronicle`. Give each participating class the same `@graph('Organization')`. On a person node, use `@node()`, `@nodeFrom(PersonRegistered, { key: 'personId' })` and one `@graphKey()` field. Declare the group node with its own key. On the membership class, use `@edge('MEMBER_OF')`, `@edgeFrom(MemberAdded, { sourceKey: 'personId', targetKey: 'groupId' })`, and `@edgeSource(Person)` / `@edgeTarget(Group)` on the endpoint fields. Use `@edgeRemovedWith(MemberRemoved, { sourceKey: 'personId', targetKey: 'groupId' })` to remove that relationship without deleting either node. Do not decorate a graph element as a document read model.

Include the graph artifacts in client discovery before connecting. Check `eventStore.graphs.failures` and `eventStore.graphs.registrations`; these verify the definition, not graph state. Neo4j is the default. For a disposable kernel, set `defaultGraphSinkTypeId: WellKnownSinks.InMemoryGraph` in `ChronicleOptions`. The Node SDK does not run graph-view reads and has no `GraphScenario`; use Neo4j and its driver to prove creation, removal and replay.
