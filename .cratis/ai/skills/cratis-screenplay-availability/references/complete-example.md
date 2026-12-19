<!-- cratis-ai-managed: skills/cratis-screenplay-availability/references/complete-example.md -->
<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# Availability examples

## Contents

- Combine an availability with a provided value
- Persona audiences and grouped gates
- Gate on fields of a record

Names in the examples (`Fleet`, `Vessel`, `Plus`, `Preview`, `EarlyAccess`, `PilotAccess`, `region`) are illustrative.

## Combine an availability with a provided value

This feature is offered on Plus in the configured region. The module's literal provider supplies a value to both kinds of request without needing a command input or query argument. A persona's `audience` line helps readers understand the intended audience; it does not grant membership.

```screenplay
audience Plus
  description "Customers on the Plus package"

availability NordicPlus
  description "Vessel reporting on Plus in the Nordics"
  for Plus
  when $context.region == "Nordics"

persona FleetManager
  audience Plus

module Fleet
  provide region String from "Nordics"

  feature Vessels
    available with NordicPlus

    slice StateChange RegisterVessel
      command RegisterVessel
        vesselId Uuid identifier
        name     String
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
        name     String

      projection Vessels => Vessel
        from VesselRegistered
          vesselId = $eventSourceId
          name     = name
```

When a condition needs a per-record value instead of a literal, source it from a keyed snapshot query at the consuming slice. On an Arc host, which is what Stage renders, key it with `$context.arguments.<key>` for a command and for a query alike; `$context.command.<key>` is always absent there.

## Persona audiences and grouped gates

A persona lists every audience it is in, one `audience` line per membership. The audience declaration itself accepts only an optional `description`. The persona list is for the board, Studio and documentation, and is absent from the executable model. Do not invent member or grant events in the model; GuestList owns the actual changes at runtime.

The excerpt leaves out the declarations of `Preview`, `EarlyAccess` and the `PilotAccess` availability. A real model declares them, or the compiler warns (`PLAY1135`, `PLAY1136`) and the gate stays closed.

```screenplay excerpt
persona Operator
  audience Plus
  audience Preview

availability Rollout
  description "Plus customers in the preview or early access"
  for Plus and (Preview or EarlyAccess)
  when $context.region == "Nordics"

module Fleet
  feature Vessels
    available with Rollout or PilotAccess
```

- `for`, `when` and `with` take one form per line. To mix forms, name them in an `availability` block and gate with `with`.
- In `for` and `with` lines, `and` binds before `or`; use parentheses when the grouping would otherwise change the offered audience. `not` is legal only on an audience name in a `for` line (it binds before `and`); `with not Rollout` is an error. `with Rollout or PilotAccess` combines named availabilities.
- A `when` line is one condition with its own `and` and `or`. It combines conditions, not audience or availability names.

## Gate on fields of a record

Provide the record from a keyed snapshot query, then compare its typed fields. An absent record leaves the gate closed.

```screenplay excerpt
slice StateView VesselSnapshot
  query VesselByKey => Vessel optional
    by vesselId Uuid

  readmodel Vessel
    vesselId Uuid key
    hasReported Bool
    isRetired Bool

slice StateView VesselReport
  provide vessel Vessel optional from query VesselByKey by $context.arguments.vesselId
  available when $context.vessel.hasReported == true and $context.vessel.isRetired == false
```

For a gated command, provide the same record at the command's slice. An Arc host hands the command's input to the provider as `arguments`, so the line is the same: `provide vessel Vessel optional from query VesselByKey by $context.arguments.vesselId` reads the command's `vesselId` property. The model language's `$context.command.vesselId` is never supplied by an Arc host.
