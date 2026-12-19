<!-- cratis-ai-managed: skills/cratis-specifications-exercise-backend/references/python.md -->
# Python: exercise a backend

Prerequisite: `pytest` and `pytest-asyncio` (the repositories use auto mode); install the dev dependencies from the project's `pyproject.toml`, never into the system interpreter.

## Arc commands and queries

`cratis_arc.testing.Scenario` runs them in process through the same pipelines as HTTP (availability, filters, authorization, binding, validation, `provide`, `handle`), so no server is needed:

```python
import pytest
from cratis_arc import Arc
from cratis_arc.testing import Scenario, user

@pytest.fixture
def scenario() -> Scenario:
    return Scenario(Arc("Library", packages=["library"]))

async def test_refuses_a_short_name(scenario: Scenario) -> None:
    result = await scenario.validate(RegisterAuthor.model_construct(name="A"))
    assert not result.is_valid
    assert result.validation_results[0].members == ("name",)

async def test_registers_as_an_admin_in_a_tenant(scenario: Scenario) -> None:
    as_admin = scenario.as_user(user("u1", "Ada", roles=["Admin"])).in_tenant("acme")
    assert (await as_admin.execute(RegisterAuthor(name="Ada"))).is_success
```

- `execute(command)`, `validate(command)`, `perform(query, page=, page_size=, sort_by=, sort_direction=, **arguments)`, `as_user(principal)`, `in_tenant(id)`, `context()`. Commands make a JSON round trip, so build an invalid one with `model_construct`. Without a principal the caller is anonymous.
- To check statuses, headers and wire shape use Starlette's `TestClient(arc.asgi())` inside a `with` block so startup and shutdown run.

## Commands that append events

```python
from cratis_arc_chronicle import Chronicle
from cratis_arc_chronicle.testing import CommandScenario, FakeEventStores

stores = FakeEventStores()
stores.unique("unique-isbn", BookAdded, "isbn")
arc = Arc("Library", packages=["library"]).use(Chronicle(event_stores=stores))
scenario = CommandScenario(arc)
scenario.given(book_id, BookAdded(title="Dune", isbn="978-0441013593"))
scenario.given_read_model(BookLoans, book_id, BookLoans(title="Dune"))
await scenario.execute(BorrowBook(book_id=book_id, borrower="ada"))
scenario.should_have_appended(BookBorrowed(borrower="ada"), event_source_id=book_id)
```

- Also `should_not_have_appended`, `should_have_constraint_violation(name)` and `should_have_concurrency_violation()`; `stores.fail_next_append("...")` simulates a kernel error. Appends record correlation, causation and identity, and constraints and concurrency scopes are checked.
- The fakes do not run reactors, reducers or projections: give a command the read models it reads with `given_read_model`. Prove those artifacts against a development kernel in a test marked `chronicle` that skips when `CHRONICLE_CONNECTION_STRING` is absent, and report them unproven when it did not run.

## MongoDB

`cratis_arc_mongodb.testing` (`mongodb_url`, `is_available`, `unique_database`, `drop_databases`) gives each run its own databases; skip when `MONGODB_URL` is unset or nothing answers, and drop the databases in fixture teardown. Observable queries need a replica set.

## Plain Chronicle client

Declare events as dataclasses, call reducers and reactor methods directly as functions for pure logic, and prove registration, appends and read models against a disposable development kernel (`docker run --rm -p 127.0.0.1:35000:35000 cratis/chronicle:latest-development`), skipped when it is absent.

Done when a scoped `pytest` run reports a nonzero count and each refusal asserts its kind (validation, authorization, constraint, concurrency) and that nothing was appended.
