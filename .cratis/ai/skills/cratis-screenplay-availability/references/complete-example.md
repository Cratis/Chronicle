<!-- cratis-ai-managed: skills/cratis-screenplay-availability/references/complete-example.md -->
<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# Combine an availability with a provided value

This feature is offered on Plus in the configured region. The module's literal provider supplies a value to both kinds of request without needing a command input or query argument. A persona's `audience` line helps readers understand the intended audience; it does not grant membership.

```screenplay
audience Plus
  description "Customers on the Plus package"

availability DataQuality
  description "Vessel reporting on Plus in the Nordics"
  for Plus
  when $context.region == "Nordics"

persona FleetManager
  audience Plus

module Fleet
  provide region String from "Nordics"

  feature Vessels
    available with DataQuality

    slice StateChange RegisterVessel
      command RegisterVessel
        vesselId Uuid identifier
        name String
        produces VesselRegistered
          for vesselId
          name = name

      event VesselRegistered
        name String

      screen RegisterScreen
        action RegisterVessel for screen

    slice StateView Vessels
      query VesselByKey => Vessel optional
        by vesselId Uuid

      readmodel Vessel
        vesselId Uuid key
        name String

      projection Vessels => Vessel
        from VesselRegistered
          vesselId = $eventSourceId
          name = name
```

When a condition needs a per-record value instead of a literal, source it from an independent keyed snapshot query at the consuming slice. Do not use the gated query itself to resolve the context it needs to evaluate its own gate. Use `$context.command.<key>` for a command and `$context.arguments.<key>` for a query.
