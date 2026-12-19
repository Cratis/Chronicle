<!-- cratis-ai-managed: skills/cratis-components-build-canvas/references/typescript-props.md -->
# Canvas props reference

## Contents

- Board
- Shapes
- Standalone chrome
- Chat kit

Everything imports from `@cratis/components/Canvas`. Required props are marked with `*`; TypeScript checks the rest.

## Board

- **CanvasProps<T extends CanvasItemData>**: `children`, `items: T[]`, `renderItem(item) => PIXI.Container`, `onItemPointerDown(item, event)`, `onReady({ app, world })`, `onTransformChange(zoom, pan)`, `initialZoom`, `initialPan`, `minZoom`, `maxZoom`, `showControls`, `showMinimap`, `minimapWorldWidth`, `minimapWorldHeight`, `minimapItems: MinimapItem[]`, `controlsPlacement: 'bottom-left' | 'bottom-right'`, `className`, `style`, `onHelp`, `helpTitle`, `controlsLabels: CanvasControlsLabels`, `controlsIcons: CanvasControlsIcons`, `controlsFollowViewportInsets`, `controlsGlassSurface: ReactNode`, `disableControlsGlass`, `captureAttributes: { layer?, content?, transformHost? }`, `onHandleReady(handle: CanvasHandle)`, `readOnly`, `backgroundDragPans`.
- **CanvasHandle**: `smoothPanToWorld(x, y, durationMs?)`, `smoothPanZoomToWorld(x, y, targetZoom?, durationMs?)`, `getContainerRect(): DOMRect | null`, `getItemBounds(): MinimapItem[]`.
- **CanvasItemProps**: `x`*, `y`*, `children`*, `id`, `zIndex`, `onSize(width, height)`.
- **CanvasOverlayProps**: `children`*.
- **AnchoredOverlayProps**: `anchorRef`*, `open`*, `children`*, `side: AnchoredOverlaySide` (`'above' | 'below' | 'left' | 'right'`), `align: AnchoredOverlayAlign` (`'left' | 'right' | 'center'`), `gap`.

## Shapes

- **NoteProps**: `note: NoteData`*, `selected`*, `onSelect(id, additive)`*, `onMove(id, x, y)`*, `onResize(id, x, y, width, height)`*, `onTextChange(id, text)`*, `onMoveEnd(id)`, `onResizeEnd(id)`, `onExpandedChange(id, isExpanded)`.
- **RegionProps**: `region: RegionData`*, `selected`*, `onSelect`*, `onMove`*, `onResize`*, `onNameChange(id, name)`*, `onMoveEnd`, `onResizeEnd`, `children`.
- **Messages**: `ItemAddedToRegion` / `ItemRemovedFromRegion` (`regionId`, `itemId`), `NoteTextChanged` (`noteId`, `text`), `ChatMessageAdded` (`chatId`, `text`).
- **itemsWithinRegion**(`regionBounds`, `items: Iterable<[string, RegionContainmentBounds]>`, `excludeId?`) returns `string[]`.

## Standalone chrome

Only with `showControls={false}`:

- **CanvasControlsProps**: `getZoom`*, `onZoomIn`*, `onZoomOut`*, `onZoomReset`*, `showMinimapToggle`, `minimapRef: RefObject<CanvasMinimapHandle | null>`, `minimapWorldWidth`, `minimapWorldHeight`, `minimapItems`, `onMinimapPan(pan)`, `placement`, `onHelp`, `helpTitle`, `labels`, `icons`, `followViewportInsets`, `glassSurface`, `disableGlass`, `contentCaptureAttribute`.
- **CanvasMinimapProps**: `worldWidth`, `worldHeight`, `items`, `onRequestPan(pan)`; ref handle `update(pan, zoom, canvasWidth, canvasHeight)`.

## Chat kit

- **ChatProps**: `messages`*, `onSend(text)`*, `onClose`*, `id`, `title`, `autoFocus`, `variant: ChatVariant`, `mentionCandidates`, `resolveMentionCandidates(query)`, `typingAuthors`, `currentUserId: Guid`, `onReact(messageId, emoji)`, `onAct(messageId)`, `canAct(message)`, `buildAvatarUrl(params)`, `buildReportUrl(details)`, `labels: ChatLabels`.
- **ChatBubbleProps**: `authorId`*, `authorName`*, `hasAvatar`*, `size`, `suppressPreview`, `previewMessage`, `previewTimestamp`, `replyCount`, `showThinkingBubbles`, `selected`, `buildAvatarUrl`.
- **ChatComposerProps**: `onSend(text, mentions)`*, `mentionCandidates`, `resolveMentionCandidates`, `autoFocus`, `disabled`, `buildAvatarUrl`, `labels`; ref `ChatComposerHandle.prefill(text)`.
- **ChatMessageBubbleProps**: `message`*, `showAuthor`*, `showTimestamp`*, `formattedTimestamp`*, `currentUserId`, `onReact`, `onQuickReply(authorName)`, `onAct`, `buildAvatarUrl`, `labels`.
- **MessageReactionsProps**: `reactions`*. **TypingIndicatorProps**: `authors`*, `label`*, `buildAvatarUrl`. **FailedReplyProps**: `message`*, `buildReportUrl`, `labels`.
- **ReactionPickerProps**: `onPick(emoji)`*, `onDismiss`*, `ownEmoji`, `reactions`, `memory: EmojiMemory`, `anchorRef`, `labels` (`pickEmoji`, `allEmojis`, `emojiPicker`). **EmojiPickerProps**: `onPick`*, `ownEmoji`, `labels` (`allEmojis`, `pickEmoji`, `emojiCategories`, `categories`).
- **MentionSuggestionsProps**: `candidates`*, `highlightedIndex`*, `onSelect(candidate)`*, `onHighlight(index)`*, `id`, `aria-label`, `buildAvatarUrl`.
- **PersonAvatarCircleProps**: `userId`*, `name`*, `hasAvatar`*, `size`*, `ownerType: 'Users' | 'Personas' | 'Agents'`, `avatarSize: 'Small' | 'Medium'`, `version`, `buildAvatarUrl`, `className`.
- Helpers: `findOwnReaction(reactions, userId)`, `recentEmojis(memory)`, `rememberEmoji(memory, emoji)`, `extractMentions` / `findMentionRanges` / `mentionSegments(text, candidates)`, `getAvatarColor(seed)`.
