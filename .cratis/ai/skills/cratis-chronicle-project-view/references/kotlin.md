<!-- cratis-ai-managed: skills/cratis-chronicle-project-view/references/kotlin.md -->
# Map the Kotlin model

Start the declaration on the model with `@FromEvent(BookAdded::class)`. Bind its fields to the registered event and choose an ID matching the source or explicit projection key. Verify by reading the persisted instance, not by reflecting the annotation. If converting an existing fluent definition, preserve the deployed identifier and key; otherwise a new empty view can look like lost data.

For two different shapes with the same identity, declare `@VariantOf(WorkItem::class, key = "id")` with a string `id` and `@EntersOn(IssueOpened::class)` on the issue view. Non-entry events only update it. Declare shared mappings once on a `@GlobalFor(WorkItem::class)` handler. Test an update before the entry event: it must not create the view.

## Graph projections

Use `io.cratis.chronicle.projections.graphs` annotations on data classes. Put `@Graph("Organization")` on every participating class. Mark the person and group with `@Node`, each with one `@Key` and `@FromEvent(PersonRegistered::class)` or `@FromEvent(GroupCreated::class)`. On the membership, use `@Edge("MEMBER_OF")`, `@EdgeFrom(MemberAdded::class, sourceKey = "personId", targetKey = "groupId")` and matching `@EdgeRemovedWith`. Mark the fields with `@EdgeSource(Person::class)` and `@EdgeTarget(Group::class)`.

Discover these classes with the store's other artifacts, or explicitly register them with `store.projections.register(...)`. Neo4j is the default; select `withDefaultGraphSinkTypeId(WellKnownSinkTypes.IN_MEMORY_GRAPH)` on the client options for a disposable kernel. The JVM SDK declares graph views but cannot execute their reads and has no in-process graph scenario. Use Neo4j and Cypher to check creation and removal after replay.
