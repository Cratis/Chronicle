<!-- cratis-ai-managed: skills/cratis-chronicle-select-client/references/python.md -->
# Python: the Chronicle client

`cratis-chronicle` is an experimental, async-first Python client. It is not on PyPI: install it from GitHub, which also installs the generated contracts (`cratis-chronicle-contracts`) from the Chronicle repository. Installing needs network access and `git`; Python 3.10 or newer.

Set `PYTHON_CLIENT_TAG` to a reviewed release tag before installing:

```shell
python -m pip install "cratis-chronicle @ git+https://github.com/Cratis/Chronicle.Python@${PYTHON_CLIENT_TAG:?set a reviewed release tag}"
```

Pin the client in `pyproject.toml`. The released client's generated-contracts dependency still points at Chronicle `main`; pinning the client alone does not fix the contract revision. Record the resolved contracts commit with the client revision and verify the pair against the intended kernel before using it. The capability list below describes the latest client release, not unreleased features on `main`.

Run a disposable kernel for development; everything is lost when it stops:

```shell
docker run --rm -p 127.0.0.1:35000:35000 cratis/chronicle:latest-development
```

## What it covers

| Need | Python |
|---|---|
| Connect, authenticate, reconnect | `ChronicleClient("chronicle://host:35000")` (`cratis-chronicle-connect-application`) |
| Declare and append events, tags, idempotent retry | `@event_type`, `event_log.append`, `append_once` (`cratis-chronicle-record-event`) |
| Concurrency scope, unique constraints | `ConcurrencyScope`, `@constraint` (`cratis-chronicle-constrain-append`) |
| Reducers, projections, reactors | `@reducer`, `@projection`, `@reactor`; reducers and reactors can opt in to pinned generation delivery |
| Read the event log or a read model by key | `get_for_event_source_id`, `read_models.get_instance_by_key` |

Not available in the latest release: event-type migrations between generations, passive reducers, model-bound projections, watching a read model, compliance and encryption, aggregates and units of work, seeding, jobs, webhooks, observer management, telemetry and framework integration. Do not emulate them with the generated stubs; do that work from a supported client or the Chronicle CLI, and name the gap in the change.

## Arc applications

An Arc for Python application uses `cratis-arc-chronicle`, which wraps this client: commands return events and Arc appends them (`cratis-arc-declare-command`). Do not open a second `ChronicleClient` beside it.

## Contract wheel and wire stubs

`cratis-chronicle-contracts` holds generated protobuf messages and gRPC stubs, not an application client. Importing them directly leaves registration, tokens, retries and reconnection to you; use them only for offline wire checks or contributor diagnostics against a disposable kernel, never as an application path. Never log a token or a connection string.
