<!-- cratis-ai-managed: skills/cratis-components-host-chat/references/presentation.md -->
# Chat presentation details

## Contents

- Messages and authors
- Composer
- Actions
- Panel and overlays
- Labels
- Styling

## Messages and authors

`authorOf` turns an author identifier into a name and a kind (person or agent) at render time, so a renamed author or a new avatar shows without rewriting messages; without it the raw identifier is shown as the name. The built-in avatar is an initials circle derived from the name, colored by the identifier. It shows an image only when the author has an avatar and `buildAvatarUrl` is supplied, requesting owner type `Agents` for agents and `Users` otherwise at `Small` size, and falls back to initials when the image fails to load. Change `avatarVersion` after an upload so the URL changes. `renderAvatar` and `renderAuthorName` replace the built-in circle and name text entirely.

Consecutive messages by one author show the author row once. A timestamp shows on the last message of a same-author, same-minute run, as `just now`, `5m ago`, `3h ago`, then a locale date.

The conversation scrolls to the newest message whenever it receives a different messages array or the number of typing authors changes. The sidebar re-filters the open topic's messages on each of its renders, so any sidebar render scrolls; a host-owned conversation scrolls whenever the host passes a new array.

## Composer

Typing `@` opens suggestions from `mentionCandidates`, `resolveMentionCandidates` or both, merged by identifier; omit both to turn mentions off. Arrow keys move the highlight, Enter or Tab picks, and Escape closes only the suggestions. Lookup results for outdated text are discarded, and a rejected lookup clears only the resolved candidates. Mention matching is case-insensitive and the longest name wins; a name continuing into a longer word is not a mention.

The emoji button opens a row of recent emoji and a full categorized picker, inserts at the caret, and remembers recent choices in browser storage without any callback.

`typingAuthors` shows one, two or several authors as typing, with avatars; the host clears the list when the reply arrives. Typing is hidden while the messages query is denied.

## Actions

Message actions appear as a button row on a message when it is hovered or focused, and stay in the Tab order. An action's `icon` is required (an element, or a class name rendered as an icon-font glyph) and its `label` is the tooltip and accessible name. Quick reply is built in: it prefills the composer with `@Name ` for the author and does not send; turning it off does not affect other actions.

Topic actions sit beside each topic's open button. Without an `icon` the label text shows; the accessible name is the label followed by the topic's name. Invoking one does not open the topic.

Without `isAvailable` an action shows on every message or topic. Actions receive the host's full message or topic object. No action changes data itself: the host applies the change and supplies the updated data.

## Panel and overlays

By default the sidebar is non-modal: it does not move or trap focus and does not close on Escape or an outside click, so the page behind stays usable. Only the close button dismisses it, by calling `onClose`; the host sets `open` to false. Back returns to the topic list. Move focus into the panel yourself when it opens from a keyboard action, or use `autoFocus` to focus the composer when a conversation mounts.

The non-modal panel and the composer's emoji picker portal into the container returned by the components provider's `overlayEnvironment.getContainer()`, the document body by default. While it returns nothing they do not render and ask again on later renders; they never fall back to the body. The panel slides in and out unless reduced motion is requested, and server rendering emits no panel markup.

With `modal`, the panel renders as a modal overlay: a backdrop blocks the page and Escape or a press outside the panel calls `onClose`.

## Labels

Every string is English by default and is translated by the components provider catalog (`components.chat.*` message ids); the component's `labels` override it. Unset fields keep their default; placeholders in braces are substituted. The close glyph comes from the provider's `close` icon.

- Sidebar (`ChatSidebarLabels`): `topics` (list title), `unnamedTopic` (title and list rows), `back`, `close`, `topicList`, `conversation`.
- Topic list (`ChatTopicListLabels`): `newTopic`, `unnamedTopic`, `startedBy` (`{name}`), `loading`, `failed`, `unauthorized`, `empty`, `timestamps`.
- Conversation (`ChatConversationLabels`): `loading`, `failed`, `unauthorized`, `empty`, `typing` (`{name}`), `typingTwo` (`{first}`, `{second}`), `typingSeveral`, `quickReplyTo` (`{name}`), `timestamps`, `composer`.
- Composer (`ChatComposerLabels`): `placeholder`, `insertEmoji`, `send` (tooltip), `sendMessage` (accessible name), `reactionPicker`.
- Emoji: `reactionPicker` takes `pickEmoji`, `allEmojis` and `emojiPicker`; `emojiPicker` takes `pickEmoji`, `allEmojis`, `emojiCategories` and `categories`, keyed `smileys`, `people`, `nature`, `food`, `activity`, `travel`, `objects`, `symbols`, `flags`.
- Timestamps (`RelativeTimestampLabels`): `justNow`, `minutesAgo` (`{minutes}`), `hoursAgo` (`{hours}`).

## Styling

- Parts through `pt` (`ChatSidebarParts`): `backdrop`, `root`, `header`, `title`, `back`, `close`, `content`; each takes element attributes such as class, style, ARIA and `data-*`. `back` and `close` take button attributes except the click handler and type.
- The panel exposes `data-position`, `data-open`, `data-selected` (a topic is open), `data-entering` and `data-exiting` for styling states.
- A rendered mention carries the class `cratis-chat-message__mention` and `data-kind` (`user` or `agent`). If the supplied mentions include a person and an agent with the same name, ignoring case, `data-kind` is omitted for that name. Mentions marked as `agent` get a dotted underline by default.
- Colors come from the `--cratis-*` theme tokens (see `cratis-components-theme-application`).
