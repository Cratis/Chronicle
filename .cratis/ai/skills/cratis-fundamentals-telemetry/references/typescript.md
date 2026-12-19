<!-- cratis-ai-managed: skills/cratis-fundamentals-telemetry/references/typescript.md -->
<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# Application telemetry in TypeScript

Not supported in this SDK: declared typed instruments, typed meters and activity sources, meter scopes and the Cratis host telemetry setup. Do this instead:

- Create instruments and spans with `@opentelemetry/api`: `metrics.getMeter('Contoso.Reporting')` and `trace.getTracer('Contoso.Reporting')`, created once per module, never per call.
- Start the host SDK and its exporters, and name the signals, as `cratis-observability` describes for TypeScript.
