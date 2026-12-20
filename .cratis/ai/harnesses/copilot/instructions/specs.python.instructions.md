---
applyTo: "**/tests/**/*.py,**/test_*.py,**/*_test.py,**/conftest.py"
paths:
  - "**/tests/**/*.py"
  - "**/test_*.py"
  - "**/*_test.py"
  - "**/conftest.py"
audience: public
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/specs.python.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Python specs

- Use `pytest`; follow the repository's existing layout (`tests/test_<subject>.py`) and name each case for the behavior (`test_refuses_a_borrowed_book`), never `for_`/`when_` folders, which are C# and Elixir conventions.
- Drive an Arc command or query through `cratis_arc.testing.Scenario` and a command that appends events through `cratis_arc_chronicle.testing.CommandScenario`, so binding, validation, authorization and the append run for real; call a pure function directly. Never test both layers for one decision.
- Assert the outcome a caller sees: on acceptance the new event, its event source and distinguishing fields, not seeded history; on refusal the validation, authorization or constraint kind and that nothing was appended, not a generic failure.
- Fakes (`FakeEventStores`) do not run reactors, reducers or projections; prove those against a development kernel in a test marked for it, skipped when its connection string is absent, and report them unproven when it did not run.
- Use `pytest-asyncio` in the mode the repository configures; never `asyncio.run` inside a test, never `sleep` to wait for an effect (await the condition with a timeout), and build fresh state in a fixture rather than module globals, because shared mutable state leaks between cases.
- Confirm a scoped `pytest` run reports a nonzero count before trusting a green run.

Mechanism: `cratis-specifications-exercise-backend`.
