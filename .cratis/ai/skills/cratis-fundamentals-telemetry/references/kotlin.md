<!-- cratis-ai-managed: skills/cratis-fundamentals-telemetry/references/kotlin.md -->
<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# Application telemetry in Kotlin

Not supported in this SDK: declared typed instruments, typed meters and activity sources, meter scopes and the Cratis host telemetry setup. Do this instead:

- Create instruments and spans with the OpenTelemetry API under the application's own scope (`openTelemetry.getMeter("Contoso.Reporting")`, `openTelemetry.getTracer("Contoso.Reporting")`), or with Micrometer under the application's own prefix.
- Configure export and naming as `cratis-observability` describes for Kotlin.
