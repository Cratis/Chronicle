<!-- cratis-ai-managed: skills/cratis-components-build-canvas/references/typescript-chat.md -->
# Conversations on a board in React

A station on the board carries a comment thread (names are illustrative). The host owns the messages, the open state and every write; `Chat` never appends a sent message itself.

```tsx
import { Guid } from '@cratis/fundamentals';
import { CanvasItem, Chat, ChatBubble, findOwnReaction, type ChatMessage } from '@cratis/components/Canvas';

type StationThreadProps = {
    station: Station; messages: ChatMessage[]; currentUserId: Guid; open: boolean; onToggle: () => void;
    addComment: (stationId: string, text: string) => void;
    react: (messageId: Guid, emoji: string, own?: { reactionId: Guid; emoji: string }) => void;
};

export function StationThread({ station, messages, currentUserId, open, onToggle, addComment, react }: StationThreadProps) {
    const latest = messages.at(-1);
    return <>
        {latest && (
            <CanvasItem x={station.x + 170} y={station.y}>
                <button type="button" aria-label={`Comments on ${station.name}`} aria-expanded={open} onClick={onToggle}>
                    <ChatBubble authorId={latest.authorId} authorName={latest.authorName} hasAvatar={latest.hasAvatar}
                        previewMessage={latest.text} previewTimestamp={latest.timestamp} replyCount={messages.length - 1}
                        suppressPreview={open} selected={open} />
                </button>
            </CanvasItem>
        )}
        {open && (
            <CanvasItem x={station.x + 240} y={station.y} zIndex={10}>
                <Chat id={station.id} messages={messages} autoFocus currentUserId={currentUserId}
                    onSend={text => addComment(station.id, text)} onClose={onToggle}
                    onReact={(messageId, emoji) => react(messageId, emoji,
                        findOwnReaction(messages.find(m => m.id.toString() === messageId.toString())?.reactions, currentUserId))} />
            </CanvasItem>
        )}
    </>;
}
```

- `ChatBubble` is not focusable and opens nothing, so the host button supplies the name and activation.
- The floating panel is 280 pixels wide with its own header and close button. Inside a frame that already has a heading, pass `variant={ChatVariant.Docked}`; it then fills its container.
- A `ChatMessage` needs `id`, `authorId` (`Guid`), `authorName`, `authorInitials`, `hasAvatar`, `authorKind` (`ChatAuthorKind.User` or `Agent`), `text` and `timestamp`; `reactions` group users per emoji.
- Import `ChatMessage` and `Chat` from `@cratis/components/Canvas`. The topic-based chat in `@cratis/components/Chat` has its own `ChatMessage` (`body`, `topicId`, `mentions`) and sends through `onSendMessage`; never mix its types or callbacks with this panel.

## Reactions

Reactions appear only when both `currentUserId` and `onReact` are given. One person has at most one reaction per message: with `findOwnReaction`, the host decides whether a pick gives a new reaction, changes the existing `reactionId` to another emoji, or (same emoji) withdraws it.

## Mentions, typing, failed turns and actions

- `mentionCandidates={people}` or `resolveMentionCandidates={query => searchPeople(query)}` (sync or async) turn on `@` mentions; each candidate has `id`, `name`, `hasAvatar`, `kind`, optional `avatarVersion`.
- `onSend` on `Chat` receives text only. With a fixed `mentionCandidates` list, `extractMentions(text, people)` finds who was addressed. With `resolveMentionCandidates`, the panel keeps the answers to itself: either compose `ChatComposer` (see Custom conversation surfaces), which hands the resolved mentions to `onSend`, or keep every candidate the resolver returned and match against those. Text matching knows names only, so two people with one name cannot be told apart.
- `typingAuthors` lists who is typing or working; the host detects it.
- A message with `failureDetail` shows a failed-turn line with "See error"; `buildReportUrl={details => ...}` adds a report link. There is no retry.
- `onAct={messageId => ...}` with `canAct={message => !message.didAct}` adds a "turn into an action" button.
- `buildAvatarUrl={({ userId, ownerType, avatarSize, version }) => ...}` switches from initials to images.

## Labels

`labels` takes `title`, `close`, `closePanel`, `noComments`, `typing` (`{name}`), `typingTwo` (`{first}`, `{second}`), `typingSeveral`, and nested `composer` (`placeholder`, `insertEmoji`, `send`, `sendMessage`, `reactionPicker`), `messageBubble` (`yourReaction`, `addReaction`, `quickReplyTo`, `convertToAction`, `reactionPicker`) and `failedReply` (`replyFailed`, `seeError`, `report`, `errorTitle`, `reportTitle`, `reportSummary`, `close`). The `title` prop wins over `labels.title`.

## Custom conversation surfaces

Compose the kit parts only when `Chat` cannot fit, for example when a send must carry who was mentioned; see the chat-kit section of the [props reference](typescript-props.md). A `ChatComposer` ref (`ChatComposerHandle`) exposes `prefill(text)`, and its `onSend` receives the text and the mentioned candidates: each pick, plus a typed name that exactly one candidate carries.

```tsx
import { ChatComposer, type MentionCandidate } from '@cratis/components/Canvas';

<ChatComposer
    resolveMentionCandidates={query => searchPeople(query)}
    onSend={(text, mentions: MentionCandidate[]) => addComment(station.id, text, mentions.map(m => m.id))} />
```

Render the messages above it with `ChatMessageBubble`, `TypingIndicator` and `FailedReply`.
