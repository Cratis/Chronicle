---
name: cratis-components-host-chat
description: Use when adding topic-based chat to a Cratis React application — a sidebar of conversations with mentions, typing indicators, message or topic actions and topic auto-naming — fed by Arc observable queries or by topics and messages the host already holds, or when embedding a topic list or a single conversation in a page. Not for a comment panel pinned to an item on a board or the Canvas conversation kit (use cratis-components-build-canvas).
compatibility: Requires react, @cratis/components, @cratis/arc, @cratis/arc.react and @cratis/fundamentals.
---
<!-- cratis-ai-managed: skills/cratis-components-host-chat/SKILL.md -->

# Host a topic-based chat

## Contents

- What the chat is
- When to use it
- How it behaves at runtime
- Default path
- Capability catalog
- Pitfalls
- Verify in a browser

## What the chat is

Cratis Components Chat, imported from the `@cratis/components/Chat` subpath, renders topic-based conversations: a list of topics, each with its own message thread, in a panel that slides in beside the work. It is a renderer. The host owns all data and every write: the components raise intents (send, start a topic, name a topic, run an action), the host runs its commands, and the updated topics and messages flow back in, normally through live (observable) queries. A message stores only its author's identifier; the host resolves names and avatars at render time. The components never learn whether a write succeeded, and their states are presentation only: the server authorizes every read and write.

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir); only the project's languages are installed. The chat lives in the React frontend whatever the backend SDK, so its bindings are in the TypeScript reference. Names in this skill are illustrative.

## When to use it

| Need | Use |
|---|---|
| Topics and messages exposed as Arc observable queries; the sidebar may own topic selection | `ChatSidebarForObservableQueries` (default) |
| Host owns the subscriptions or another data source, needs controlled selection (deep links), maps query results into the chat shape, or must clear selection when access is lost | `ChatSidebar` with `topicsStatus` and `messagesStatus` |
| A topic list or one conversation embedded in a page, without the sliding panel | `ChatTopicList` or `ChatConversation` |
| A stored message body, with its mentions highlighted, shown elsewhere | `ChatMessageBody` |
| One comment thread pinned to an item on a board | `cratis-components-build-canvas` |

The conversation kit (its `Chat` panel, `ChatComposer`, `ChatMessageBubble`, reactions, `ChatBubble`) is exported only from `@cratis/components/Canvas`; there is no `Chat/Kit` subpath, and the Chat subpath shares only `ChatAuthorKind`, `ChatTypingAuthor`, `BuildAvatarUrlParams`, `ChatComposerLabels` and the mention helpers with it. The kit's `ChatMessage` (text, author name, reactions; sent through `onSend`) is not this chat's (body, topic, mentions); never mix them. Its contract is in `cratis-components-build-canvas`.

## How it behaves at runtime

**Data.** A topic has `id`, and optionally `name`, `startedBy`, `started`, `lastActivity` and `metadata`. A message has `id`, `topicId`, `authorId`, `body`, `timestamp`, and optionally `mentions` and `metadata`. The components are generic over the host's own topic and message types, so actions and callbacks receive the full host object. An identifier is a string or any value with a string form (such as a GUID); identifiers are compared by that string form. Timestamps that arrive as strings are converted to dates.

**Ordering and filtering.** The topic list orders topics by `lastActivity`, falling back to `started`, most recent first. Messages render in the order given; sort them by timestamp in the query. The sidebar's `messages` may hold the whole chat or only the open topic's; it shows those whose `topicId` matches the open topic.

**Selection.** Without `selectedTopicId` the sidebar keeps the open topic internally. With it, the host controls selection: an identifier opens that topic and `null` shows the list. `onTopicSelected` reports only selections the sidebar makes (opening from the list, Back with no identifier, a started topic that opens), never changes the host makes through `selectedTopicId`; in controlled mode nothing changes until the host stores the reported value. The sidebar remounts the conversation for each open topic, so every switch discards the previous topic's unsent draft. The observable-query wrapper always owns selection.

**Starting a topic.** The new-topic button appears only when `onStartTopic` is supplied. The host creates the topic and returns its identifier, directly or as a promise; the sidebar opens it unless the open topic changed while the start was pending. Returning nothing leaves the selection unchanged; a rejected promise is not handled. The topic must also arrive in `topics`; until it does the title shows the unnamed placeholder.

