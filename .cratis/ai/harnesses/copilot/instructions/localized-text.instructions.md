---
applyTo: "**/localization.json,**/locales/**,**/messages.*.json,**/*Mcp*/**,**/*Prompt*/**"
profile: application
paths:
  - "**/localization.json"
  - "**/locales/**"
  - "**/messages.*.json"
  - "**/*Mcp*/**"
  - "**/*Prompt*/**"
audience: public
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/localized-text.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Localized text

- Keep model-facing text in English: MCP tool names, tool and argument descriptions, agent prompts and resource text. It is a machine contract shared by every user, not screen text, so a translation only forks the contract. Example: the description `Lists deliveries that are overdue` stays the same for a Norwegian user.
- Localize user-facing text that a tool returns. Return a stable error code plus a message the application words through its catalog, so callers match the code and people read their own language. Example: code `delivery.alreadyClosed` stays fixed while its message reads `Delivery is already closed` or `Leveringen er allerede lukket`.
- Document per product whether an agent replies in the user's language or in English, in the agent's prompt policy. Never rely on translating the prompt to decide it.
- Write `nb` (or `nb-NO`), not `no`, for Norwegian Bokmål catalogs and tags, because the platform packs are Bokmål; Nynorsk is `nn`.

See `cratis-arc-localize-application`. To write messages, use `cratis-arc-write-localized-text`.
