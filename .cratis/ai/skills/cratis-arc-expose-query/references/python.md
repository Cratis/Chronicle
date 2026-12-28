<!-- cratis-ai-managed: skills/cratis-arc-expose-query/references/python.md -->
# Python: expose a query

A query is a function decorated with `@query`, usually in the body of the `@read_model` class it returns. It has no `self` and behaves as a static method.

```python
from __future__ import annotations

from pydantic import BaseModel

from cratis_arc import query, read_model

@read_model
class Book(BaseModel):
    """A book in the catalog."""

    isbn: str
    title: str

    @query
    def all_books() -> list[Book]:
        return list(BOOKS)

    @query
    def by_isbn(isbn: str) -> Book | None:
        return next((b for b in BOOKS if b.isbn == isbn), None)
```

- The return annotation decides the result: `list[Book]` is an enumerable query (paged and sorted), `Book | None` one item, a scalar works too. A query can be `async`. A query returning `Observable[T]` or an async generator is observable (`cratis-arc-diagnose-live-query` where installed).
- Parameters of value types (`str`, `int`, `float`, `bool`, `UUID`, dates, enums, concepts, lists of them) are the arguments; every other parameter is resolved as a service. A missing required argument answers `400` (`"<name> is required"`); an unreadable value answers reason `malformedRequest`.
- `user_id: Annotated[str, CallerIdentity.ID]` fills the parameter from the principal's `sub` claim (`CallerIdentity.USER_NAME`: `preferred_username`, else the principal name), never from the request. It is left out of proxies, and an unidentified caller gets 403. Annotate `Annotated[str, CallerIdentity.X]` (other metadata beside the marker is allowed); any other form that mentions a marker (a union, `None` or a container around it, or a non-`str` base) raises `TypeError`, and a name the host reads from the request (`page`, `pageSize`, `sortBy`, `sortDirection`, the tenant key, names starting with `wait`) raises `ValueError`, both when the application is built.
- Arc sends `Cache-Control: private, no-store` (`no-cache, no-store, private` on a server-sent-events response) and `Vary: Cookie` on every query response; do not override them for tenant- or caller-scoped data.
- Route: the read model's namespace after `segments_to_skip`, then the function name in kebab-case (`Book.all_books` gives `GET /api/books/all-books`). A module-level `@query` takes its namespace from its module. Options: `name=`, `route=`, `http_method="both"` (default: `GET` and the RFC `QUERY` method, whose JSON body carries `arguments`, `paging`, `sorting`) or `"GET"`, plus `roles=`, `allow_anonymous=`, `authorize=` (`cratis-arc-authorize-request` where installed).
- Declare roles on the read model for all its queries. Put `@read_model` above other class decorators.
- Perform in process with `await arc.perform(Book.by_isbn, isbn="...")` or the fully qualified name (`result.data`); in tests use `Scenario.perform`.
- Done when `GET` on the route answers `200` with `isSuccess: true` and `data` in the declared shape.
