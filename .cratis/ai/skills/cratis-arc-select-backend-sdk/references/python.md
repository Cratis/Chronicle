<!-- cratis-ai-managed: skills/cratis-arc-select-backend-sdk/references/python.md -->
# Python: Arc for Python

`cratis-arc` is the Arc CQRS framework on ASGI (Starlette) with Pydantic models; it follows the language-neutral Arc HTTP contract, so `@cratis/arc`, `@cratis/arc.react` and Cratis Components work with it unchanged. It is not on PyPI; Python 3.11 or newer.

```shell
python -m pip install "cratis-arc[server] @ git+https://github.com/Cratis/Arc.Python#subdirectory=Source/arc"
python -m pip install "cratis-arc-chronicle @ git+https://github.com/Cratis/Arc.Python#subdirectory=Source/arc_chronicle"
python -m pip install "cratis-arc-mongodb @ git+https://github.com/Cratis/Arc.Python#subdirectory=Source/arc_mongodb"
```

Install only the packages the service uses: `cratis-arc` (core, ASGI host, identity, tenancy, availability, event model, proxy generation, `cratis-arc` CLI), `cratis-arc-chronicle` (commands append events, read models injected) and `cratis-arc-mongodb` (tenant-aware collections and change-stream observable queries). Add `@<release-tag-or-commit>` to each requirement in a project that must not follow the default branch.

Choose it for a Python backend that browsers or other Cratis clients call over the Arc HTTP contract. Choose another SDK when the service needs what Python lacks.

## Not available

Relational databases or an ORM (use MongoDB or your own store as a service), observable queries over Chronicle read models (observe the MongoDB collection Chronicle projects into), OpenAPI, MCP exposure, command operations, analyzers, telemetry, localization and identity-provider integrations beyond forwarded identity headers and your own authentication handlers. Do not emulate these with another language's guidance: name the gap and choose a supported SDK for that part.

Start with the Python references of `cratis-arc-host-application` and `cratis-arc-declare-command`.
