<!-- cratis-ai-managed: skills/cratis-modeling-discover-timeline/references/studio.md -->
# Discovery in Studio

## Contents

- Brainstorming board operations
- Regions and timeline order
- Hand events over to an event model
- Chats, topics and agents
- Guided modeling and modeling by voice
- Import an existing model

Labels in quotes or bold are Studio's own; tool and command names are exact. For connecting to the
MCP server and for running a command from Studio's command catalog, use
`cratis-studio-mcp-safety-guidance` (profile `cratis/studio`). A catalog command runs through `studio_find_commands`,
`studio_describe_command`, then `studio_execute_command` with exactly the payload the description shows.
Read the board with `studio_get_brainstorming_board` before any change and pass the identifiers it
reports. Positions and sizes are optional on every add tool; leave them out and arrange the board
afterwards.

## Brainstorming board operations

| Operation | In Studio | MCP tool, or command in the catalog |
|---|---|---|
| Find domain, board, application and persona identifiers by name | Project drawer | `studio_get_structure` |
| List a domain's boards | **Brainstormings** under the domain | `studio_list_brainstorming_boards` |
| Create a board | **Add Brainstorming** | `studio_create_brainstorming_board` |
| Delete a board with every event, sticky note, region and chat on it; cannot be undone | **Delete brainstorming board** in the project drawer, then type the board's name | No tool. Command `RemoveBrainstorming` with the board's exact name as confirmation; another name is refused. Only when the person asked for it. |
| Read a board with identifiers, positions and sizes | Open it | `studio_get_brainstorming_board` |
| Add a fact (orange card, past tense) | **Add Event** | `studio_add_brainstorming_event` |
| Rename, move or remove a fact | Double-click, drag, **Delete selection** | `studio_rename_brainstorming_event`, `studio_move_brainstorming_event` (facts outside regions only; see the next section), `studio_remove_brainstorming_event` |
| Give a fact the properties the owner stated; they carry into the handover | **Edit event properties** on the card | No dedicated tool. Command `DefineBrainstormingEventSchema` with the event's identifier and its property schema as a JSON object. |
| Add a note that is not a fact | **Add Sticky Note** | `studio_add_brainstorming_sticky_note`, with an optional colour |
| Rewrite, recolour, move or remove a note | Double-click, select it, drag, **Delete selection** | `studio_update_brainstorming_sticky_note`, `studio_update_brainstorming_sticky_note_colour`, `studio_move_brainstorming_sticky_note` (pass the current width and height, or the note is resized), `studio_remove_brainstorming_sticky_note` |
| Add a region: a named frame, such as a story step | **Add Region** | `studio_add_brainstorming_region` |
| Move and resize, rename or remove a region | Drag the title bar or edges, double-click the name | `studio_move_brainstorming_region` (position and size together), `studio_rename_brainstorming_region`, `studio_remove_brainstorming_region` |
| Pin a conversation to the board | **Add Chat Bubble** | `studio_add_brainstorming_chat` |
| Write a chat message, optionally as a persona | Type in the bubble; **Speak as** | `studio_send_brainstorming_chat_message`, with an optional persona from `studio_get_structure` |
| Move or remove a chat | Drag it, **Delete selection** | No tool. Commands `MoveBrainstormingChat`, `RemoveChatFromBrainstorming`. |
| Lay out the board: a column per region in order, loose items in a grid below; adds or removes nothing and is repeatable | **Arrange the board: a column per region, the items in a grid** | `studio_arrange_brainstorming_board`; call it again if items you just added are not placed |
| Distribute and align selected events; duplicate the selection | Selection toolbar | No tool |

- **Note colours** mean the same on every board: yellow for a question (the default), pink for a risk or
  hotspot, green for a decision and blue for an assumption. Orange and purple are free for the team.
- **Removal cannot be undone**, through the tools or the commands. Remove only what the person asked
  you to remove.

## Regions and timeline order

An item in a region keeps a position relative to the region, and the board draws it from that
position. Its own board position is not used while it is in the region, so
`studio_move_brainstorming_event` does not move or reorder a fact inside a region.

| Operation | In Studio | MCP tool, or command in the catalog |
|---|---|---|
| Put an item that is already on the board into a region, or change its place inside the region | Drag it into the region, or within it | `studio_add_brainstorming_event_to_region`, `studio_add_brainstorming_sticky_note_to_region`, `studio_add_brainstorming_chat_to_region`, with a position relative to the region; calling it again for the same item moves it |
| Add, release or transfer many items at once | Drag a selection in, out or across; moving or resizing a region also takes in what it now covers and releases what it no longer covers | Commands `AddItemsToRegion`, `RemoveItemsFromRegion`, `MoveItemsBetweenRegions` (source and target region), each with events, sticky notes and chats; a sticky note also carries its size |
| Release one item from its region | Drag it out | Commands `RemoveEventFromBrainstormingRegion`, `RemoveStickyNoteFromRegion`, `RemoveChatFromBrainstormingRegion` |
| Line a region's events up in their left-to-right order | **Arrange events as a timeline** in the region's title bar | No dedicated tool. Re-place each event in the region in story order with `studio_add_brainstorming_event_to_region` (increasing horizontal position, same vertical position), or all at once with `AddItemsToRegion`. |

