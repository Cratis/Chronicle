<!-- cratis-ai-managed: skills/cratis-arc-host-application/references/python.md -->
# Python: host an Arc application

Prerequisite: `cratis-arc` installed (see the Python reference of `cratis-arc-select-backend-sdk`).

```python
# library/app.py
from cratis_arc import Arc

arc = Arc("Library", packages=["library"])
app = arc.asgi()
```

```shell
uvicorn library.app:app --reload
# or, with the server extra:
cratis-arc serve --app library.app:arc --reload
```

- `Arc(name, packages=[...])` discovers decorated commands, read models and queries in the named packages. A module in an unnamed package is never discovered. Done when `cratis-arc routes` lists the expected routes and `GET /.cratis/commands` describes the commands.
- `--app` names the `Arc` object (or a function returning one), not the ASGI application; `--host` defaults to `127.0.0.1`, `--port` to `8000`. Settings can live in `[tool.cratis-arc]` of `pyproject.toml` (`app`, `proxies`, `segments_to_skip`, `beside_source`, `remove_stale`).
- `ArcOptions` (`route_prefix`, `segments_to_skip`, `tenancy`, `require_authentication_by_default`, `trust_forwarded_identity_headers`, `query_http_method`, `observable_keep_alive_ms`) is passed as `Arc(..., options=ArcOptions(...))`.
- Set `CRATIS_ENVIRONMENT=Development` only on a development machine: it enables exception detail, anonymous discovery and trusts forwarded identity headers. Production leaves it unset.
- Integrations plug in with `arc.use(extension)` (`Chronicle(...)`, `MongoDB(...)`). Register services with `arc.services.add_singleton`, `add_scoped` or `add_transient`; a handler declares what it needs as annotated parameters and Arc resolves each by type. A parameter nothing provides fails the operation with reason `dependencyUnavailable` (give it a default to make it optional).
- `arc.on_startup(fn)` and `arc.on_shutdown(fn)` run in the ASGI lifespan, sync or async; a failing startup callback fails the server.

## Mount into another ASGI application

Mount Arc at the root, after your own routes, and forward its lifespan or startup and shutdown callbacks (and so the Chronicle connection) never run:

```python
from contextlib import asynccontextmanager
from starlette.applications import Starlette
from starlette.routing import Mount

arc_app = arc.asgi()

@asynccontextmanager
async def lifespan(app: Starlette):
    async with arc_app.router.lifespan_context(arc_app):
        yield

app = Starlette(routes=[Mount("/", app=arc_app)], lifespan=lifespan)
```

Under a path prefix every route answers `404`; use `ArcOptions.route_prefix` instead. FastAPI has not been verified.

## Production

- Behind a proxy that rewrites the host, run uvicorn with `--proxy-headers` and `--forwarded-allow-ips` when the tenant comes from the host.
- Turn on `trust_forwarded_identity_headers` only behind ingress that strips those headers from client requests.
- In-memory state (`ObservableSubject`, in-memory availability) is per process; with several workers or replicas observe a shared store.
