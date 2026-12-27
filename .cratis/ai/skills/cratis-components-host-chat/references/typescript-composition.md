<!-- cratis-ai-managed: skills/cratis-components-host-chat/references/typescript-composition.md -->
# Compose chat features in TypeScript and React

## Contents

- Authors and avatars
- Mentions and typing
- Message actions and extras
- Topic actions and header content
- Naming
- Labels and parts

Import `ChatAuthorKind` and the types from `@cratis/components/Chat`. `sidebarProps` stands for the required `ChatSidebar` props. The observable-query wrapper accepts every option here. `renderHeaderActions`, `onRequestTopicName`, `pt` and the nested `labels` are sidebar-only; `ChatConversation` and `ChatTopicList` take the rest that apply to them.

## Authors and avatars

```tsx
<ChatSidebar {...sidebarProps}
    authorOf={authorId => {
        const member = team.get(String(authorId));
        return member === undefined
            ? { name: 'Former member', kind: ChatAuthorKind.User }
            : { name: member.name, kind: member.isAgent ? ChatAuthorKind.Agent : ChatAuthorKind.User,
                hasAvatar: member.hasAvatar, avatarVersion: member.avatarVersion };
    }}
    buildAvatarUrl={({ ownerType, userId, avatarSize, version }) =>
        `/avatars/${ownerType}/${userId}/${avatarSize}?v=${version ?? 0}`} />
```

- `authorOf` runs at render time, so a renamed author or new avatar shows without rewriting messages. Without it the identifier is the name.
- An image loads only when `hasAvatar` is true and `buildAvatarUrl` is set; the chat requests `ownerType` `Agents` for agents and `Users` otherwise, at `Small` size. A failed image falls back to initials.
- Bump `avatarVersion` after an upload so the URL changes.
- `renderAvatar(authorId, author)` and `renderAuthorName(authorId, author)` replace the built-in circle and name text entirely.

## Mentions and typing

```tsx
<ChatSidebar {...sidebarProps}
    mentionCandidates={[{ id: 'reviewer', name: 'Review Agent', hasAvatar: false, kind: ChatAuthorKind.Agent }]}
    resolveMentionCandidates={query => searchTeam(query)}
    typingAuthors={replyPending ? [{ id: 'reviewer', name: 'Review Agent', hasAvatar: false, kind: ChatAuthorKind.Agent }] : []} />
```

- Use either candidate source or both; results merge by identifier. `resolveMentionCandidates` may return a list or a promise; stale answers are dropped and a rejection clears only resolved candidates. Omit both to turn mentions off.
- `onSendMessage` reports the mentions still present in the final text. Store them and return them on the message as `mentions`.
- `typingAuthors` shows one, two or "several" authors as typing; the host clears the list when the reply arrives.

## Message actions and extras

```tsx
type TicketMessage = ChatMessage & { ticketId?: string; failed?: boolean };

<ChatSidebar<TicketMessage> {...sidebarProps}
    actions={[
        { id: 'open-ticket', label: 'Open ticket', icon: <span aria-hidden="true">↗</span>,
          isAvailable: message => message.ticketId !== undefined, onInvoke: message => openTicket(message) },
        { id: 'copy', label: 'Copy text', icon: 'app-icon-copy', onInvoke: message => copyText(message.body) },
    ]}
    renderMessageExtra={message => message.failed ? <RetryNotice message={message} /> : null} />
```

- `icon` is required: an element, or a class name rendered as an icon-font glyph. `label` is the tooltip and accessible name. Without `isAvailable` the action shows on every message.
- `onInvoke` receives the host's full message type. The action changes nothing itself; supply updated data.
- `renderMessageExtra` adds host content under a body, such as reactions or a failure notice; give its controls accessible names.
- Quick reply is built in and prefills `@Name `; `quickReply={false}` removes it without affecting `actions`.

## Topic actions and header content

```tsx
<ChatSidebar {...sidebarProps}
    topicActions={[
        { id: 'rename', label: 'Rename', onInvoke: topic => promptRename(topic) },
        { id: 'archive', label: 'Archive', icon: 'app-icon-archive', onInvoke: topic => archive(topic.id) },
    ]}
    renderHeaderActions={openTopic => openTopic ? <RenameButton topic={openTopic} /> : null} />
```

- A topic action shows its `label` text when it has no `icon`; its accessible name is the label followed by the topic's name. Invoking it does not open the topic. `isAvailable(topic)` limits it.
- `renderHeaderActions` receives the open topic, or `undefined` while the list shows or when the open topic's row is missing from `topics`. It renders whatever the query statuses say, so gate actions on the caller's access yourself.
- A rename only shows once the stored name arrives in `topics`.

## Naming

```tsx
<ChatSidebar {...sidebarProps}
    onRequestTopicName={(topic, firstMessageBody) => suggestName(topic.id, firstMessageBody)}
    isTopicUnnamed={topic => !topic.name?.trim() || topic.name === 'Untitled'}
    labels={{ unnamedTopic: 'Naming…' }} />
```

- The handler runs right after `onSendMessage` is called, not after the send succeeds, when the open topic is in `topics`, is unnamed and has no rows in the supplied `messages`. It counts supplied rows, not stored history, so a topic whose messages are still loading counts as empty and a failed first send still requests a name. It is unawaited; make it safe to run twice.
- Override `isTopicUnnamed` only when the backend stores a literal placeholder. Compose with the exported `isTopicUnnamed` to keep the blank-name rule.
- If naming fails, store a fallback name or offer a rename action.

## Labels and parts

```tsx
<ChatSidebar {...sidebarProps}
    labels={{
        topics: 'Conversations',
        topicList: { newTopic: 'Start a conversation' },
        conversation: { empty: 'No replies yet.', composer: { placeholder: 'Ask the team…' } },
    }}
    pt={{ root: { 'data-testid': 'support-chat' }, close: { title: 'Close conversations' } }} />
```

- Pass only the strings to change; the rest keep their English defaults. Braced placeholders (`{name}`, `{minutes}`) are substituted.
- The provider's `messages` do not localize chat; its `catalog` does, and `labels` override individual strings.
- `pt` adds attributes to the panel parts; it cannot replace the back or close click handlers.
