<!-- cratis-ai-managed: skills/cratis-arc-write-localized-text/references/model-facing-text.md -->
# Text for a model versus text for a person

## Contents

- Stays English
- Goes through the catalogs
- An example

## Stays English

Text that a model or a tool consumes is a machine contract shared by every user, so it is written once, in English, and kept out of the message catalogs:

- MCP tool names, and tool and argument descriptions.
- Agent prompts and resource text.
- Schemas and their descriptions.

A translation of any of these only forks the contract. Whether an agent replies in the user's language or in English is set in the agent's prompt policy, never by translating the prompt.

## Goes through the catalogs

Text a person reads is user-facing, even when a tool returns it. Return a stable error code, and word the message through the catalog so callers match the code and people read their own language.

## An example

| Part | Value |
| --- | --- |
| Tool description (English, outside catalogs) | `Lists deliveries that are overdue` |
| Returned error code (stable) | `delivery.alreadyClosed` |
| Returned message, English | `Delivery is already closed` |
| Returned message, Norwegian | `Leveringen er allerede lukket` |

The `localized-text` rule holds the rule itself; this page applies it when writing a message.
