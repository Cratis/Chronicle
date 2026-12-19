<!-- cratis-ai-managed: skills/cratis-screenplay-model-translation/references/provenance.md -->
# Provenance

This skill uses material from the Eventmodelers Build-Kits skills by Martin Dilger and Nebulit GmbH (https://nebulit.de), with the explicit consent of Martin Dilger and Nebulit GmbH. The adapted material remains credited to them.

Source repository: https://github.com/Nebulit-GmbH/Eventmodelers-Build-Kits at commit `bfab031`. Skill paths are relative to `eventmodelers-cli/stacks/`.

| Source | Idea used | Form |
|---|---|---|
| `supabase/templates/.claude/skills/build-webhook` | An inbound webhook verifies the provider's own signature, because the provider cannot obtain an application token. | idea |
| `supabase/templates/.claude/skills/build-webhook` | The endpoint contract is written for an integrator who cannot read the code: path, payload fields, authentication header and responses, with examples taken from the model only. | idea |

An earlier version of this corpus carried the same two ideas in `cratis-screenplay-automations-and-translations`, under the same consent.

Not adopted: the function registration, configuration and local-serve mechanics; the OpenAPI block and its type table; generating an identifier when the caller omits one (it breaks the retry identity); the status codes of that stack.
