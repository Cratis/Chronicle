<!-- cratis-ai-managed: skills/cratis-observability/references/troubleshooting.md -->
<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# Troubleshooting

Check in this order: provider or native handler running, scope or instrument subscribed, sampling, exporter destination and protocol, then backend ingestion. First confirm the signal belongs to your SDK; use its verification section for the expected names and trace shape.

| Symptom | Check |
| --- | --- |
| No client spans or application metrics | Verify the host started telemetry before the first operation, subscribed the right scopes or attached the native handlers, and exercised an instrumented path. The kernel's source does not enable client instrumentation. |
| No kernel spans or metrics | Configure the kernel separately (see [Chronicle kernel export](chronicle-kernel-export.md)). Verify that the endpoint enables the intended signal and is reachable from the kernel. |
| No export | Check that export is not disabled, the endpoint and protocol match the collector, and the trace sampler or upstream parent allows recording. Sampling does not explain missing metrics or logs. |
| Separate client and kernel traces | See Trace propagation in your language reference. If supported, check context injection and extraction and whether an intermediary strips trace headers. |
| Observer or reactor spans not under the append | Observer delivery is separate work. Search by observer ID, event store, namespace and sequence; check in your language reference whether the client emits a handler span. |
| Correlation search misses spans or logs | Check which operations and keys your SDK records. Where the context propagates, use the trace ID for parentage and correlation ID for business lookup. |
| Duplicate signals | Check for two providers, processors or exporters of the same signal. If one instrument publishes under two names, query just one. |
| Metric series stop growing or show `otel.metric.overflow=true` | Check any SDK cardinality limit and remove unbounded dimensions before raising it. |
| Wrong `service.name` | Check the emitting process's resource configuration and the SDK's precedence rules. The kernel reports `Chronicle`. |
| Protected values in telemetry | Inspect attributes, exception events, status descriptions and formatted logs. Event source ID policy covers only that attribute. Keep sensitive values out at the source and filter the remaining fields before they reach the backend. |
| Client and kernel hashes differ | Check the SDK's hash format and key requirements in Event source ids. The kernel's automatically generated key is not shared between processes. |
| Startup fails after configuring export | Review the SDK's settings and confirm endpoint syntax, protocol and any required hash key. |