**Sending.** Enter sends; Shift+Enter adds a line. The draft is trimmed and an empty draft is not sent. `onSendMessage` receives the topic the draft was written in, the body and its mentions. It is not awaited and the composer clears the draft as soon as it is called, so a failed send is lost unless the host keeps the body and mentions under that topic identifier and offers a retry. A message appears only when the host supplies it in `messages`. The body is plain text with each mention written as `@Name`; mentions are extracted from the final text, so a picked mention edited away does not count. Store the reported mentions on the message so the conversation highlights them.

**Naming.** A topic is unnamed when its name is missing or whitespace; override this with `isTopicUnnamed` when the backend stores a literal placeholder. An unnamed topic shows `New topic` in the list and the title. Right after calling `onSendMessage`, without waiting for its outcome, the sidebar calls `onRequestTopicName(topic, firstMessageBody)` when the open topic is in `topics`, is unnamed, and has no rows in the supplied `messages`. That counts supplied rows, not stored history: a topic whose messages are still loading counts as empty, and a send that later fails still triggers naming. The call is not awaited and can repeat before the data updates, so the handler must be safe to run twice. The new name shows when it arrives in `topics`.

**Query states.** Each list has a `ChatStatus`. The default is `Ready`, so without a status a loading, failed or denied query looks like an empty chat.

| Status | No data yet | With existing data |
|---|---|---|
| `Ready` | Empty text (`No topics yet. Start the first one!`, `No messages yet. Say hello!`) | The data |
| `Loading` | Loading text, announced as status | Data stays visible |
| `Failed` | Failure text, announced as alert | Alert above the data |
| `Unauthorized` | Access-denied alert | Alert replaces the data; the new-topic button or the composer is disabled and typing is hidden |

**Denial per surface.** `topicsStatus` gates only the topic list and `messagesStatus` only the conversation. The header is gated by neither: its title comes from the open topic's row in `topics`, `renderHeaderActions` still renders, and close and back stay available. A denied topics query therefore leaves an open thread, its title and header actions in place. When access is lost, the host drops the denied rows, clears the selection (the wrapper keeps its selection, even while closed: remount it) and hides actions for that topic, and the server refuses the reads and writes.

**Observable-query wrapper.** The topics query subscribes on mount, even while `open` is false, and closing does not unsubscribe, so mount it only where that subscription should be live. The messages query subscribes while a topic is open and `messagesArguments` returns arguments. Denial maps to `Unauthorized`; exceptions, validation errors and other unsuccessful results to `Failed`; performing or not ready to `Loading`. After a topic or argument switch it never shows the previous rows and reports `Loading` until a result for the new arguments arrives, which is immediate when Arc already holds a cached result: never rely on a loading frame. A failed result without data does not keep the last good collection.

**Presentation.** The default panel is non-modal: it moves no focus and ignores Escape and outside clicks; only close (calling `onClose`) dismisses it, and Back returns to the list. The panel and emoji picker portal into the components provider's `overlayEnvironment` container (the document body by default) and wait while it returns nothing. All text is English by default and is localized only through `labels`. Messages and authors (including when it scrolls), composer, actions, panel, label fields and styling hooks: [presentation details](references/presentation.md).

## Default path

1. Expose two observable queries: all topics, and the messages of one topic (taking the topic identifier). Expose commands for starting a topic, sending a message and renaming a topic, authorized per topic on the server, and generate the proxies (see `cratis-arc-expose-query`, `cratis-arc-declare-command` and `cratis-arc-generate-proxies`). Done when the proxies exist.
2. Import the stylesheet once: the aggregate `@cratis/components/styles`, or `@cratis/components/styles/base` plus `@cratis/components/Chat/styles`. Done when the panel renders styled.
3. Render `ChatSidebarForObservableQueries` inside the Arc React provider (see `cratis-arc-react-bind-slice`), in the area that offers chat. Pass both queries and `messagesArguments`, which maps the open topic to the messages query's arguments. Keep `open` in host state, set it to false in `onClose`, and keep the component mounted while closed. In `onSendMessage`, run the send command and check its result; on failure, report it and keep the body and mentions under the reported topic identifier with a retry for that topic. In `onStartTopic`, create the new identifier, run the start command, and return the identifier only on success; otherwise, including a rejection, report it and return nothing. Resolve authors with `authorOf`. See Default: bind observable queries in your language reference.
4. Add only what the feature needs: `onRequestTopicName`, mention candidates, `typingAuthors`, `actions` and `topicActions`.

Done when: opening shows the topic list or `No topics yet. Start the first one!`; starting a topic opens its conversation; a sent message appears through the messages query, not before; a failed send or start is reported and the failed body can be retried in its own topic; an unnamed topic shows `New topic` until its name arrives; a denied query shows the access-denied alert, not an empty chat; and the browser checks below pass.

