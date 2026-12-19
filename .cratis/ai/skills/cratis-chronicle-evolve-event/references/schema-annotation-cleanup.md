<!-- cratis-ai-managed: skills/cratis-chronicle-evolve-event/references/schema-annotation-cleanup.md -->
# Clean up annotation-only schema differences

Registration tolerates schema differences that are only annotations, but it
never removes annotations already stored, and upgrading the kernel or the
clients does not remove them either. Never fix them with a new generation, a
storage edit, or deleting and re-registering the type. Use the kernel's
EventTypes administration operations instead.

## Steps

1. **Inspect:** query `GetEventTypesWithAnnotations` with
   `{ "EventStore": "<store>" }`. It is read-only, needs the same store-read
   permission as other event type inspection, checks every stored generation,
   and returns only affected generations as `EventTypeId`, `Generation` and
   `Keywords`.
2. **Clean up:** run the command `NormalizeEventTypeSchemas` with
   `{ "EventStore": "<store>", "EventTypeIds": ["<id>", ...] }`. Always pass a
   non-empty `EventTypeIds` list: a missing or empty list selects every event
   type in the store. The system event store is rejected. It needs the same
   store-management permission as creating an event type.
3. **Check the result:** check `IsAuthorized`, validation results and exception
   messages before treating either call as successful.
4. **Confirm:** `Response.Changed` lists only the generations actually
   rewritten, with the keywords removed. Run the query again; repeating the
   command with nothing left to clean returns an empty `Changed`.

## Effect

- Only `deprecated`, `contentEncoding`, `examples` and `$comment` are removed,
  and only where they are schema keywords.
- `title`, `description`, validation constraints, values inside `default`,
  `const` and `enum`, and properties that happen to have those names are kept.
- Generations are replaced in place: no new generation, no appended events,
  event content untouched. Caches are invalidated only for the event types that
  changed.
- A failure is returned as an error, but earlier replacements may already be
  done, so inspect again and retry after fixing the cause.
- Do not run it alongside other schema edits or registrations.

## How to call it

There is no CLI command, Workbench view or client SDK method for this. Call the
gRPC service `Cratis.Chronicle.Contracts.EventTypes.EventTypes` on the kernel's
gRPC endpoint, for example with `grpcurl` (the kernel serves gRPC reflection).
Send `Authorization: Bearer <token>` with a token from the approved credential
mechanism, and keep the token out of shell history. Add `-insecure` only for a
local development kernel with a self-signed certificate; against a deployed
kernel, use its trusted TLS endpoint without `-insecure`.

```sh
grpcurl -insecure -H "Authorization: Bearer ${CHRONICLE_ACCESS_TOKEN}" \
  -d '{"EventStore":"orders"}' localhost:35000 \
  Cratis.Chronicle.Contracts.EventTypes.EventTypes/GetEventTypesWithAnnotations

grpcurl -insecure -H "Authorization: Bearer ${CHRONICLE_ACCESS_TOKEN}" \
  -d '{"EventStore":"orders","EventTypeIds":["OrderPlaced"]}' localhost:35000 \
  Cratis.Chronicle.Contracts.EventTypes.EventTypes/NormalizeEventTypeSchemas
```
