<!-- cratis-ai-managed: skills/cratis-fundamentals-concept/references/python.md -->
# Python: concepts

A concept is a frozen dataclass with exactly one field named `value`, decorated with `@concept`; it travels as the primitive it wraps.

```python
from dataclasses import dataclass
from uuid import UUID

from cratis_arc import concept

@concept
@dataclass(frozen=True)
class AuthorId:
    value: UUID
```

- Import `concept` from `cratis_arc` in an Arc service and from `cratis_chronicle` in a plain Chronicle client; the shape is the same, so one type works in both, and `is_concept(Type)` recognizes either.
- `@concept` rejects anything but a single-`value` dataclass: Arc's raises `TypeError`, Chronicle's raises `InvalidArtifactError`. Arc's `@concept` makes `str(author_id)` the string of the value; Chronicle's keeps the dataclass repr, so use `str(author_id.value)` in code that runs with either.
- Use a concept for identities and other domain values in command fields, read models, query arguments, responses and events. On the wire it is the bare primitive (binding also accepts `{"value": ...}`); in JSON schemas it is the primitive's schema; in generated TypeScript it is the primitive's type (`Guid` for a `UUID`); in MongoDB it is the stored primitive; as a command's key or `id` field it is the Chronicle event source id.
- A value the primitive rejects (a non-UUID for a `UUID`) answers `400` with reason `malformedRequest`.
- Place `@concept` above `@dataclass(frozen=True)`.
