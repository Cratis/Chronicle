<!-- cratis-ai-managed: skills/cratis-chronicle-connect-application/references/python.md -->
# Python: connect to Chronicle

Prerequisite: `cratis-chronicle` installed (see the Python reference of `cratis-chronicle-select-client`) and a reachable kernel. In an Arc application, `cratis-arc-chronicle` connects on startup; do not add a second client.

## Connect and register

```python
from cratis_chronicle import Artifacts, ChronicleClient

async def main() -> None:
    async with ChronicleClient("chronicle://localhost:35000") as client:
        store = await client.get_event_store("library")          # namespace Default
        # or: await client.get_event_store("library", "acme")
```

- `get_event_store(name, namespace)` creates the event store and namespace when missing and registers artifacts: by default every decorated class in a module that is already imported. A decorated class in a module nothing imported is never registered, so import the package or pass `artifacts=Artifacts.discover("library")` (imports the package first) or `Artifacts.of([BookAdded, BookLoansReducer])` to list exactly what registers.
- Reactors, reducers, projections and constraints are created with no arguments. Pass `Artifacts.discover(..., instance_factory=container.resolve)` to build them from your own container.
- `ChronicleClient` also takes `root_certificates` (PEM bytes), `registrant` and `connect_timeout` (default 30 seconds).
- Done when `await store.event_log.get_tail_sequence_number()` returns without raising. A failure to connect raises `ChronicleConnectionError`; wrong credentials fail at connect, not at the first append.

## Credentials and TLS

- A connection string without credentials uses the development credentials, which only a development kernel accepts. Production supplies the deployment's client id and secret (percent-encode `:` as `%3A` and `@` as `%40`), read from the environment, never from source.
- The client connects over TLS only; `tls=False` raises `InsecureTransportError`.
- `skipTlsValidation` defaults to `true`, but the client honors it only for a `localhost` or loopback kernel (it trusts the certificate presented at connect, still checking the host name). For any other host the option is ignored and the certificate must chain to a platform root or to `root_certificates`. State `skipTlsValidation=false` in production strings so intent is explicit.
- Tokens are fetched with OAuth client credentials, refreshed before expiry and sent per call. Token errors derive from `ChronicleConnectionError`; `TokenAuthorizationError` means the credentials were refused.

## Validate a connection string offline

Use the parser instead of hand-parsing the URI:

```python
from cratis_chronicle import DEVELOPMENT_CLIENT_ID, ConnectionStringError, parse_connection_string

def check_production_uri(uri: str) -> list[str]:
    try:
        options = parse_connection_string(uri)
    except ConnectionStringError as error:
        return [type(error).__name__]
    problems = []
    if options.client_id == DEVELOPMENT_CLIENT_ID:
        problems.append("development credentials; supply the deployment's identity")
    if options.skip_tls_validation:
        problems.append("certificate verification is off; add skipTlsValidation=false")
    return problems
```

- Accepted shape: `chronicle://[<client-id>:<client-secret>@]<host>[:<port>][/][?skipTlsValidation=<true|false>]`; the port defaults to `35000`. One host and client credentials only: `chronicle+srv://`, several hosts, a nonempty `apiKey`, any `auth` or any unknown query parameter is rejected. An empty `apiKey` is treated as absent.
- An IPv6 host must be bracketed (`[::1]:35000`).
- Every parser error derives from `ConnectionStringError` (a `ValueError`); classify by subclass (`UnsupportedSchemeError`, `MissingHostError`, `InvalidHostError`, `InvalidPortError`, `IncompleteCredentialsError`, `InvalidCredentialsEncodingError`, `AmbiguousAuthenticationError`, `UnsupportedOptionError`, `MalformedConnectionStringError`), never by message. None is transient.
- Report the parsed options or the error class, never the input: `str(options)` masks the secret and error messages carry no input.

A successful parse does not show that a kernel is reachable or the identity accepted.
