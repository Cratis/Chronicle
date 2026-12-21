<!-- cratis-ai-managed: skills/cratis-components-host-chat/references/typescript-layouts.md -->
# Embedded chat layouts in TypeScript and React

Use these when the page, not a sliding panel, hosts the chat. They have no header, close or back button, portal, or naming request.

## Topic list beside a conversation

The host owns which topic is open, filters its messages, and requests a name itself: neither standalone component calls a naming handler. The exported helpers reproduce the sidebar's rule.

```tsx
import { useState } from 'react';
import {
    ChatConversation, ChatTopicList, chatIdentifierString, isTopicUnnamed, sameChatIdentifier, shouldRequestTopicName,
    type ChatAuthor, type ChatIdentifier, type ChatMention, type ChatMessage, type ChatStatus, type ChatTopic,
} from '@cratis/components/Chat';

type DeskProps = {
    topics: ChatTopic[]; topicsStatus: ChatStatus;
    messages: ChatMessage[]; messagesStatus: ChatStatus;
    send: (topicId: ChatIdentifier, body: string, mentions: ChatMention[]) => void;
    nameTopic: (topic: ChatTopic, firstMessageBody: string) => void;
    startTopic: () => void;
    authorOf: (authorId: ChatIdentifier) => ChatAuthor;
};

export function SupportDesk({ topics, topicsStatus, messages, messagesStatus, send, nameTopic, startTopic, authorOf }: DeskProps) {
    const [openId, setOpenId] = useState<ChatIdentifier>();
    const openTopic = topics.find(topic => sameChatIdentifier(topic.id, openId));
    const thread = messages.filter(message => sameChatIdentifier(message.topicId, openId));

    return <div className="support-desk">
        <ChatTopicList topics={topics} status={topicsStatus} authorOf={authorOf}
            onOpen={topic => setOpenId(topic.id)} onStart={startTopic} />
        {openTopic && <ChatConversation key={chatIdentifierString(openTopic.id)}
            messages={thread} status={messagesStatus} authorOf={authorOf}
            onSendMessage={(body, mentions) => {
                send(openTopic.id, body, mentions);
                if (shouldRequestTopicName(isTopicUnnamed(openTopic), thread.length)) nameTopic(openTopic, body);
            }} />}
    </div>;
}
```

- Key the conversation by the topic identifier. It keeps the unsent draft and its picked mentions in its own state, so one instance reused across topics would show one topic's draft in another and send it there.
- `send` follows the sidebar's rules: check the command result, report a failure and keep the body and mentions under the topic it received for a retry.
- `ChatConversation` renders the messages it is given, in order; it does not filter by topic. Its send callback has no topic identifier, so add it from host state.
- `ChatTopicList` orders topics by activity and has no selected state. `onStart` raises the new-topic intent and returns nothing; open the created topic from host state.
- When access is lost, clear `openId` and the denied rows here too; the statuses only change what each component renders.
- Pass labels directly: `ChatTopicListLabels` to the list and `ChatConversationLabels` to the conversation, without the sidebar's `topicList` or `conversation` nesting.
- Every other conversation option (`actions`, mentions, `typingAuthors`, `renderMessageExtra`, `quickReply`, `autoFocus`) and list option (`topicActions`, `isTopicUnnamed`, `renderAvatar`, `buildAvatarUrl`) behaves as on the sidebar; see the composition topic of this reference.

## Render a stored body

`ChatMessageBody` renders one body with its mentions marked, for a transcript, notification or application-owned message list:

```tsx
<ChatMessageBody body={message.body} mentions={message.mentions} />
```

It renders plain text, not HTML or Markdown. Each supplied mention found in the text gets the `cratis-chat-message__mention` class and `data-kind`. The attribute is omitted when a person and an agent in `mentions` share that name, ignoring case. Other text is unchanged. Omit `mentions` when the body has none.