If a sent message never appears, check that the command persisted it and the messages query returns it with the open topic's `topicId`. If naming never fires, check that the topic was in `topics` before the first send.

## Capability catalog

### ChatSidebar

- `open` — required; shows the panel. Keep the sidebar mounted while closed.
- `onClose` — required; close request (and Escape or outside press when modal); set `open` to false.
- `topics` — required; the topics to list.
- `messages` — required; the whole chat's or the open topic's messages.
- `onSendMessage(topicId, body, mentions)` — required; persist a message in the topic it was written in.
- `topicsStatus` — `ChatStatus` of the topics query; pass it whenever the host owns the query.
- `messagesStatus` — `ChatStatus` of the messages query; pass it whenever the host owns the query.
- `selectedTopicId` — controlled selection (`null` shows the list), for deep links or clearing selection on denial.
- `onTopicSelected(topicId, topic)` — selections the sidebar makes; store them in controlled mode.
- `onStartTopic()` — create a topic and return its identifier; omit to hide the new-topic button.
- `onRequestTopicName(topic, firstMessageBody)` — name an unnamed topic from its first message.
- `isTopicUnnamed(topic)` — custom unnamed predicate, when the backend stores a placeholder name.
- `topicActions` — `ChatTopicAction` list beside each topic, such as rename or archive.
- `renderHeaderActions(openTopic)` — host content beside the title, such as rename or retry; `openTopic` is absent while the list shows or when its row is missing from `topics`.
- `position` — `'left'` or `'right'` edge (right by default).
- `width` — any CSS length (`24rem` by default).
- `modal` — backdrop with Escape and outside-press dismissal, when the chat should block the page.
- `labels` — `ChatSidebarLabels`, to localize or reword text.
- `className` — class on the panel.
- `pt` — `ChatSidebarParts` attributes per part, for test IDs, ARIA or styling hooks.
- Every `ChatConversation` option except `messages`, `status`, `onSendMessage`, `labels` and `className` applies to the open conversation; `authorOf`, `renderAvatar` and `buildAvatarUrl` also feed the topic list.

### ChatSidebarForObservableQueries

- `topicsQuery` — required; the generated observable topics query.
- `topicsArguments` — the topics query's arguments, when it takes any.
- `messagesQuery` — required; the generated observable messages query.
- `messagesArguments(topicId)` — required; maps the open topic to the messages query's arguments; called with no identifier while the list shows; return nothing to hold the subscription.
- Every `ChatSidebar` option except `topics`, `messages`, `selectedTopicId`, `topicsStatus` and `messagesStatus`.

### ChatConversation

- `messages` — required; the thread, rendered in the given order without topic filtering.
- `onSendMessage(body, mentions)` — required; persist a message. It carries no topic, so add it from host state.
- `status` — `ChatStatus` of the messages query.
- `authorOf(authorId)` — resolve an author to a `ChatAuthor`.
- `renderAvatar(authorId, author)` — replace the built-in avatar.
- `renderAuthorName(authorId, author)` — replace the built-in name text.
- `renderMessageExtra(message)` — host content under a body, such as reactions or a failure notice.
- `actions` — `ChatMessageAction` list for messages.
- `mentionCandidates` — a known list of people and agents to mention.
- `resolveMentionCandidates(query)` — look candidates up as text follows `@` (list or promise), for large or remote directories.
- `typingAuthors` — `ChatTypingAuthor` list shown as typing.
- `quickReply` — set false to remove the reply button (on by default).
- `buildAvatarUrl(params)` — image URL for avatars; omit for initials only.
- `autoFocus` — focus the composer on mount, for chats opened from the keyboard.
- `labels` — `ChatConversationLabels`.
- `className` — class on the root.

### ChatTopicList

- `topics` — required; the topics, ordered by activity.
- `onOpen(topic)` — required; the open intent; the host stores which topic is open.
- `onStart()` — raise the new-topic intent; omit to hide the button.
- `status` — `ChatStatus` of the topics query.
- `authorOf(authorId)` — resolve each topic's starter.
- `renderAvatar(authorId, author)` — replace the starter's avatar.
- `buildAvatarUrl(params)` — image URL for the starter's avatar.
- `isTopicUnnamed(topic)` — custom unnamed predicate.
- `topicActions` — `ChatTopicAction` list beside each topic.
- `labels` — `ChatTopicListLabels`.
- `className` — class on the root.

### ChatMessageBody

