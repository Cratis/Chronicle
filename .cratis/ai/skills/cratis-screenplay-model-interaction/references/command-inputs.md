<!-- cratis-ai-managed: skills/cratis-screenplay-model-interaction/references/command-inputs.md -->
# Command inputs and pickers

## Where an input comes from

For each input, the first source that applies wins:

1. An explicit `with` or `parameter` binding.
2. The toolbar button or action item's `choose` line.
3. A compatible same-named item field (case-sensitive), for a non-generated input.
4. One item key of the same nominal concept, for a required, non-generated, non-collection identifier. A matching primitive or similar name is not identity.
5. The command form field, including its own `choose`, or the renderer's input.

Stage does not apply source 3: the command is refused with `<input> is required`, although the row carries the field. Write `with <input> from item.<field>` for every required input the form does not ask for.

A row binding that differs from case-insensitive name matching warns (`PLAY0819`); state the subject and the binding. A toolbar choice wins over the row's nominal-key fill with no warning: the input is chosen, not filled from the selected row. Without a host choice the form's picker still applies if no earlier source supplies the input.

## Form field pickers

Write `choose from query <Query> show <field>` under a form field to supply a picker for every invoker that uses that field. The query must return a list whose rows carry the shown field (`PLAY0913`); an undeclared query is `PLAY0196`.

The compiler infers the picker when the input's concept is the key of a read model that exactly one list query returns. It shows `name` or `title`, or the first non-key field if neither is present. Write the line when two list queries return the read model or when a different field should be shown.

## Toolbar pickers

Give just one invoker a picker: write the line under a button that opens a slice's command or under a toolbar action item.

```play excerpt
toolbar invoiceActions
  item remind action SendReminder for screen
    label "Send reminder"
    choose invoiceId from query ListInvoices show invoiceNumber
  button cancelInvoice title "Cancel invoice" slice CancelInvoice emphasis quiet
    choose invoiceId from query ListInvoices show invoiceNumber
```

- Write at most one line per non-generated input, because each line supplies that input and generated values are not entered by the user.
- Include `show` to name the row field the user sees. The picker stores the row's one key of the input's declared concept, never the shown text, so the value matches the input type. Use an input type `X[]` when the user can pick several keys, not one.
- Use a list query with no parameter the caller must supply, since the picker has no argument bindings. See `cratis-screenplay-declare-slice`, Queries that feed a picker.
- A `runs` button issues the command without collecting inputs, and navigation and dialog items do not invoke a command. None takes `choose`. A plain screen `action <Command>` has no toolbar picker: use a form field or a toolbar action item instead.
- The compiler never infers a toolbar picker; write the line whenever this invoker should offer a choice. The line supplies an input without changing where the command opens or entering the executable model.

## Diagnostics

| Code | Meaning | Fix |
| --- | --- | --- |
| `PLAY0760` | A button's `choose` is malformed, repeats an input or sits on a `runs` button. | Correct the line, remove the duplicate, or remove `runs` so the button opens the command. |
| `PLAY0103` | A toolbar item's `choose` is malformed, repeats an input or sits on a non-action item. | Correct the line, remove the duplicate or put the picker on an action item. |
| `PLAY1228` | A toolbar picker names an unknown or generated input. | Use one of the inputs listed in the diagnostic. |
| `PLAY1229` | An action item binds and chooses the same input. | Remove `parameter` to keep the picker or remove `choose` to keep the binding. |
| `PLAY0196` | An undeclared query is an error for `choose`, not just a warning as with screen `data`. | Name a declared list query. |
| `PLAY0913` | Malformed form-field `choose`, single-result query or missing show field. For a toolbar picker, also no unique key of the input's concept or a required caller-supplied parameter. | Correct the line or use a compatible list query and show field. |

Compile with the Screenplay CLI and expect `0 error(s)`: an editor's quick check does not verify query compatibility. Compilation isn't a rendering test; try the picker in the intended renderer.

## Guarded actions

A guarded action (`action "<label>"` with `when <cond> execute <Command>`) runs its command at once and opens no form. Use it when `with` can supply every required input from the item or screen. When a person must enter something, such as a note or an assignee, navigate to the screen that collects it and put the guarded action there. Otherwise every click is refused because required inputs are missing.
