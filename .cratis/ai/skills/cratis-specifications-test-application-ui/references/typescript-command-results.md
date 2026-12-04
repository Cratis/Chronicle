<!-- cratis-ai-managed: skills/cratis-specifications-test-application-ui/references/typescript-command-results.md -->
# Stub Arc command outcomes

Stub separate resolved `CommandResult` values where the UI differs: accepted (`isSuccess`), unauthorized (`isAuthorized` false), invalid (`isValid` false with the relevant `validationResults`), and captured exceptions (`hasExceptions` true). Use `CommandResult.empty` for a successful result when the view does not need a response, `CommandResult.validationFailed(findings)` for an invalid result, and `CommandResult.failed(messages)` for captured exceptions. For denial, use the existing fixture with `isAuthorized` false. Assert the visible reaction to each, such as field errors for invalid input. A resolved `hasExceptions` result does not enter a promise rejection path; test rejected promises separately.

## Isolate suspense query scenarios

In a suspense query suite, unmount, then clear the cache for the hooks under test: `clearSuspenseQueryCache()` for snapshots and `clearSuspenseObservableQueryCache()` for observable queries. Unmounting alone does not reset the shared caches.
