<!-- cratis-ai-managed: skills/cratis-screenplay-model-interaction/references/table-search.md -->
# Table search

## Contents

- Wiring
- Rules

## Wiring

`search sets <Query>.<filter> [label "…"]` inside a `table` wires its search box to a text `matching` filter of the query supplying the rows (at most one). Declare the filter in the slice (`cratis-screenplay-declare-slice`, Text search filters):

```play excerpt
query SearchBooks => Book[]
  filter search String optional matching title contains search or author starts with search

screen Books
  data Book[] via query SearchBooks
  table Book
    search sets SearchBooks.search label "Search books"
    column title
    column author
```

## Rules

`title` and `author` are scalar `String` or String-concept properties of `Book`. The filter must be a text `matching` filter, never an equality filter (`PLAY1178`). Matching is case-insensitive; an omitted argument or `""` does not narrow and `null` is refused. The server does not trim. A Components renderer trims the search box in `toArguments`, sends the authored argument name (`search`) and filters before paging. `screenplay-ui/1` carries it as the list's `search` member. Do not model it with `where`, `argument`, a case modifier or Screenplay JSON.
