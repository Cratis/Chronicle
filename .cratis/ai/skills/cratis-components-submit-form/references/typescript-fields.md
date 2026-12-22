<!-- cratis-ai-managed: skills/cratis-components-submit-form/references/typescript-fields.md -->
# Bind command inputs in TypeScript

- [`typescript-fields-custom.md`](typescript-fields-custom.md) — read when binding nested data, writing a custom field or generating a form.


Import every field from `@cratis/components/CommandForm` and pass the command type as the generic. Each example sits inside a container whose command declares the property; command names, properties and option arrays are illustrative and belong to the application. A field's `title` labels it; `label` on a checkbox, switch or radio button is the inline text.

## Field examples

Never set the no-effect options `ptOptions`, `unstyled`, `resizable`, `dialogPtOptions`, `dialogUnstyled`, or `MultiSelectField`'s `display` and `maxSelectedLabels`.

```tsx
<InputTextField<UpdateSite> value={site => site.name} title="Name" placeholder="Site name" />
<InputTextField<UpdateSite> value={site => site.contactEmail} title="Email" type="email" />
<TextAreaField<UpdateSite> value={site => site.description} title="Description" rows={3} />
<PasswordField<SetPassword> value={c => c.password} title="Password" />
<NumberField<UpdateStock> value={stock => stock.quantity} title="Quantity" min={1} />
<NumberInputField<UpdateStock> value={stock => stock.weight} title="Weight" step={0.01}
    minimumFractionDigits={2} maximumFractionDigits={2} suffix="kg" />
<SliderField<UpdateSite> value={site => site.volume} title="Volume" step={5} />
<RatingField<SubmitReview> value={review => review.rating} title="Rating" />
<CheckboxField<UpdateSite> value={site => site.isPublic} label="Public" />
<ToggleSwitchField<UpdateSite> value={site => site.notificationsEnabled} label="Notifications" />
<DropdownField<UpdateSite> value={site => site.region} title="Region"
    options={regions} optionValue="code" optionLabel="name" />
<MultiSelectField<UpdateSite> value={site => site.tagIds} title="Tags" options={tags} optionValue="id" />
<RadioGroupField<UpdateSite> value={site => site.size} title="Size"
    options={sizes} optionValue="id" optionLabel="label" layout="horizontal" />
<RadioButtonField<UpdateSite> value={site => site.size} name="size" buttonValue="small" label="Small" />
<CalendarField<ScheduleVisit> value={visit => visit.startsAt} title="Starts" showTime />
<ChipsField<UpdateSite> value={site => site.keywords} title="Keywords" addOnBlur />
<ColorPickerField<UpdateSite> value={site => site.brandColor} title="Brand color" />
<GuidField<AssignDevice> value={device => device.deviceId} title="Device identifier" />
```

- `DropdownField` and `RadioGroupField` require `optionValue` and `optionLabel`; `MultiSelectField` falls back to `value` and `label` properties on the options.
- `RadioButtonField`s that share a property need the same `name` and a distinct `buttonValue` each; prefer `RadioGroupField`.
- `ColorPickerField` stores hex without `#`.
- `NumberField` and `NumberInputField` turn an empty input into `0`; seed `undefined`-sensitive numbers deliberately.
- `GuidField` keeps the typed text as a draft until it parses; `formatErrorMessage` and `requiredErrorMessage` localize its messages, and changing `resetKey` discards the draft.
- Override derived requiredness with `required`, and supply a field-level seed with `currentValue`.

## Field options

Every field takes the binding props: `value` (required accessor of one top-level command property), `title`, `description`, `icon`, `required`, `id`, `currentValue`, `fieldName`, and, when the form populates from a query, `noInitialValue`, `initialValue` and `populationKey`. `className` and `pt` (attributes for the named inner parts) style it. Required keys are marked; everything else is optional.

- `InputTextField`: `type` (`text`, `email`, `password`, `color`, `date`, `datetime-local`, `time`, `url`, `tel`, `search`), `placeholder`.
- `TextAreaField`: `rows`, `cols`, `placeholder`.
- `PasswordField`: `placeholder`; `showLabel` and `hideLabel` name the visibility toggle.
- `NumberField`: `min`, `max`, `step`, `placeholder`.
- `NumberInputField`: locale-formatted number with `formatLocale` (or legacy `locale`), `useGrouping`, `minimumFractionDigits`, `maximumFractionDigits`, `min`, `max`, `step`, `prefix`, `suffix`, `showSteppers`, `placeholder`, `readOnly`, `disabled`, `name`; `aria-labelledby` names it by an existing visible element instead of `title`.
- `SliderField`: `min`, `max`, `step`.
- `RatingField`: `stars`, `name` (generated when omitted), `starAriaLabel(starValue)`.
- `CheckboxField`, `ToggleSwitchField`: `label` (inline text, also the accessible name).
- `DropdownField`: **required** `options`, `optionValue`, `optionLabel`; `placeholder`. Holds a string or number.
- `MultiSelectField`: **required** `options`; `optionValue` and `optionLabel` default to the options' `value` and `label`; `filter`, `showClear`, `placeholder`. Holds an array.
- `RadioGroupField`: **required** `options`, `optionValue`, `optionLabel`; `layout` (`horizontal` or `vertical`), `name`.
- `RadioButtonField`: **required** `name` and `buttonValue`; `label`.
- `CalendarField`: holds `Date | null`; it starts as `null` and clearing it writes `null`, so make the command property nullable or require it. `showTime`, `hourFormat` (`'12'` or `'24'`), `minDate`, `maxDate`, `dateFormat`, `placeholder`, `showIcon`, `openCalendarLabel`, `isNonModal` (outside controls stay usable while open).
- `ChipsField`: holds `string[]`; `max`, `separator` (splits typed text into chips), `addOnBlur`, `allowDuplicate`, `removeAriaLabel` (a string or `(item, index) => string`), `placeholder`.
- `ColorPickerField`: `defaultColor` (hex without `#`, shown while empty), `inline`.
- `GuidField`: `placeholder`, `formatErrorMessage`, `requiredErrorMessage`, `resetKey`.

`CalendarField`, `ChipsField`, `DropdownField`, `MultiSelectField`, `GuidField` and `NumberInputField` also take `aria-label` and `aria-describedby`; on the other fields put them on the input part through `pt`.

In a form populated from a query, a field can compute its value from the query result and recompute it when a captured input such as the locale changes:

```tsx
<InputTextField<UpdateContact>
    value={c => c.displayName}
    initialValue={(contact: Contact) => formatDisplayName(contact, locale)}
    populationKey={locale}
    title="Display name"
/>
```

A change of `populationKey` recomputes the field from the current result with the latest committed callback; a new inline callback with the same key does not. `Contact`, `UpdateContact`, `formatDisplayName` and `locale` stand for the application's own query result, command, formatter and captured input.
