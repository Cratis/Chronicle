<!-- cratis-ai-managed: skills/cratis-chronicle-inspect-observer/references/python.md -->
# Python: inspect an observer

The Python client cannot list observers, replay them or read failed partitions. Use the Chronicle CLI or the Workbench against the running kernel (`cratis-chronicle-cli-operations`), after confirming the host, event store and namespace. From Python, the observable symptom is a reducer or reactor method that raises: it fails only its event source's partition and the kernel retries it, so inspect the matching failed-partition attempt in the CLI or Workbench for the exception.