Moving or resizing a region through the tool changes only the region: its members move with it, and
nothing joins or leaves. `studio_arrange_brainstorming_board` keeps each region's reading order (top to
bottom, then left to right) when it places the items.

## Hand events over to an event model

| In Studio | MCP or catalog |
|---|---|
| **Transfer selected events to an event model**; **Create slices from the events in this region**; **Create slices from all events on the board** (shown only when the domain has an event model) | Command `CreateSlicesFromEvents`: the event model, a module name, a feature name and the events in the order the slices should appear |

Studio creates a module named after the region, or after the board, with a feature inside it; a
module name already in use gets a suffix. Each event becomes a state change slice with a command
derived from its name: the last word is the verb, put in its base form and moved to the front. The
event's properties are kept and copied to the command. Name facts subject first and verb last
("repair quoted") so the derived command makes sense. The domain needs an event model to receive the
events; when it has several, you choose one. The board stays as a record of how you got there.

## Chats, topics and agents

- **Chat bubble:** a conversation pinned next to the cards it is about. **Speak as** picks one of the
  domain's personas; a message written as a persona shows the persona's name, and you stay recorded as
  the author. Use it in a workshop to note what each role says to the others.
- **Agent in a chat:** mention an agent in a chat bubble and it answers in the same bubble.
- **Topics on this board:** conversations about the whole board. Choose **New topic**, say what it is
  about, then **Start** (command `StartBrainstormingChatTopic`). Mention an agent in a topic and it
  answers; after three minutes without a reply the topic says **No answer yet**.
- **Chat bar** at the bottom of the board: type an instruction, a question or "Explain this board".
  Studio changes the board, answers or asks one question back; it asks "Shall I go ahead?" before a
  large or destructive change, and a spoken yes is not enough for those. Every change is reported in
  the board's chat with the line that caused it; say "undo that" to reverse the last one.

Agents need AI set up for the organization. What you type, and the part of the board and recent
conversation the agent needs, goes to the organization's AI provider; dictated lines are turned into
text by Studio's speech service first. Treat an agent's additions as
a draft: read them back to the owner like any other.

## Guided modeling and modeling by voice

On an event model board's toolbar, **Guided modeling and modeling by voice** opens **Model with an
agent**. It needs AI set up and a modeling agent ready.

- **Guided:** describe what the system does and who uses it, or **Upload a document** (plain text or
  Markdown), then **Start**. The agent works through **Discovery**, **Slices**, **Specifications** and
  **Review**, asking when it needs an answer, and ends with a **Verdict**: **Pass**, **Pass with
  warnings** or **Fail**. Use it when the owner prefers a guided conversation to a workshop.
- **By voice:** choose a **Feature** (add one first if there is none), select **Start listening** and
  talk the process through; the agent places what you describe on the board. Without speech-to-text you
  can type instead.

What leaves Studio: the description or uploaded document, your answers and what the agent needs of the
model go to the organization's AI provider. Speech is turned into text by Studio's own speech service
first. Before you upload a document, confirm that it may go to that provider. The agent builds on the
board; a Pass verdict is not the owner's agreement, so read the result back as a timeline.

## Import an existing model

Import lands in an event model, not on a brainstorming board: open the event model, then choose
**Import** under **Project options**. An import confirms nothing; read the result back to the owner.

- **Screenplay file, folder or ZIP:** **Preview import** compiles the source and lists what would be
  added and what the compiler reported, with line and column; nothing changes until you accept. A ZIP
  is limited to 8 MiB, and a folder with no `.play` files is refused.
- **Event Modeling JSON:** imports straight away with no preview; an invalid document fails with the
  reasons.
- **Miro board:** a one-off read, never kept in sync. Reading by link needs the organization connected
  to Miro; otherwise read a saved file of the board's items from Miro's REST API. Only sticky notes,
  shapes and cards are read. Orange becomes an event, blue a command, green a read model, purple an
  automation and grey a screen. A text prefix overrides the colour, in any letter case: `Event:`;
  `Command:` or `Cmd:`; `Read model:`, `Readmodel:` or `View:`; `Automation:`, `Processor:` or
  `Policy:`; `Screen:` or `UI:`. Each frame that holds such notes becomes a slice named after the frame;
  a frame without any is skipped. Notes outside frames are grouped by the column they stand in. Slices
  follow the board from left to right as the timeline. A slice keeps one command and one read model
  and reports any extra. Screens are kept in the imported document but not drawn on the board.
  1. **Import from Miro**, then **Read the board** (or **Read a saved file…**).
  2. Review the preview with the owner: what was found, and everything **Not imported** with a reason,
     including skipped frames, extra commands or read models and undrawn screens.
  3. Only then select **Import into this board**; nothing changes before that.
