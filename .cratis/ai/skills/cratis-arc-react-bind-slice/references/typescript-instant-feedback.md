<!-- cratis-ai-managed: skills/cratis-arc-react-bind-slice/references/typescript-instant-feedback.md -->
# Showing a change before the read model has it (edge case)

## Contents

- When this applies
- Created items
- Removed items
- Rules
- Avoid

The default is to show nothing extra: the command succeeds, the read model catches up and the observable query pushes the change (see `cratis-platform-deliver-slice`, `references/eventual-consistency.md`). This reference is the exception to "never insert the new row by hand", for the few gestures where that wait is visible. `AllNotes` (observable query), `AddNote` (command), `Note` and their properties are illustrative.

## When this applies

Only when a gesture must show its result in the same frame: dropping a dragged item, pasting, drawing or moving things on a canvas. A dialog that creates a record does not qualify: it closes on success and the list updates on its own.

## Created items

Keep the items the user just created in a separate local list, and render the query's items plus the local ones the query does not contain yet.

```tsx
const [notes] = AllNotes.use();
const [justAdded, setJustAdded] = useState<Note[]>([]);

const shown = useMemo(() => {
    const known = new Set(notes.data.map(note => note.id.toString()));
    return [...notes.data, ...justAdded.filter(note => !known.has(note.id.toString()))];
}, [notes.data, justAdded]);

useEffect(() => {
    const known = new Set(notes.data.map(note => note.id.toString()));
    setJustAdded(previous => previous.some(note => known.has(note.id.toString()))
        ? previous.filter(note => !known.has(note.id.toString()))
        : previous);
}, [notes.data]);

const forget = (id: Guid) =>
    setJustAdded(previous => previous.filter(note => note.id.toString() !== id.toString()));

const add = async (text: string) => {
    const id = Guid.create();
    setJustAdded(previous => [...previous, { id, text }]);

    const command = new AddNote();          // one instance per gesture: gestures can overlap
    command.id = id;
    command.text = text;
    try {
        const result = await command.execute();
        if (!result.isSuccess) forget(id);  // and tell the user why
    } catch {
        forget(id);                         // outcome unknown: the query shows the note if it was accepted
    }
};
```

- The command carries an identity made on the client (`Guid.create()` from `@cratis/fundamentals`), so the local item and the query's item can be matched.
- A local item leaves the list when the query contains it, and when the command is refused or fails. Classify the refusal as for any command (see [Commands](typescript-commands.md)).
- The command is constructed per gesture so that two quick gestures never share one instance's values; see Outside React in the same reference for what a constructed command does not get.

## Removed items

Keep the identities the user just removed and filter them from what is shown. Only filter: the item stays in the query's result, so forgetting its identity brings it back.

- **Command refused or failed:** forget the identity, so the item comes back, and tell the user why. This holds for an item from the query and for one still in the local created list.
- **Command accepted:** keep filtering. A result that lacks the item is not proof that the removal was processed: the query can be loading, filtered, or on another page. Forget the identity only when the item was present in a ready, successful result of that query and is absent from a later one that would contain it (same arguments, not paged past it). When the screen cannot tell, keep the identity; it is dropped with the component.
- **Item still only in the local created list:** leave it in that list and filter it by identity like any other item; apply the filter to the local items as well as the query's. Deleting the local entry instead would leave nothing to show again when the removal is refused. Keep the identity filtered after the removal is accepted: the create can reach the read model after the user removed the item, and without the filter the item would reappear until the removal is processed too.

## Rules

- The query stays the source of truth. The local lists only bridge the gap. Nothing guarantees they empty: a read model can stay behind indefinitely, so a local entry may live until the component unmounts. Never show a local created item as confirmed; mark it as pending when the difference matters.
- Never modify the query result or its array; build the shown list from it.
- Match by identity, compared as a string or other primitive.
- Do not guess the time the read model needs: there is no upper bound. Remove a local entry on evidence (the query has the created item, the item was seen and is now gone, or the command failed), never on a timer.

## Avoid

- Using this for ordinary create dialogs, lists or forms.
- Replacing the query data with local state.
- Local entries with no rule that removes them.
- Treating an item's absence from one result as proof that it was removed.
- Showing server-computed values (totals, generated numbers, status) in the local item: show only what the user entered.
