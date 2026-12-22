<!-- cratis-ai-managed: skills/cratis-components-choose-control/references/typescript-common.md -->
# Common controls in TypeScript

## Contents

- Shared types
- Text, numbers and dates
- Choices
- Actions and navigation
- Structure and icons

Import everything named here from `@cratis/components/Common` unless stated. "Native attributes" means the props type extends that element's React HTML attributes, so `name`, `form`, `defaultValue`, `onBlur`, `data-*` and the rest pass through to the real element. A control takes a `ref` only where one is listed. Controls without native attributes accept only their own props: the types below, plus the plain flags and strings in the skill's catalog (`disabled`, `readOnly`, `invalid`, `required`, `id`, `name`, `placeholder`, `className`, `aria-label`, `aria-labelledby`, `aria-describedby`) where the catalog lists them. `pt` is typed by the control's `<Control>Parts` type unless stated.

## Shared types

- `ChangeHandler<T>` is `(value: T, meta?: ChangeMeta) => void`; `ChangeMeta` is `{ source: 'user' | 'programmatic' | 'reset'; nativeEvent?: Event }`. Import both from `@cratis/components/types` when you type a handler yourself.
- Enums are imported values: `NumberInputCommitReason` (`Blur`, `Enter`, `Paste`, `Step`) and `ToolbarFocusMode` (`Arrows`, `SingleTabStop`, `None`). Unions such as `TextInputType`, `ButtonVariant`, `ButtonTone`, `ButtonShape`, `TooltipPosition`, `ComboBoxFilter` and `SurfaceElement` take string literals.

## Text, numbers and dates

- `TextInput`: native `input` attributes plus `type?: TextInputType`, `invalid?: boolean`, `onChange?: ChangeHandler<string>`; ref `HTMLInputElement`.
- `TextArea`: native `textarea` attributes plus `invalid?`, `onChange?: ChangeHandler<string>`; ref `HTMLTextAreaElement`.
- `NumberInput`: required `value: number | null` and `onChange: (value: number | null) => void`; `onCommit?: (value: number | null, reason: NumberInputCommitReason) => void`; `min`, `max`, `step`, `minimumFractionDigits`, `maximumFractionDigits` are numbers; `prefix`, `suffix`, `description`, `errorMessage` are `ReactNode`; `formatLocale?: string` (legacy `locale?: string`); `useGrouping` and `showSteppers` are booleans; no ref.
- `NumericInput`: native `input` attributes except `type`, `value` and `defaultValue`, plus `value?: number`, `onChange?: ChangeHandler<number | undefined>`, `invalid?`; ref `HTMLInputElement`.
- `DatePickerInput`: required `value: Date | null` and `onChange: ChangeHandler<Date | null>`; `onBlur?: FocusEventHandler<HTMLElement>`; `formatLocale?: string`; `minDate`, `maxDate`: `Date`; `hourFormat?: '12' | '24'`; `showTime`, `showIcon`, `showButtonBar`, `isNonModal` are booleans; `openCalendarLabel`, `todayLabel`, `clearLabel` are strings; `style?: CSSProperties`; `pt?: DatePickerInputPassThrough`; no ref. `meta.nativeEvent` is present only for the Today and Clear actions. Leave out `dateFormat`, `ptOptions` and `unstyled`; they are ignored.

## Choices

