<!-- cratis-ai-managed: skills/cratis-screenplay-author-extension/references/runtime-details.md -->
# Runtime details for extension backends

Read this when a backend raises triggers, answers late, serves inbound HTTP or backs a placed component. It gives the exact statuses, limits and refusals behind the runtime rules in the skill.

## Triggers

A backend raises a trigger through the host services of an ability call; the deduplication key defaults to that invocation's idempotency key. An SDK's HTTP route handler cannot raise one (see Inbound HTTP); a backend on the raw protocol may raise while it handles a delivery. A raised trigger resumes workflow runs waiting for `<System>.<Trigger>` about the same correlation key. It starts no reactions and is not remembered, so a raise that resumes nothing is answered `NOT_ROUTED`. Passing a correlation key is C#-only; from other SDKs a raise resumes nothing. Deduplicate before raising: Stage does not deduplicate resumes. Statuses: `RAISED`, `UNKNOWN_TRIGGER`, `NOT_ROUTED`, `REFUSED`.

## Answers later

For an ability marked `answers later`, return *accepted* and keep the invocation id. Answer later through host services with the outlet (`returned` or a declared outcome), a payload, and the kept id when answering from another call. Statuses: `ANSWERED` (repeat is harmless), `UNKNOWN_INVOCATION`, `NOT_WAITING`, `FORBIDDEN`, `UNKNOWN_OUTLET`. Unanswered invocations leave through `expired`.

## Inbound HTTP

Stage matches `/extensions/<System>/<path>` against a registered route prefix on a path boundary. GET, HEAD and OPTIONS pass through and return the backend's answer. POST, PUT, PATCH and DELETE are stored and answered `202` with an empty body before delivery, so a write cannot serve a synchronous challenge. Ingress answers `413` over 1 MiB and `503` with `Retry-After` when too many deliveries are open. Routes are learned at the handshake; a write to a known system with no connected backend can be accepted before route checking. If no prefix matches when delivery is attempted, Stage rejects it without calling the backend.

The backend's `2xx` delivers; `4xx` other than `408`, `425` and `429` rejects (`Rejected`, with the backend's status as `responseStatus`). Other responses, timeouts and unreachable backends retry until out of attempts (`Failed`). Return `401` for an invalid signature, and read the outcome from the ledger, not from the `202`. Stage identifies the delivery by system, method, path, query and raw body, not by signature headers. Open deliveries and completed non-failed deliveries within the replay window are not dispatched again.

The body arrives exactly as sent. Stage strips `Cookie`, `Authorization`, `Host`, `Connection`, `Transfer-Encoding` and `Content-Length` from the forwarded request and strips `Connection`, `Transfer-Encoding`, `Content-Length` and `Set-Cookie` from the proxied reply. SDK route handlers do not receive host services; they cannot read a Stage secret, raise a trigger or answer an invocation through the SDK.

## Browser calls

The component context handles HTTP for you. The semantic host does not expose these routes. In a host that maps them, diagnose calls at `/stage/extension-components/<Screen>/<System>/<Component>`:

- `GET …/settings`: the component's own system's public settings only (`404` if not placed).
- `POST …/invoke`: send `ability`, `interaction` (a stable identity for one UI action), and `input` (JSON as a string). The screen must place the component, the contract must allow the ability under `invokes`, and the signed-in person must pass the screen's policy. Stage waits up to 30 seconds: `Settled` is `200` with outcome and output; `Pending` is `202` with invocation identity. Keep the interaction identity on subsequent waits so that waiting again does not invoke twice. Refusals: `NotPlaced` `404`, `NotAllowed` `403`, `Forbidden` `401`/`403`, `Refused` `400`.

## Telemetry

Host-service logs go to category `Cratis.Stage.Extensions.<System>`. Metrics go to meter `Cratis.Stage.Extensions` as `stage.extension.<name>`, at most 64 per system. Traces continue the `extension.invoke` activity through `traceparent`. Never put secrets or personal data in messages or attributes.
