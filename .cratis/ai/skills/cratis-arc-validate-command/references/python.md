<!-- cratis-ai-managed: skills/cratis-arc-validate-command/references/python.md -->
# Python: consume a command validation result over HTTP

There is no released Arc application SDK for Python. Use the existing HTTP
contract of the service that owns the command. If it exposes a validation
endpoint, send the same authorized payload there for early field feedback.
Treat an invalid result as a refusal; inspect its wire member paths. A valid
preflight result is not a write. Submit to the execute endpoint separately and
handle rejection there too. If no validation endpoint is exposed, rely on the
execute contract rather than duplicating server rules as a guard.
