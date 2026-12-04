<!-- cratis-ai-managed: skills/cratis-chronicle-record-event/references/typescript.md -->
# Append a registered Node event

For an author registration, use `@eventType()` (from `@cratis/chronicle`) on the event class and `@field(String)` (from `@cratis/fundamentals`) on its name field. Load it during artifact discovery. Send `const result = await store.eventLog.append(authorId, new AuthorRegistered(name));` using the stable author ID. Check `result.isSuccess`; do not interpret a fulfilled promise as acceptance. Preserve the refusal details without logging the event body.

The implicit ID comes from `constructor.name`. Use an explicit ID if production builds can rename the class or if you need to retain its existing event ID after a source rename. Do not mix conflicting concurrency scopes in one unit; surface the conflict rather than silently replacing one participant’s guard.
