<!-- cratis-ai-managed: skills/cratis-components-build-canvas/references/conversation-kit.md -->
# Conversation kit catalog

## Contents

- Chat panel
- Messages, reactions and typing
- Mentions
- Labels
- Kit parts for a custom surface
- Not the topic-based chat

The board's conversation kit comes from the Canvas subpath. `Chat` is the complete panel; the parts compose a custom surface only when `Chat` cannot fit. The host owns the messages and every write: nothing in the kit appends, saves or synchronizes a message. Message, author and reaction ids are `Guid`s; mention-candidate and typing-author ids are strings.

## Chat panel

- `messages` (required) — the conversation, oldest first.
- `onSend(text)` (required) — the trimmed, non-empty text; the host records it and feeds the saved message back.
- `onClose` (required) — the close button of the floating variant.
- `id` — also publish `ChatMessageAdded` (`chatId`, `text`) right after `onSend`, when an Arc messenger is present; it never confirms a save.
- `title` — the floating panel's heading ("Comments" by default); wins over `labels.title`.
- `autoFocus` — focus the composer on mount.
- `variant` — `ChatVariant.Floating` (default: a 280-pixel panel with its own heading and close button) or `ChatVariant.Docked` (no heading or close button; fills a container that already frames it).
- `mentionCandidates`, `resolveMentionCandidates(query)` — turn on `@` mentions (see Mentions); omit both to turn them off.
- `typingAuthors` — who is typing or working (`ChatTypingAuthor`); the kit never detects activity itself.
- `currentUserId` with `onReact(messageId, emoji)` — reactions; both are needed.
- `onAct(messageId)` — a "turn into an action" button per message; omit to leave it off.
- `canAct(message)` — which messages offer that button; all of them by default.
- `buildAvatarUrl(params)` — avatar image URLs (`BuildAvatarUrlParams`: `userId`, `ownerType` `Users`/`Personas`/`Agents`, `avatarSize` `Small`/`Medium`, optional `version`); without it, initials on a color derived from the id.
- `buildReportUrl(details)` — a "Report a bug" link on failed turns (`FailedReplyReportDetails`: `title`, `summary`, `detail`, `commentId`); omit to hide it.
- `labels` (`ChatLabels`) — see Labels.

Quick reply is always on: it prefills the composer with `@name` and a space. The composer sends on `Enter`; `Shift+Enter` adds a line.

## Messages, reactions and typing

- `ChatMessage` — `id`, `authorId`, `authorName`, `authorInitials`, `hasAvatar`, `authorKind` (`ChatAuthorKind.User` or `ChatAuthorKind.Agent`), `text`, `timestamp`; optional `reactions`, `failureDetail`, `didAct`.
- `failureDetail` — renders a failed-turn line whose "See error" opens the detail in a dialog; there is no retry.
- `didAct` — data for the host only; the kit never reads it, so hide the action through `canAct`.
- `ChatMessageReaction` — `emoji` and its `users` (`ChatMessageReactionUser`: `id`, `name`, `reactionId`).
- `findOwnReaction(reactions, userId)` — the person's reaction (`ChatOwnReaction`: `reactionId`, `emoji`) or nothing. One person has at most one reaction per message: a pick of a new emoji with no own reaction gives, a different emoji changes that `reactionId`, the same emoji withdraws it.
- `ChatTypingAuthor` — `id`, `name`, `hasAvatar`, `kind` (`ChatAuthorKind`).
- `ChatMessageAdded` — the message `Chat` publishes when it has an `id`: `chatId`, `text`.

## Mentions

- `mentionCandidates` — everyone who can be mentioned, when the host already holds the list.
- `resolveMentionCandidates(query)` — a lookup with what follows the `@`, answered directly or asynchronously; a stale answer is dropped, and it combines with `mentionCandidates`. Arrow keys move through the suggestions; `Enter` or `Tab` picks.
- `MentionCandidate` — `id`, `name`, `hasAvatar`, `kind` (`ChatAuthorKind`), optional `avatarVersion` (changes when the avatar changes).
- `MentionQuery` — an open mention while typing: `start` (index of the `@`) and `text` (what follows it).
- `extractMentions(text, candidates)` — the distinct candidates the text mentions, in order of appearance.
- `findMentionRanges(text, candidates)` — each mention as `MentionRange`: `start` (the `@`), `end` (just past the name), `candidate`; in text order.
- `mentionSegments(text, candidates)` — the text as runs for rendering (`MentionSegment`: `text`, plus `mention` when the run is one).

Text matching is plain `@Name`: case-insensitive, the `@` starts the text or follows whitespace, the longest name wins, and a name that continues into a longer word is no mention. It knows names, not identities, so two people with one name cannot be told apart.

