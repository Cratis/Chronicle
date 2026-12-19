---
applyTo: "**/*.py,**/pyproject.toml"
paths:
  - "**/*.py"
  - "**/pyproject.toml"
audience: public
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/python.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Python conventions

Write idiomatic, typed Python; never carry over C# layouts (`I` prefixes, `Async` suffixes, one type per file by reflex, specification base classes). The repository's `pyproject.toml` and README define the supported Python, layout and exact commands. `cratis-chronicle-select-client` (profile `cratis/application`) and `cratis-arc-select-backend-sdk` (profile `cratis/application`) choose the Cratis SDK; `specs.python` shapes tests.

- Treat `requires-python` as the supported minimum, not your interpreter: verify every syntax feature and standard-library API against it, and never raise it incidentally. Chronicle's client supports older interpreters than Arc's, so check which package a module belongs to.
- In a Cratis repository, start every `.py` file with the two-line header `# Copyright (c) Cratis. All rights reserved.` / `# Licensed under the MIT license. See LICENSE file in the project root for full license information.` A repository built on Cratis uses its own header, or none.
- Annotate every public signature and keep `mypy` clean; ship `py.typed` from a library. Use `X | None`, never a mutable default argument, and `from __future__ import annotations` only where the repository's runtime annotation readers (Pydantic, Arc and Chronicle resolve annotations) still work, because a forward reference they cannot resolve fails at registration, not at import.
- Model facts and values as frozen dataclasses or Pydantic models, and a domain identity as a `@concept` over its primitive (`cratis-fundamentals-concept`, profile `cratis/application`), never a bare `str` or `UUID` in a public signature. Wire names are camelCase and Python names snake_case; never hand-write the conversion.
- Use `async` end to end on a request or consumer path: never call blocking I/O, `time.sleep` or `asyncio.run` inside a coroutine, never leave a task unreferenced, and bound work with a timeout. Keep each `asyncio.create_task` owned, awaited or cancelled on shutdown, because an orphaned task swallows its exception.
- Raise specific exceptions for failures a caller can act on and return a result for expected refusals; never `except Exception: pass`, and never catch `BaseException` or `CancelledError` without re-raising it.
- Never build a command, query, path or URL by string concatenation of input, and never `eval`, `exec` or unpickle untrusted data. Keep secrets out of source, logs, `repr` and error messages; read them from the environment or the host's secret store.
- Run the repository's `ruff check`, `ruff format --check`, `mypy` and `pytest` for affected packages, and report any tool that is missing or unconfigured. Put dependencies in `pyproject.toml`, commit the lock file the repository already uses, and never `pip install` into the system interpreter.