- `ComboBox`: required `options: ComboBoxOption[]` (`{ key: string; label: string; description?: ReactNode; disabled?: boolean }`), `value: string | null` and `onChange: (key: string | null) => void`; `allowFreeText?: boolean` (commits unlisted text on blur or Enter as `value`); `inputValue?: string`, `onInputChange?: (text: string) => void`; `filter?: ComboBoxFilter` (`'contains' | 'startsWith' | 'none'`); `action?: ComboBoxAction` (`{ label: string; onAction: (inputValue: string) => void | Promise<void> }`); `optionLayout?: 'inline' | 'stacked'`; `openOnFocus` and `loading` are booleans; `loadingMessage`, `emptyMessage`, `failure`, `description`, `errorMessage` are `ReactNode`.
- `ToggleGroup`: required `options: ToggleGroupOption[]` (`{ value: string; label: ReactNode; icon?: ReactNode; disabled?: boolean }`), `value: string` and `onChange: (value: string) => void`. There is no empty selection, so hold a `string`, not `string | null`.
- `Tabs`: required `tabs: TabItem[]` (`{ id: string; label: ReactNode; content: ReactNode; disabled?: boolean }`), `value: string` (the selected `id`) and `onChange: (id: string) => void`.
- `TagGroup`: required `value: string[]` and `onChange: (value: string[]) => void`; `separators?: string[]`; `removeLabel?: (value: string) => string`; `removeIcon?: ReactNode`.
- `Checkbox`, `Switch`: native checkbox attributes (`checked`, `defaultChecked`, `name`, `value`) plus `label?: ReactNode`, `readOnly?`, `invalid?`, `onChange?: ChangeHandler<boolean>`, `className?`, `style?`; ref `HTMLInputElement`.
- `Radio`: as `Checkbox`, but `name: string` and `value: string | number` are required.
- `Dropdown` lives in its own subpath, `@cratis/components/Dropdown`; its contract is in the Dropdown topic listed in the entry reference.

## Actions and navigation

- `Button`: native `button` attributes plus `label?: ReactNode`, `icon?: ReactNode`, `loading?`, `variant?: ButtonVariant`, `tone?: ButtonTone`, `shape?: ButtonShape`, `size?: 'small' | 'normal' | 'large'`, `type?: 'button' | 'submit' | 'reset'`, `tooltip?: string`, `tooltipOptions?: { position?: TooltipPosition; className?: string }`, `children?`; ref `HTMLButtonElement`. Do not write the deprecated `text`, `link`, `outlined`, `rounded` or `severity`.
- `IconButton`: `Button` props without `label` and `children`, with required `icon: ReactNode` and `'aria-label': string`; `pt?: IconButtonParts` (the same keys as `ButtonParts`: `root`, `icon`, `label`, `spinner`); ref `HTMLButtonElement`.
- `Tooltip`: `children` is one focusable `ReactElement`, such as a `Button`; `content?: ReactNode`; `position?: TooltipPosition`; `disabled?: boolean` suppresses it; `className?: string` lands on the trigger element. No `pt`.
- `ActionMenubar`: required `model: ActionMenuItem[]` (`{ label?: string; icon?: ReactNode; command?: () => void; disabled?: boolean; className?: string; severity?: ButtonSeverity; template?: (item: ActionMenuItem) => ReactNode }`); `focusMode?: ToolbarFocusMode`; `pt?: ButtonParts`. `ButtonSeverity` is `'secondary' | 'info' | 'success' | 'warn' | 'help' | 'danger' | 'contrast'`.
- `Breadcrumbs`: required `items: BreadcrumbItem[]` (`{ label: ReactNode; href?: string; onNavigate?: () => void }`); `separator?: ReactNode`; `'aria-label'?: string`; `className?: string` on the root; `pt?: BreadcrumbsParts` (`root`, `item`, `link`, `separator`), each `BreadcrumbsPartAttributes`: `className`, `style`, `title` and `data-*` only.

## Structure and icons

- `Page`: native `div` attributes plus required `title: string`, `showTitle?`, `landmark?`, `panel?`; no ref. The root and the content region are flex columns with `height: 100%` and `flex: 1`, and the content region (`main`) has `overflow: hidden`. Content taller than the view is clipped, not scrolled, and the page itself never scrolls. Put the scrolling element inside: a child with `flex: 1`, `min-height: 0` and `overflow: auto`. The ancestors need a definite height for `Page` to fill; without one the page grows with its content and nothing is clipped. `className` is added to the root after the layout classes; `style` and the other attributes also land on the root, not on `main`.
- `Surface`: HTML attributes plus `as?: SurfaceElement` (`'div' | 'section' | 'article'`); ref `HTMLElement`.
- `FormElement`: required `icon: ReactNode` and `children: ReactNode`.
- `ErrorBoundary`: required `children`; `fallback?: ReactNode | ((reset: () => void) => ReactNode)`; `onError?: (error: unknown, errorInfo: ErrorInfo) => void`; `onReset?: () => void`.
- `IconDisplay`: required `icon: Icon` (`string | ReactNode`); `className?`. `normalizeIconClass(icon: string)` returns `NormalizedIconClass` (`{ className: string }`).
