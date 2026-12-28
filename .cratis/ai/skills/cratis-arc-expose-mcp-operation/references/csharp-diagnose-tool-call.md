<!-- cratis-ai-managed: skills/cratis-arc-expose-mcp-operation/references/csharp-diagnose-tool-call.md -->
# Diagnose a tool call

Work top to bottom. Steps 3 to 9 follow the order of MCP admission. The capability gate runs before step 3 and can also return 400 `invalid_request`, 401 `unauthorized` or 403 `forbidden`, with no audit record, so a status alone does not tell which layer refused. Refusals are JSON bodies of the form `{"error":"<code>"}`. Do not relax authorization to make a probe pass.

1. **Host fails to start.** Fix the first error:
   - Capability hosting is not enabled, or its endpoint group has no port assigned.
   - A receiver option is invalid for the profile; the message names the option. Both OAuth profiles need the public origin, the resource (public origin plus path) and at least one authorization server.
   - A tool name is invalid, declared twice or taken by a server-registered tool; a description is blank.
   - The exposed operation is unknown: the command has no handler or the query method name is wrong.
   - An exposed command requires approval.
   - An exposed command or query has no scope for its kind: neither the application name nor the matching explicit read or write scope is set.
   - A curated tool has an empty or blank scope set, a write tool has a set (primary or alternative) without a configured write scope, or an output schema does not describe an object.
   - Arc validates authorization declarations of every discovered command and query at startup, so an operation that is not exposed can also be the cause.
2. **Cannot connect.** The endpoint exists only on the capabilities port. Check that a listener is bound to that port, separately from the endpoint group assignment. A gated port also refuses anonymous health probes.
3. **403 `origin_not_allowed`.** The request carried an Origin header that is not the public origin or an allowed origin, carried several, or carried a value that is not an origin. Add the exact browser origin. The refused origin and reason are logged at debug level as event `5101`.
4. **401 `unauthorized`.** No accepted credential: none was sent, it is expired or revoked, it holds a scope outside the PAT allowed scopes, or it is valid but of a kind the profile does not accept (a PAT on OAuth-only, an OAuth grant on PAT-only, any browser session). The challenge is a bearer realm (the application name, when set) under PAT-only and the metadata location under the OAuth profiles.
5. **405 `method_not_allowed`.** A GET or DELETE on the tool path; the response carries `Allow: POST`.
6. **413 `request_too_large`.** The body exceeds the configured limit.
7. **400 `invalid_request`.** Invalid JSON, a duplicated member at any depth, or a batch array. Send one JSON-RPC object.
8. **403 `insufficient_scope`.** The caller holds neither the tool's required set nor any complete alternative set. `WWW-Authenticate` lists the required scopes, plus the metadata location when an OAuth caller can step up. A PAT can only hold scopes on the allowed list: add the scope there and issue a new token. A scope with `*` or an `admin` or `approve` segment can never be added, so no PAT can call a tool that requires one.
9. **403 `{"error":"forbidden"}` without a `WWW-Authenticate` header.** Two layers send this body, and neither gives a tool result or a reason. Check both:
   - The capability gate refused the caller before step 3, for example because the tenant membership check denied the person or the caller's principal kind is not allowed. There is no call audit record.
   - A tool authorizer returned `false` or threw at admission, before the MCP server read the request. The call audit records outcome `not_allowed` for the tool. A cancelled request is not refused this way: the cancellation propagates with no record.
10. **Tool absent from the list.** List with the actual caller; the host's catalog is not evidence that this caller can see the tool. Causes: the caller lacks the scopes, an authorizer hides it, the availability gate decides it is unavailable, or it was never exposed. Startup warning `5103` names a tool scope that the PAT allowed scopes lack: no PAT can see that tool until the scope is allowed. Scopes with `*` or an `admin` or `approve` segment can never be allowed for a PAT.
11. **HTTP 200 but the call failed.** Inspect the tool error flag and the outcome; a tool-level refusal is not a successful write.
    - Invalid arguments: an argument is missing, mistyped or not in the input schema.
    - Scope or permission text: the check failed again at dispatch, or the operation's own authorization refused (outcome not authorized).
    - Outcome not valid: command validation failed; read the validation results.
    - Not available on this host: a streaming query, or a replaced command or query pipeline.
    - Outcome with reason `NotAvailable`: an availability gate refused the operation; the outcome says whether a retry can succeed.
    - Generic failure: the operation threw, or a curated tool returned a malformed result. The server log has the cause; the message is never returned to the caller.
12. **Trace a call.** Information event `5102` records each call to a catalog tool: the tool name and kind, person and tenant identifiers when present, credential identifier and kind, outcome and correlation identifier; never the credential secret, arguments or results. Restrict access and retention: person and tenant are personal data. A tool registered directly on the MCP server (`ExclusiveTools` off) never reaches the catalog dispatcher, so it has no `5102` record: give it its own audit.

## Audit outcomes

| Outcome | Meaning |
|---|---|
| `succeeded` | The tool ran and returned a result. |
| `failed` | The tool ran and returned a tool error, such as a validation or authorization failure of the operation. |
| `invalid_arguments` | The arguments did not match the input schema. |
| `malformed` | A curated tool returned a result that breaks the result rules. |
| `error` | The tool threw, including a cancellation while the tool ran. |
| `insufficient_scope` | A verified caller lacked the tool's scopes (the 403 in step 8). |
| `not_allowed` | A tool authorizer refused a verified caller: at admission (the authorizer 403 in step 9) or at dispatch (a tool error). A capability gate 403 has no record. |

The audit covers catalog tools only. Requests rejected before a tool is identified have no record: a capability gate refusal, a refused origin, no accepted credential, a wrong method, an oversized body or a malformed body. Calls to tools registered directly on the MCP server have no record either and need their own audit.
