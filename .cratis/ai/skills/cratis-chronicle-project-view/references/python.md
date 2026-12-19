<!-- cratis-ai-managed: skills/cratis-chronicle-project-view/references/python.md -->
# Python: projections and read models

A declarative projection maps events onto a read model and runs in the kernel, so it keeps working while the process is down. A model-bound projection (attributes on the read model) is not supported; use the builder.

```python
from dataclasses import dataclass

from cratis_chronicle import ProjectionBuilder, projection

@dataclass
class Book:
    title: str = ""
    author: str = ""
    times_borrowed: int = 0
    last_borrower: str = ""

@projection(Book)
class BookProjection:
    def define(self, builder: ProjectionBuilder) -> None:
        builder.from_(BookAdded).set("title").set("author")
        builder.from_(BookBorrowed).increment("times_borrowed").set("last_borrower", from_="borrower")
```

- Same-named members map automatically; call `builder.no_auto_map()` to turn that off.
- Per `from_`: `set(target, from_=..., from_context="occurred")`, `set_value`, `set_from_event_source_id`, `add`, `subtract`, `increment`, `decrement`, `count`. Chain several on one `from_`.
- Builder: `join(EventClass, on="property")` for events of other event sources, `children("property", identified_by="id")` for collections (with its own `from_`), `removed_with(EventClass)` to delete the read model instance.
- Give each read model member a typed default so the generated schema has a type.
- Read an instance with `await store.read_models.get_instance_by_key(Book, str(book_id))`; it returns `None` when absent. Reading is eventually consistent with the event log.
- Optionally name a read model with `@read_model(id=..., container_name=...)`; without it, the class name is used.
- Done when appending the mapped events changes the instance the key returns.

Gaps: watching read-model changes, snapshots and occurrences are not available. In an Arc application, observable queries over Chronicle read models are not available either; observe a MongoDB collection Chronicle projects into (`cratis-arc-diagnose-live-query` where installed). Prefer a projection over a reducer when the mapping is declarative (`cratis-chronicle-reduce-state` (where installed) for the exceptions).
