<!-- cratis-ai-managed: skills/cratis-security-review/references/python.md -->
# Python security review

- **Access:** every Arc command, query and observable subscription declares roles or a policy (or an explicit `allow_anonymous`); production sets `require_authentication_by_default=True` (default off); policies receive the raw body before binding, so they must not trust field shapes.
- **Identity and tenant:** forwarded `x-ms-client-principal` headers are unsigned: trust them only behind ingress that strips them from client requests. A tenant taken from a header, query string or host proves nothing about membership; require a claim or a membership policy, and confirm tenant A never reaches tenant B's MongoDB database or Chronicle namespace.
- **Secrets:** Chronicle client secrets, tokens, MongoDB URLs with credentials and API keys come from the environment or secret store, never source, logs, `repr`, exception text or idempotency keys. `CRATIS_ENVIRONMENT=Development` (exception detail, anonymous discovery) must not reach production.
- **TLS:** Chronicle's `skipTlsValidation` applies only to loopback hosts; production strings set `skipTlsValidation=false` and a private CA goes in `root_certificates`.
- **Injection:** MongoDB filters pass unknown `$` operators through as raw MongoDB, so never build a filter from request input without allow-listing its keys; no string-built shell, path or URL; no `eval`, `exec` or `pickle` on untrusted data.
- **Personal data:** the Python Chronicle client has no compliance or encryption support, so keep personal data out of events it writes, out of idempotency keys and out of logs.
- **Dependencies:** installs from Git use a reviewed release tag or commit, never an unmerged branch.
