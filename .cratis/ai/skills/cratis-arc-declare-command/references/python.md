<!-- cratis-ai-managed: skills/cratis-arc-declare-command/references/python.md -->
# Python: declare an Arc command

Prerequisite: a hosted Arc application (`cratis-arc-host-application` where installed); recording events also needs `cratis-arc-chronicle`. The names are illustrative.

A command is a Pydantic model or dataclass decorated with `@command` that has a `handle` method:

```python
from pydantic import BaseModel, Field

from cratis_arc import Result, ValidationResult, command

@command
class BorrowBook(BaseModel):
    """Borrows a book."""

    book_id: BookId = Field(json_schema_extra={"key": True})
    borrower: str = Field(min_length=2)

    def handle(self, loans: BookLoans | None) -> Result[BookBorrowed, ValidationResult]:
        if loans is None or loans.on_loan:
            return Result.failure(ValidationResult.error("The book cannot be borrowed", ["book_id"]))
        return Result.success(BookBorrowed(borrower=self.borrower))
```

- Fields are the payload; the wire is camelCase. The docstring's first paragraph is the summary in `/.cratis/commands` and the generated proxy. `handle` may be `async`. Put `@command` above `@dataclass`.
- Route: `/<route_prefix>/<namespace after segments_to_skip, kebab-case>/<command name, kebab-case>`; the namespace is the module path in PascalCase, and a last module named as the snake_case class is dropped (`library/books/borrowing/borrow_book.py` gives `/api/books/borrowing/borrow-book`). Each command also answers `POST <route>/validate`. Options: `route=`, `namespace=`, `id=`, `roles=`, `allow_anonymous=`, `authorize=`, `treat_warnings_as_errors=`, `event_source_id=`.
- The pipeline, in order: availability, command filters, authorization, binding and field rules, `validate` and validators, `provide`, `handle`, then response value handlers. The first failure decides the result; do not call `handle` directly.
- `handle` returns a value (the response), `None`, `Result.success(value)`, `Result.failure(ValidationResult.error(message, members))` or a `ValidationResult` (rejected, `400`). An exception is a `500`.
- Dependencies are annotated parameters resolved by type (`ArcContext`, `Principal`, registered services, read models); `provide` loads extra data after validation and offers it to `handle` by type, so `handle` stays a decision.
- Execute in process with `await arc.execute(BorrowBook(...))` (full pipeline, returns the `CommandResult`).
- Done when `POST` to the route with a valid body answers `200` with `isSuccess: true` and an invalid or refused one answers `400` without reaching `handle`.

## Record events (cratis-arc-chronicle)

```python
from cratis_arc_chronicle import Chronicle

arc.use(Chronicle("chronicle://localhost:35000", event_store="library"))
```

A handler returns an event, a tuple or a list of events, and Arc appends them to the tenant's namespace with the request's correlation id, the caller as identity and a command causation; never also append them yourself. Events are never part of the response.

- The event source id is, in order: the field marked `Field(json_schema_extra={"key": True})` or named by `@command(event_source_id="field")`; a field named `id` typed as a concept; a concept or `UUID` the handler returns beside its events (which is then the response).
- Return `ForEventSource(other_id, *events, concurrency_scope=...)` for another event source. Consecutive events for one event source append atomically; different sources are separate appends, and an earlier group stays appended when a later one is refused.
- A violated constraint answers `400` with reason `constraintViolation` (`reasonDetail` is the constraint name); a failed concurrency scope answers reason `concurrencyViolation`. Decide again from fresh state; do not resubmit.
- A handler, validator or `provide` can take a read model a reducer or projection builds: the instance for the command's event source id, in the tenant's namespace. Declare it optional (`BookLoans | None`) and reject when `None`; a required one that does not exist, or a command with a missing or blank key (even for an optional one), fails with `dependencyUnavailable`. The read model reaches only the command's own `provide`, validators and `handle`, not queries or work the handler starts. Commands and queries can also take `EventStore`, `EventSequence` and `ReadModels`.
- Options of `Chronicle(...)`: `connection_string`, `event_store`, `packages`, `namespace_for_tenant`, `event_stores`, `connect_timeout`. The client connects on startup, registers the artifacts of the application's packages, and closes on shutdown.

Gaps: aggregates, command operations and OpenAPI are not available.
