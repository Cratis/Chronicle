<!-- cratis-ai-managed: skills/cratis-fundamentals-telemetry/references/elixir.md -->
<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# Application telemetry in Elixir

Not supported in this SDK: declared typed instruments, typed meters and activity sources, meter scopes and the Cratis host telemetry setup. Do this instead:

- Emit measurements as `:telemetry` events under the application's own event prefix and report them through the application's metrics reporter.
- Create spans with `OpenTelemetry.Tracer.with_span/2` from `opentelemetry_api`.
- Configure export and naming as `cratis-observability` describes for Elixir.
