<!-- cratis-ai-managed: skills/cratis-components-host-chat/references/typescript.md -->
# Host topic-based chat in TypeScript and React

## Contents

- Default: bind observable queries
- Host-owned data
- Controlled selection and denial
- Off the usual path
- Topic references

Import every chat export from `@cratis/components/Chat`; the conversation kit (`ChatComposer`, `ChatMessageBubble`, the kit's `Chat`) comes only from `@cratis/components/Canvas`. Import styles once: `@cratis/components/styles`, or `@cratis/components/styles/base` plus `@cratis/components/Chat/styles`. Names below are illustrative.

## Default: bind observable queries

Render the sidebar under the application's `<Arc>` provider. Pass the generated query classes themselves, not their `.use()` results; the wrapper subscribes to topics on mount and to the open topic's messages. The rows the queries return must already satisfy `ChatTopic` and `ChatMessage`; when they do not, use host-owned data and map them.

`execute()` returns an unsuccessful `CommandResult` instead of throwing, and the composer has already cleared the draft, so check every result. A failed send is kept under the topic identifier the callback received and retried from the header of that topic only.

```tsx
import { useState } from 'react';
import { Guid } from '@cratis/fundamentals';
import {
    ChatAuthorKind, ChatSidebarForObservableQueries, chatIdentifierString,
    type ChatIdentifier, type ChatMention,
} from '@cratis/components/Chat';
import { Topics, Messages, StartTopic, SendMessage } from './proxies';

type FailedSend = { body: string; mentions: ChatMention[] };

type SupportChatProps = {
    open: boolean; onClose: () => void;
    nameOf: (id: string) => string;
    report: (problem: string) => void;
};

export function SupportChat({ open, onClose, nameOf, report }: SupportChatProps) {
    const [startTopic] = StartTopic.use();
    const [sendMessage] = SendMessage.use();
    const [failedSends, setFailedSends] = useState<Record<string, FailedSend>>({});

    const send = async (topicId: ChatIdentifier, body: string, mentions: ChatMention[]) => {
        const key = chatIdentifierString(topicId);
        sendMessage.topicId = Guid.parse(key);
        sendMessage.body = body;
        sendMessage.mentions = mentions;
        const result = await sendMessage.execute().catch(() => undefined);
        setFailedSends(current => {
            const next = { ...current };
            if (result?.isSuccess) delete next[key];
            else next[key] = { body, mentions };
            return next;
        });
        if (!result?.isSuccess) report('The message was not sent.');
    };

    return <ChatSidebarForObservableQueries
        open={open}
        onClose={onClose}
        topicsQuery={Topics}
        messagesQuery={Messages}
        messagesArguments={topicId => topicId === undefined ? undefined : { topicId: Guid.parse(chatIdentifierString(topicId)) }}
        onStartTopic={async () => {
            const topicId = Guid.create();
            startTopic.topicId = topicId;
            const result = await startTopic.execute().catch(() => undefined);
            if (result?.isSuccess) return topicId;
            report('The topic was not started.');
            return undefined;
        }}
        onSendMessage={send}
        renderHeaderActions={topic => {
            if (topic === undefined) return null;
            const failed = failedSends[chatIdentifierString(topic.id)];
            return failed && <button type="button" onClick={() => send(topic.id, failed.body, failed.mentions)}>Retry message</button>;
        }}
        authorOf={authorId => ({ name: nameOf(String(authorId)), kind: ChatAuthorKind.User })} />;
}
```

- Keep `open` in the parent's state and render `SupportChat` while closed; `onClose` sets it to false.
- `messagesArguments` is called with `undefined` while the list shows; returning `undefined` holds the messages subscription.
- Neither callback adds data: the started topic and the sent message appear when the queries deliver them. `report` stands for the application's feedback channel (see `cratis-components-coordinate-feedback`); a richer report reads `exceptionMessages`, `validationResults` and `isAuthorized` from the result.
- Store the reported mentions with the message and return them on it as `mentions` (`id`, `name`, `kind`), or the body renders without highlights. Property names follow the application's commands.
- Check: fail a send, open another topic, and retry from the first topic's header; the message lands in the first topic.

## Host-owned data

Use `ChatSidebar` when the host already subscribes, maps rows into the chat shape, or combines sources. Always pass both statuses; without them a loading, failed or denied query renders as an empty chat. There is no exported status resolver, so map the Arc result flags in this order:

```tsx
import { useState } from 'react';
import type { QueryResultWithState } from '@cratis/arc/queries';
import { Guid } from '@cratis/fundamentals';
import { ChatSidebar, ChatStatus, type ChatIdentifier, type ChatMention } from '@cratis/components/Chat';
import { Topics, Messages } from './proxies';

type QueryFlags = Pick<QueryResultWithState<unknown>,
    'isAuthorized' | 'hasExceptions' | 'isValid' | 'isPerforming' | 'isReady' | 'isSuccess'>;

const chatStatus = (result: QueryFlags): ChatStatus =>
    !result.isAuthorized ? ChatStatus.Unauthorized
        : result.hasExceptions || !result.isValid ? ChatStatus.Failed
        : result.isPerforming || !result.isReady ? ChatStatus.Loading
        : result.isSuccess ? ChatStatus.Ready : ChatStatus.Failed;

type PanelProps = {
    open: boolean; onClose: () => void;
    send: (topicId: ChatIdentifier, body: string, mentions: ChatMention[]) => void;
};

export function SupportChatPanel({ open, onClose, send }: PanelProps) {
    const [topicId, setTopicId] = useState<string>();
    const [topics] = Topics.use();
    const topicsStatus = chatStatus(topics);
    const denied = topicsStatus === ChatStatus.Unauthorized;
    const openId = denied ? undefined : topicId;
    const [messages] = Messages.use(openId === undefined ? undefined : { topicId: Guid.parse(openId) });

    return <ChatSidebar
        open={open}
        onClose={onClose}
        topics={denied ? [] : topics.data}
        topicsStatus={topicsStatus}
        messages={messages.data}
        messagesStatus={chatStatus(messages)}
        selectedTopicId={openId ?? null}
        onTopicSelected={id => setTopicId(id === undefined ? undefined : String(id))}
        onSendMessage={send} />;
}
```

`send` follows the same rules as the default path: check the result and keep a failed body under the topic it received. Map rows into `ChatTopic` and `ChatMessage` first when they differ, for example an author kind of the backend's own. `messages` may hold the whole chat or only the open topic; the sidebar filters by `topicId`, so rows Arc still holds for the previous arguments never show in the new topic. If the host keeps a cached history while a query reloads or fails, scope it to the open topic and drop it on `Unauthorized`.

## Controlled selection and denial

Pass `selectedTopicId` (an identifier, or `null` for the list) when selection lives in the URL or other host state, and store every value `onTopicSelected` reports: opening a topic, going back (`undefined`), and a started topic. Changes the host makes through `selectedTopicId` are not reported back. Each switch, including a direct host-driven one, remounts the conversation, so an unsent draft never follows to another topic. Omit `selectedTopicId` to let the sidebar own selection; `onTopicSelected` then only observes. The observable-query wrapper always owns selection.

The statuses gate only the list and the conversation. On denial the header still shows the open topic's title and whatever `renderHeaderActions` returns, so the example above clears the rows and the selection itself. Gate header actions on the same access. The wrapper keeps its selection even while closed, so remount it with a new React `key` to drop it. The server must refuse the reads and writes regardless.

## Off the usual path

- **Blocking panel:** pass `modal` for a backdrop with Escape and outside-press dismissal; the default panel leaves the page usable and moves no focus. Pass `autoFocus` to focus the composer when a conversation opens.
- **Placement:** `position="left"` and `width="20rem"` move and size the panel.
- **Overlay container:** when the panel and emoji picker must mount inside an application element, give the components provider an `overlayEnvironment`. Returning `null` defers them until the element exists:

```tsx
import { CratisComponentsProvider } from '@cratis/components';
import type { CratisOverlayEnvironment } from '@cratis/components/renderer';

const overlays: CratisOverlayEnvironment = { getContainer: () => document.getElementById('overlay-root') };

<CratisComponentsProvider overlayEnvironment={overlays}>{children}</CratisComponentsProvider>
```

## Topic references

- [Composition](typescript-composition.md): authors and avatars, mentions, typing, message and topic actions, header and message extras, naming, labels and parts.
- [Layouts](typescript-layouts.md): a topic list and a conversation embedded in a page, and rendering a stored body with `ChatMessageBody`.
