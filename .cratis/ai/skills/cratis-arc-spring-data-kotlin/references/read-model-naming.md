<!-- cratis-ai-managed: skills/cratis-arc-spring-data-kotlin/references/read-model-naming.md -->
# Switch collections without stranding existing projections

Check the writer’s naming policy and compare it with the collection selected by
Spring Data `@Document`. A native tenant-bound collection uses the kernel-aligned
naming policy; the mapped Spring Data access uses the document mapping. For
example, the native policy pluralizes `Person` as `People`.

When renaming a live projection collection, rebuild or replay into the new
collection. Compare a known tenant’s existing reads before switching the reader
or retiring the old collection. A mapping change does not move stored data; an
empty test database cannot prove continuity for an existing projection.
