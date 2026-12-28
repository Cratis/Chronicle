<!-- cratis-ai-managed: skills/cratis-screenplay-model-interaction/references/components.md -->
# Component directives

## Contents

- Package component children
- Boards

## Package component children

`component <Package.Component> <name>` takes these children:

- `id "<stable>"`
- `context from <binding>`
- `property <p> from <binding> [mode oneWay|twoWay] [null propagate|clear|preserve] [expected <Type>]`
- `property <p> = <scalar>`
- `property <p>` with a structured block
- `property <p> none|empty`
- `icon`
- `presentation <key> "<v>"`
- `exposes <name> from <binding>`
- `slot <name>`

## Boards

A Kanban board is the package component `Cratis.Blueprint.Default.kanbanBoard`. `columns` lists the columns, `cards` names the query, `cardId` names the row's key property and `cardColumn` the property that holds a column `id`:

```play excerpt
screen DealBoard
  data Deal[] via query AllDeals

  component Cratis.Blueprint.Default.kanbanBoard deals
    property columns
      item
        id    = "open"
        label = "Open"
      item
        id    = "won"
        label = "Won"
    property cards from query AllDeals
    property cardId = "id"
    property cardColumn = "stage"
    on change
      when item.stage == "won"
        execute WinDeal
          with id from item.id
      otherwise
        notify warning "A won deal cannot be reopened"
```

Moving a card raises `on change`. `item` is the moved row with the new column already set, `value` is the new column and `previous` the old one. Branch when the columns have separate commands, or pass `with stage from value` when one command serves every column. The command still decides: after a refusal the board shows the stored data again.
