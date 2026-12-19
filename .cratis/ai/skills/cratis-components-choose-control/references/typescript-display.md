<!-- cratis-ai-managed: skills/cratis-components-choose-control/references/typescript-display.md -->
# Display components in TypeScript

Import from `@cratis/components/Display`. These components take only their listed props, all optional, and take no ref.

- `Message`: `severity?: MessageSeverity` (`'info' | 'success' | 'warn' | 'error' | 'secondary' | 'contrast'`); `text?: ReactNode`, or `children`, which wins; `icon?: ReactNode | false`, where `false` hides the severity symbol; `live?: boolean`, where `false` drops the `alert`/`status` role; `className?`.
- `Badge`: `value?: ReactNode` or `children`; `severity?: BadgeSeverity` (`'secondary' | 'info' | 'success' | 'warn' | 'danger' | 'contrast'`); `size?: 'small' | 'large' | 'xlarge'`; `shape?: 'circle'`; `className?`.
- `Tag`: `value?: ReactNode` or `children`; `severity?: TagSeverity` (same values as `BadgeSeverity`); `rounded?: boolean`; `icon?: ReactNode`, where a string is a complete icon-font class; `className?`.
- `Chip`: `label?: string`; `icon?: ReactNode`; `removable?: boolean` with `onRemove?: () => void`; `removeAriaLabel?: string` to localize the remove action; `className?`.
- `Avatar`: `image?: string` (URL), shown in place of `label` (initials) or `icon`; `alt?: string` for the image; `size?: 'normal' | 'large' | 'xlarge'`; `className?`.
- `ProgressBar`: `value?: number` (percent); `mode?: 'determinate' | 'indeterminate'`; `showValue?: boolean` hides the percentage when `false`; `aria-label` or `aria-labelledby` names the operation; `className?`.
- `ProgressSpinner`: `aria-label?: string` names what is loading; `style?: CSSProperties` sets its width and height; `className?`.
- `Skeleton`: `width`, `height` and `borderRadius` are CSS length strings; `circle?: boolean` uses `height` for both sides; `className?`.
