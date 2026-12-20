<!-- cratis-ai-managed: skills/cratis-platform-deliver-slice/references/python.md -->
# Deliver a slice in Python

Prerequisite: an Arc for Python application with the Chronicle integration (`cratis-arc-select-backend-sdk` (where installed), `cratis-arc-host-application` where installed). Names (`library`, `Borrow`, `BookBorrowed`) are illustrative.

## Layout

One package per feature and one module per slice, with the slice's event, command, read model and projection together; the module path is the namespace and the route:

```text
library/
  books/
    borrowing/
      borrow_book.py      # BookBorrowed, BorrowBook command
      book_loans.py       # BookLoans read model, projection, queries
tests/
  books/borrowing/test_borrow_book.py
```

`library/books/borrowing/borrow_book.py` holding `BorrowBook` gives `POST /api/books/borrowing/borrow-book` (the last module is dropped when it is the snake_case class name). Name every package in `Arc("Library", packages=["library"])`; undiscovered modules are silently absent.

## The slice, in order

1. **State change.** Declare the event (`@event_type` over a dataclass) and the command (`@command`) whose `handle` returns the event; Arc appends it (`cratis-arc-declare-command`). Mark the target key with `Field(json_schema_extra={"key": True})`. Guard the decision on a read model or a concurrency scope, not on a bare read.
2. **State view.** A `@projection` (or `@reducer`) builds the read model; a `@query` in the `@read_model` class serves it (`cratis-chronicle-project-view`, `cratis-arc-expose-query`).
3. **Reaction.** A `@reactor` for side effects, idempotent (`cratis-chronicle-react-to-fact`).
4. **Specifications.** `CommandScenario` with `FakeEventStores` for the command; prove projections, reducers and reactors against a development kernel (`cratis-specifications-exercise-backend`).
5. **Client.** `cratis-arc proxies` for the frontend (`cratis-arc-generate-proxies` where installed).

## Gates

`ruff check . && ruff format --check .`, `mypy` on the sources and `pytest`, as the repository defines them. Done when the command answers `200` over HTTP, the event is in the log, the read model reflects it after catch-up (it is eventually consistent), and the generated proxy compiles.

## Not supported in this SDK

Aggregates, relational storage, observable queries over Chronicle read models, OpenAPI, MCP exposure and telemetry. Observe a MongoDB collection that Chronicle projects into for live views.