- `body` — required; a stored plain-text body.
- `mentions` — the stored mentions to highlight; omit when there are none.

### Components provider

- `overlayEnvironment` — `getContainer()` returns the element the non-modal panel and emoji picker portal into; return nothing to defer them. Use it when overlays must mount inside a specific application element (see `cratis-components-theme-application`).

### Data contracts

- `ChatTopic`, `ChatMessage` — the shapes under Data above; extend them with host fields.
- `ChatIdentifier` — string or any value with a string form.
- `ChatAuthor` — `name`, `kind`, optional `hasAvatar`, `avatarVersion` (changes to bust the image cache) and `initials` (the built-in avatar derives initials from `name`; use `renderAvatar` for custom ones).
- `ChatAuthorKind` — `User` or `Agent`; decides avatar lookup and mention styling.
- `ChatMention` — `id`, `name`, `kind`; what `onSendMessage` reports and a message stores.
- `MentionCandidate` — `id`, `name`, `hasAvatar`, `kind`, optional `avatarVersion`.
- `ChatTypingAuthor` — `id`, `name`, `hasAvatar`, `kind`.
- `ChatStatus` — `Ready`, `Loading`, `Failed`, `Unauthorized`.
- `ChatMessageAction` — `id`, `label` (tooltip and accessible name), `icon` (icon-font class or element; required), optional `isAvailable(message)`, `onInvoke(message)`.
- `ChatTopicAction` — `id`, `label` (accessible name includes the topic's name), optional `icon` (label text shows without it), optional `isAvailable(topic)`, `onInvoke(topic)`.
- `BuildAvatarUrlParams` — `userId`, `ownerType` (`Users` for people, `Agents` for agents; the type also allows `Personas`), `avatarSize` (`Small` or `Medium`), optional `version`.

### Labels and styling

Every field is in [presentation details](references/presentation.md).

- `ChatSidebarLabels` — sidebar text; nests the list and conversation labels.
- `ChatTopicListLabels` — topic list text.
- `ChatConversationLabels` — conversation text; nests composer and timestamp labels.
- `ChatComposerLabels` — composer and emoji picker text.
- `RelativeTimestampLabels` — `just now`, minutes and hours text.
- Styling hooks — `pt` parts, panel `data-*` states, the mention class and `--cratis-*` tokens.

### Helpers

- `chatIdentifierString(id)` — the string form the components compare; use it for keys and lookups.
- `sameChatIdentifier(left, right)` — the components' comparison; false when either is missing.
- `isTopicUnnamed(topic)` — the default predicate, to compose into a custom one.
- `shouldRequestTopicName(topicIsUnnamed, existingMessageCount)` — the naming rule, for embedded layouts.
- `topicsByActivity(topics)` — the list's ordering, without mutating.
- `relativeTimestamp(moment, now, labels)` — the timestamp text; `now` and `labels` are optional.
- `findMentionRanges(text, candidates)` — mention positions as `MentionRange` (`start`, `end`, `candidate`).
- `mentionSegments(text, candidates)` — the text split into `MentionSegment` (`text`, optional `mention`), for custom rendering.
- `extractMentions(text, candidates)` — the mentioned candidates, for bodies outside the conversation. Mention helpers need candidates with only a `name`.

## Pitfalls

- Host-owned queries without statuses make loading, failure and denial look like an empty chat.
- Treating a send as done because `onSendMessage` was called: the draft is already gone. Keep a failed body for retry under the reported topic, never the one open later.
- Reusing one `ChatConversation` across topics in an embedded layout carries one topic's unsent draft into another; remount it per topic.
- A naming handler that is not safe to repeat can rename a topic twice; one that does not store the name leaves the placeholder showing.

## Verify in a browser

Tests do not exercise focus, portals or the composer; check in a browser:

- Focus: open the chat from a keyboard action and land in it (move focus, or `autoFocus`); Tab reaches message actions, topic actions, back and close; Escape and an outside press close only a modal sidebar.
- Localized labels: every visible and accessible string (title, back, close, new topic, placeholder, statuses, typing, timestamps, emoji picker) shows the application's `labels`, not English defaults.
- Failed send: make the send command fail, switch topics, and retry; the failure was reported and the retry lands in the topic it was written in.
- Direct topic switch: type a draft and switch topics from the host or the embedded list; the draft neither shows nor sends in the other topic.
- Denial after selection: open a topic, then revoke access; the thread, its title and host header actions go away, and the server refuses reads and writes.
- States: loading, failure and denial each look different from an empty chat.
