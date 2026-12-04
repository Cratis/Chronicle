---
applyTo: "**/*.ex,**/*.exs"
paths:
  - "**/*.ex"
  - "**/*.exs"
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/elixir.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# Elixir conventions

Use the project's `mix.exs` and `.formatter.exs`. Run `mix compile --warnings-as-errors`, `mix test` and `mix format --check-formatted` for affected projects. Do not assume the Chronicle dependency exports no-paren formatter rules.

- Use OTP supervision for long-lived processes and consequential async work; await actual readiness. Pass process-local context explicitly to tasks.
- Keep domain values in structs and use named tagged results for expected outcomes. Do not hide missing required input with defaults or broadly rescue failures. Map untrusted strings to a bounded set; never create atoms from input.
- Keep slices cohesive, use American English, and apply repository copyright and public API documentation conventions. See `specs.elixir` for spec shape.
- Choose client APIs through **cratis-chronicle-select-client** or **cratis-arc-select-backend-sdk**. Keep secrets out of persistent facts. Deliver external effects after append; execute an authorized follow-up command through the pipeline rather than deriving authority from the triggering event.