`Chat`'s `onSend` receives the text only. When a send must carry who was mentioned, compose `ChatComposer`, whose `onSend(text, mentions)` reports each picked candidate plus each hand-typed name that exactly one candidate carries, once each, in order; a pick edited away again does not count, and an ambiguous typed name stays unresolved. Otherwise match the sent text yourself: against the fixed list, or against every candidate the resolver has returned, which the host must keep because the panel does not expose them.

## Labels

Unset labels fall back to English. Placeholders are substituted.

- `ChatLabels` — `title`, `close` (close tooltip), `closePanel` (close accessible name), `noComments`, `typing` (`{name}`), `typingTwo` (`{first}`, `{second}`), `typingSeveral`; nested `composer`, `messageBubble`, `failedReply`.
- `ChatComposerLabels` — `placeholder`, `insertEmoji`, `send` (tooltip), `sendMessage` (accessible name); nested `reactionPicker`.
- `ChatMessageBubbleLabels` — `yourReaction` (`{emoji}`), `addReaction`, `quickReplyTo` (`{name}`), `convertToAction`; nested `reactionPicker`.
- `FailedReplyLabels` — `replyFailed` (`{name}`), `seeError`, `report`, `errorTitle` (`{name}`), `reportTitle` and `reportSummary` (`{name}`; both passed to `buildReportUrl`), `close`.
- `ReactionPickerLabels` — `pickEmoji`, `allEmojis`; nested `emojiPicker`.
- `EmojiPickerLabels` — `allEmojis`, `pickEmoji`, `emojiCategories`, and `categories` keyed `smileys`, `people`, `nature`, `food`, `activity`, `travel`, `objects`, `symbols`, `flags`.
- `MentionSuggestions` takes its accessible name directly (`aria-label`, "Mention suggestions" by default).

## Kit parts for a custom surface

- `ChatBubble` — the avatar marker for a thread on the board: `authorId`, `authorName`, `hasAvatar` (required); `size` (56 pixels); `previewMessage`, `previewTimestamp`, `replyCount` for its hover card; `suppressPreview` while the thread is open; `showThinkingBubbles`; `selected` (selection ring); `buildAvatarUrl`. It is not focusable and opens nothing: wrap it in a host button.
- `ChatComposer` — the compose row: `onSend(text, mentions)` (required), `mentionCandidates`, `resolveMentionCandidates`, `autoFocus`, `disabled` (no drafting, emoji or sending), `buildAvatarUrl`, `labels`. Its handle's `prefill(text)` replaces the draft and focuses it.
- `ChatMessageBubble` — one message: `message`, `showAuthor` (false for a continuation), `showTimestamp`, `formattedTimestamp` (required); `currentUserId`, `onReact` (reactions need both), `onQuickReply(authorName)`, `onAct`, `buildAvatarUrl`, `labels`.
- `MessageReactions` — `reactions`: one badge per emoji, stacking the people behind it.
- `TypingIndicator` — `authors`, `label` (already composed) (required); `buildAvatarUrl`. Renders nothing when nobody is typing.
- `FailedReply` — `message` (required, with `failureDetail`), `buildReportUrl`, `labels`.
- `ReactionPicker` — `onPick(emoji)`, `onDismiss` (outside click or `Escape`) (required); `ownEmoji` (marked so picking it reads as withdrawing); `reactions` (who gave what, under the row); `memory`; `anchorRef` (the opening button, so its click toggles instead of dismissing and reopening); `labels`.
- `EmojiPicker` — the full categorized picker: `onPick` (required), `ownEmoji`, `labels`. `EmojiCategory` is one section: `key` and its `emojis`.
- `EmojiMemory` (`getItem`, `setItem`) — where recent emojis are kept; browser local storage by default, or the host's own (a spec, a host without storage). It never stores reactions.
- `recentEmojis(memory)` — the quick row, most recent first, topped up with defaults; `rememberEmoji(memory, emoji)` records a pick and returns the new row.
- `MentionSuggestions` — the `@` list: `candidates`, `highlightedIndex`, `onSelect(candidate)`, `onHighlight(index)` (required); `id` (gives options ids for `aria-activedescendant`), `aria-label`, `buildAvatarUrl`.
- `PersonAvatarCircle` — an avatar: `userId`, `name`, `hasAvatar`, `size` (required); `ownerType`, `avatarSize`, `version`, `buildAvatarUrl`, `className`.
- `getAvatarColor(seed)` — the deterministic fallback color for an id.
- `AnchoredOverlay` — positions a picker or menu beside its anchor outside the canvas clip (see Overlays in the skill).

## Not the topic-based chat

The standalone Chat subpath (the topic-based chat of `cratis-components-host-chat`) has its own message type with `body`, `topicId` and `mentions`, and sends through `onSendMessage`. Never mix the two: a board conversation uses this kit's `ChatMessage` (`text`) and `onSend`, and imports both from the Canvas subpath.
