<!-- cratis-ai-managed: skills/cratis-screenplay-model-interaction/references/fixed-filters.md -->
# Fixed filter values

## Contents

- Rules
- Example

## Rules

- `filter <argument> = <literal>` under `data … via query`: the screen passes a fixed value for one caller-supplied filter of that query, so a list such as overdue invoices reuses the query without a second one.

The literal is typed, non-null and matches the filter's type; the caller owns the argument.

Refused:

a `by` key, a `from`-sourced filter or an undeclared filter `PLAY1196`; a null, mistyped or non-literal value `PLAY1197`; a second assignment of one argument, including `search sets` for the same argument on the screen `PLAY1198`.

It is not a control, toggle or inline `where`, and consumers must apply it rather than fetch the unfiltered list.

## Example

```play excerpt
screen OverdueInvoices
  title "Overdue invoices"
  data InvoiceRow[] via query ListInvoices
    filter status = "overdue"
```
