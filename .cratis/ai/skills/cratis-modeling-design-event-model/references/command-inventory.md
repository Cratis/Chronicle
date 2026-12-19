<!-- cratis-ai-managed: skills/cratis-modeling-design-event-model/references/command-inventory.md -->
# Inventory entries, refusals and transitions

## Contents

- Entry paths
- Refusal inventory
- Transition table

Read this at the inventory step. Three tables expose how a command is reached, how it can fail, and what it does in each state of the item it changes. A blank cell is an open question, not a default.

## Entry paths

Every command needs at least one reachable, authorized entry. A command nothing issues is dead; a command whose only entry is a screen its caller cannot reach, or whose authorization no real caller satisfies, is dead too.

| Command | Entry | Caller | Identity from | Other values from |
| --- | --- | --- | --- | --- |
| `OpenTicket` | New-ticket form | Agent | Fresh ID supplied by the form | Title typed by the agent |
| `AssignTicket` | Open-tickets list, row action | Team lead | Selected row | Assignee picked from the agents view |
| `ResolveTicket` | Assigned ticket, resolve action | Assigned agent | Ticket detail | None |
| `ReopenTicket` | Resolved-tickets list, row action | Agent | Selected row | None |
| `CloseTicket` | Resolved-tickets list, row action | Team lead | Selected row | None |

Done when every command has a row, every entry is a screen, form, reaction or translation that exists in the model, and the caller's identity and roles satisfy the command's authorization. A reaction entry states the identity it runs as.

## Refusal inventory

List each way a command can be refused: the rule in business words, its kind, where it is enforced and the exact message the caller sees. Kinds are validation (a property or value rule), a rule over decision state, a constraint (unique value or once-only fact), authorization and a concurrency conflict.

| Command | Rule | Kind | Enforced by | Message |
| --- | --- | --- | --- | --- |
| `OpenTicket` | Title is required | Validation | Property rule | `Title is required` |
| `AssignTicket` | A resolved or closed ticket cannot be assigned | Decision state | Protected read of the ticket's status | `Ticket is resolved` or `Ticket is closed` |
| `AssignTicket` | Caller leads the ticket's team | Authorization | Policy over recorded team membership | Authorization denial |

A refused command itself appends nothing. Give every rule a specification that expects its refusal. For an automation entry, decide how to handle each refusal, for example by acknowledging it or recording a separate fact. Done when every command has a refusal row or a stated reason it cannot be refused, and the owner has agreed the messages.

## Transition table

For an item with a lifecycle, write states as rows and commands as columns. Each cell names the fact and next state, the successful no-op, or the refusal and its message. Include creation from no history and refused transitions: they are where rules hide.

| State | `OpenTicket` | `AssignTicket` | `ResolveTicket` | `ReopenTicket` | `CloseTicket` |
| --- | --- | --- | --- | --- | --- |
| No history | `TicketOpened` → Open | Refused: `Ticket does not exist` | Refused: `Ticket does not exist` | Refused: `Ticket does not exist` | Refused: `Ticket does not exist` |
| Open | Refused: `Ticket already exists` | `TicketAssigned` → Assigned | Refused: `Ticket is not assigned` | Refused: `Ticket is already open` | Refused: `Ticket is not resolved` |
| Assigned | Refused: `Ticket already exists` | `TicketReassigned` → Assigned | `TicketResolved` → Resolved | Refused: `Ticket is already open` | Refused: `Ticket is not resolved` |
| Resolved | Refused: `Ticket already exists` | Refused: `Ticket is resolved` | Refused: `Ticket is already resolved` | `TicketReopened` → Open | `TicketClosed` → Closed |
| Closed | Refused: `Ticket already exists` | Refused: `Ticket is closed` | Refused: `Ticket is closed` | Refused: `Ticket is closed` | Refused: `Ticket is already closed` |

Each accepted cell is a success specification and each refused cell is a refusal specification. A state the status view must show comes from the facts, so every state change needs a fact. If no more facts may ever belong to a final state, consider closing its stream. Done when no cell is blank and the owner agreed every refused cell.
