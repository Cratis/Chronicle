<!-- cratis-ai-managed: skills/cratis-screenplay-onboard-workspace/references/smallest-model.md -->
# Smallest complete model

## Contents

- When to use it
- The model
- Prove it
- What each part is for
- Avoid

## When to use it

Use it as the shape of a first slice, or to prove that a new toolchain compiles, gates and runs specifications end to end. It is one module, one feature and one `StateChange` slice: a command with one rule, the event it produces, a screen that issues the command, and one accepted and one refused specification. Names are illustrative.

It is not a starting template for a real application. Real slices come from the agreed timeline (`cratis-screenplay-declare-slice`).

## The model

Run `screenplay init model/` for a fresh root. In `model/application.play`, keep the two directives shown below and replace the starter comment with the example from `concept PlotId` onward. The expected output below holds only for a root containing just this model.

To adapt it into an existing application, keep that application's entry point and root directives, and move `concept PlotId` together with the module: the module does not compile without it. The file and specification counts then cover the whole loaded model, not these two specifications.

```play
reaction batches atomic
command reads protected

concept PlotId : Uuid

module Greenhouse
  feature Watering
    slice StateChange ScheduleWatering
      command ScheduleWatering
        plotId  PlotId identifier
        minutes Int
        validate
          minutes > 0 message "Minutes must be positive"
        produces WateringScheduled
          for plotId
          minutes = minutes

      event WateringScheduled
        minutes Int

      screen WateringPlan
        action ScheduleWatering for screen

      specification SchedulingTenMinutes
        when ScheduleWatering
          plotId  = "11111111-1111-4111-8111-111111111111"
          minutes = 10
        then WateringScheduled
          for "11111111-1111-4111-8111-111111111111"
          minutes = 10

      specification RefusingZeroMinutes
        when ScheduleWatering
          plotId  = "11111111-1111-4111-8111-111111111111"
          minutes = 0
        then error "Minutes must be positive"
```

Indentation is the structure. Indent with spaces: a tab reports warning `PLAY0006`.

## Prove it

Run both commands on the fresh root, in this order:

1. `screenplay <root> --warnaserror --no-gate-file`. `--no-gate-file` keeps the run independent of a `screenplay.json` in a folder above the root: a fresh subfolder inherits the nearest one up to the repository boundary, and an inherited scope that this model lacks makes the check exit `2`. Expect `1 file(s) compiled - 0 error(s), 0 warning(s)` and exit `0`.
2. `screenplay specs <root>`. Expect a `passed:` line for each of the two specifications, the summary `2 discovered, 2 selected, 2 executed; 2 passed, 0 failed, 0 unsupported` and exit `0`.

The test run also prints information `PLAY0269` for the screen: screens are deferred from the backend executable model by default and enter it only when explicitly admitted (`screenplay export --format esm --screens`, or the `screens` argument of an MCP executable-model read). It is not a failure.

Without the .NET tool, run the same two commands, with the same flags, through the Docker image, as in the skill's default path.

## What each part is for

- **`reaction batches atomic`**: each reaction's production batch succeeds or fails as a whole, so a rejected later item cannot leave an accepted prefix.
- **`command reads protected`**: lets commands make protected reads from read models; without it, those reads are refused when the model binds. Each directive belongs once in the root document, and imported documents inherit both.
- **`plotId PlotId identifier` and `for plotId`**: the identifier names the event source, and `for` appends the event there. The event does not repeat the identifier as a property.
- **`produces` mappings**: every event property is mapped explicitly (`minutes = minutes`); nothing is copied by name.
- **`validate` with `message`**: the rule the command promises. `RefusingZeroMinutes` expects exactly that message.
- **`screen` with `action … for screen`**: something that issues the command. Without it, the command reports warning `PLAY0533` and step 1 exits `1`.
- **Two specifications**: one accepted case that states the destination (`for`) and every event property, and one refusal for the rule. More shapes: `cratis-screenplay-specify-outcome`.

## Avoid

- Removing the screen, or dropping `--warnaserror`, to get a clean run. Model how the command is issued (`cratis-screenplay-model-interaction`).
- Treating a passing run as an accepted model. It proves that the model compiles and that these two scenarios hold; the executable and target verdicts belong to `cratis-screenplay-accept-model`.
- Keeping the `Greenhouse` names in a real model.
