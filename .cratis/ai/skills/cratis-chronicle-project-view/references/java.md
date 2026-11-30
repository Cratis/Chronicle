<!-- cratis-ai-managed: skills/cratis-chronicle-project-view/references/java.md -->
# Declare the Java model mapping

Place `@FromEvent(eventType = EmployeeHired.class)` on the read model and map the employee fields. Use a Java class literal, not a Kotlin property reference. Keep the ID derived from the selected employee key. Register it and inspect two stored employees after replay; finding the annotated class is not evidence they were written under separate keys.

## Graph projections

Use `io.cratis.chronicle.projections.graphs` annotations on Java records. Put `@Graph("Organization")` on each participating record. Mark each endpoint `@Node` with one `@Key` and `@FromEvent(eventType = PersonRegistered.class)` or `GroupCreated.class` as appropriate. On the membership record, use `@Edge("MEMBER_OF")`, `@EdgeFrom(eventType = MemberAdded.class, sourceKey = "personId", targetKey = "groupId")` and matching `@EdgeRemovedWith`. Annotate the endpoint components with `@EdgeSource(Person.class)` and `@EdgeTarget(Group.class)`.

Include the annotated records in JVM artifact discovery. Neo4j is the default; use `withDefaultGraphSinkTypeId(WellKnownSinkTypes.IN_MEMORY_GRAPH)` on the client options for a disposable kernel. The JVM SDK declares and validates graph views but does not execute them and has no in-process graph scenario. Use Neo4j and Cypher to check creation and removal after replay.
