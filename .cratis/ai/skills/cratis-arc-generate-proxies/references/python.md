<!-- cratis-ai-managed: skills/cratis-arc-generate-proxies/references/python.md -->
# Python: generate TypeScript proxies

Prerequisite: a hosted Arc application (`cratis-arc-host-application`). Run from the project folder so the module imports.

```shell
cratis-arc proxies --app library.app:arc --output frontend/src/api
```

- `--app module:attribute` names the `Arc` object or a function returning one. Options: `--segments-to-skip`, `--beside-source` (write each proxy beside the Python file that declares it), `--keep-stale`, `--dry-run`. Put settings in `[tool.cratis-arc]` of `pyproject.toml` (`app`, `proxies`, `segments_to_skip`, `beside_source`, `remove_stale`) so bare `cratis-arc proxies` and `cratis-arc build` work. `cratis-arc build` also writes the event model and, with the availability extension, the availability manifest; `cratis-arc routes` lists routes.
- Output is one file per command and query in a folder per namespace, with an `index.ts`. Types map as `str` to `string`, numbers to `number`, `UUID` to `Guid`, `date` to `DateOnly`, `datetime` to `Date`, a concept to its primitive, `T | None` to optional `T`, a union to `any`. Pydantic constraints become validators.
- Generated files start with a `@generated` marker and hash; never hand-edit them. Unmarked destination files block generation except for a handwritten `index.ts`, which the generator updates with missing exports. Cleanup scans the configured output root for obsolete marked TypeScript files, not just files from this application. Keep the root exclusive to this generator, even with `--beside-source`, or disable cleanup with `--keep-stale`. Regenerate after changing a command, query or model; commit the output or generate it in the frontend build.
- A handler returning `Result[T, ValidationResult]` responds with `T` but its proxy declares no response type.
- From code: `generate_proxies(arc, output)` (raises `ProxyGenerationError`); `render_proxies(arc)` returns the files unwritten.
- `--dry-run` previews writes and removals but exits `0` even when it finds changes. For a drift gate, regenerate in a disposable checkout and compare the output. After actual generation, type-check the frontend against it.
