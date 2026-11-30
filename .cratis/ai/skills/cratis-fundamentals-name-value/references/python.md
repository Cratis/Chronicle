<!-- cratis-ai-managed: skills/cratis-fundamentals-name-value/references/python.md -->
# Python caller

Python is a contract consumer here, not a released Arc application SDK. For a UUID-backed concept, send the scalar UUID string described by the owning service, not an object with a `value` field. Round-trip through that service and verify it returns the same identity; if it rejects the value, inspect the actual contract rather than importing another SDK's concept class.
