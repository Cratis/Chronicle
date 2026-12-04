---
name: cratis-components-display-list
description: Use when displaying generated query results in a DataPage table with columns, selection or row actions. Not for custom query markup (use cratis-arc-react-bind-slice).
compatibility: Requires @cratis/components and @cratis/arc.react.
---
<!-- cratis-ai-managed: skills/cratis-components-display-list/SKILL.md -->

# List authors and open the selected row

Present the state view using rows returned by the query, not values from the last submitted command. Start with `DataPage`, `query`, `dataKey` and a `DataPage.Columns` declaration. Add a selection action only when users need it.

Import the generated `Author` and `AllAuthors` proxies using the paths in the app. Render the page under `Arc` and `CratisComponentsProvider`, in a container with a definite height. Pass the query constructor and a stable `dataKey`. Each column's `field` names a property of `Author`.

```tsx
import { Column, DataPage } from '@cratis/components/DataPage';
import { AllAuthors } from '../../../generated/Features/Authors/Listing/Author';

export const Authors = () => (
    <DataPage query={AllAuthors} title="Authors" dataKey="id" emptyMessage="No authors">
        <DataPage.Columns><Column field="name" header="Name" sortable /></DataPage.Columns>
    </DataPage>
);
```

`emptyMessage` describes a successful query with no rows. Use `loadingMessage`, `unauthorizedMessage` and `failureMessage` to customize the other states; don't convert a failed query to an empty array.

Set `globalFilterFields={['name']}` to show the search box. Choose this when search, filters or sorting must cover the entire collection rather than the loaded page: use [server query configuration](references/server-query.md).

## Choose this when inspection belongs beside the table

Pass `detailsComponent={AuthorDetails}`. Import `type { IDetailsComponentProps }` from `@cratis/components/DataPage` and define `const AuthorDetails = ({ item }: IDetailsComponentProps<Author>) => <h2>{item.name}</h2>;`. Here `Author` is the generated row type. Use `item.id` if the panel loads related records.

## Choose this when opening a separate screen by selection

Add the following inside `DataPage`. `onOpen` is the host's navigation callback and takes `Author['id']`; import the generated `Author` type. Keep global actions such as Add independent of selection.

```tsx
<DataPage.MenuItems>
    <DataPage.MenuItem<Author> label="Open" disableOnUnselected command={selection => {
        if (selection.selectionMode === 'single' && selection.selectedItem) onOpen(selection.selectedItem.id);
    }} />
</DataPage.MenuItems>
```

Select two rows with the same name in turn. The action should follow the selected ID.

## Avoid

- Don't call `AllAuthors.use()` separately; `DataPage` already subscribes.
- Don't identify an author by name or row position. Names can repeat and sorting changes positions.

## When it goes off the usual path

- **A row action runs asynchronously:** handle failure in the caller and prevent repeated submission while it is pending. Don't rely on the menu to await it.

## Related skills

- For custom markup around a query hook, see `cratis-arc-react-bind-slice` (in `cratis/arc/react`).
- [Explore data](../cratis-components-explore-data/SKILL.md) when readers need to group records by category or browse dated versions of one record.
- [Confirm a row action](../cratis-components-coordinate-feedback/SKILL.md)

For paging controls, controlled selection or custom filter matching, read [the table configuration reference](references/server-query.md).
