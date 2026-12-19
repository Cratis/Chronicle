<!-- cratis-ai-managed: skills/cratis-arc-react-bind-slice/references/typescript-structure.md -->
# Where frontend files go in an Arc React application

## Contents

- Placement
- Screen names
- Export the screen
- Composition page
- Add a feature
- Slice without a screen
- Growing a screen
- Avoid

This is the structure guide for a frontend that lives beside the backend slices it serves, as in an application created from the Cratis template: one project holds the backend files and the React files of a slice in the same folder, and the proxy generator writes each slice's proxies into that folder. Feature, slice and file names below are illustrative.

## Placement

| Where | What goes there |
| --- | --- |
| Slice folder | The slice's generated proxies, its screen, the screen's styles and helpers, and their specs. |
| Feature folder | The feature's composition page, named after the feature; a screen that spans several of the feature's slices; the feature's `index.ts`. |
| Project root | `App.tsx` (providers below the entry module, and the routes) and the start page. |
| `.frontend/` | The entry module, the HTML page, global CSS, and the Vite and TypeScript configuration. Nothing else. |
| `Layout/` | The shell around the pages: top bar, menu, layout components. |
| `Components/<Group>/` | Components used by more than one feature. |

- A file belongs to the smallest scope that uses it: slice first, then feature, then `Components/`.
- No folder is named for a technical layer (`pages`, `hooks`, `services`, `models`, `api`).
- The feature folder sits wherever the backend puts it; when the backend groups features into modules, the frontend follows the same path.
- **Smallest applications:** a feature may start with its files directly in the feature folder. Create slice folders when the feature gets its second behaviour.

```text
Fleet/
  Vehicles/                  feature
    Vehicles.tsx             composition page
    index.ts                 exports the page
    Listing/                 state-view slice
      Listing.ts             generated proxies
      ListingPage.tsx        screen
      index.ts
    Registration/            state-change slice
      Registration.ts        generated proxies
      RegisterDialog.tsx     screen
      index.ts
```

## Screen names

- A screen that shows data: `<Slice>Page.tsx`, such as `ListingPage.tsx`.
- A screen that performs an action: `<Verb>Dialog.tsx` or the verb phrase, such as `RegisterDialog.tsx` or `AddVehicle.tsx`.
- Never give a screen the base name of a generated file in the same folder. `Listing.tsx` beside a generated `Listing.ts` makes `./Listing` ambiguous.

The component has the same name as its file and is a named export.

## Export the screen

Add the screen to the slice's `index.ts`:

```ts
export * from './ListingPage';
```

- The generator maintains the same `index.ts`: it adds an export for each proxy file and keeps your export lines for as long as the file they name exists. It never adds an export for a hand-written file; that line is yours to write. Keep the file to `export * from '...'` lines.
- Import a slice by its folder (`from './Listing'`), not by a file inside it.

## Composition page

One per feature. It is the only place that knows which slices make up the screen the user sees:

```tsx
import { useDialog } from '@cratis/arc.react/dialogs';
import { ListingPage } from './Listing';
import { RegisterDialog } from './Registration';

export const Vehicles = () => {
    const [RegistrationDialog, showRegistrationDialog] = useDialog(RegisterDialog);

    return (
        <>
            <ListingPage onRegister={() => { void showRegistrationDialog(); }} />
            <RegistrationDialog />
        </>
    );
};
```

- It imports each slice's screen from the slice folder, calls `useDialog` once per dialog and renders each returned dialog component once.
- A slice screen never imports another slice's screen. It takes what it needs from outside as callback props (`onRegister`), and the composition page connects them. Importing the command proxy of a slice that has no screen is allowed (see Slice without a screen).
- A screen binds the proxies of its own slice. For the screens themselves, see `cratis-components-display-list` (lists) and `cratis-components-submit-form` (forms and command dialogs).

## Add a feature

1. Create the feature folder with its slices; each slice gets its screen and the export line.
2. Add the composition page and a feature `index.ts` with `export * from './Vehicles';`.
3. Add one route in `App.tsx`: `<Route path="/vehicles" element={<Vehicles />} />`.
4. Add one menu entry. See [Routes, layout and menu](typescript-navigation.md).

## Slice without a screen

A slice whose command is issued from another screen, and an automation or translation slice, keeps only its proxies and `index.ts`. The screen that issues the command imports the proxy from the slice folder.

## Growing a screen

Take the first step that is enough:

1. **A decision the screen makes** (which rows to show, which notice applies, whether an action is enabled): move it into a plain function in its own module beside the screen and specify the function. This is the default.
2. **Behaviour that needs the component lifecycle** (effects, subscriptions, state shared by two screens of the slice): a `use<Thing>.ts` hook module beside the screen.
3. **Behaviour that needs injected collaborators, or that is specified without rendering:** a view model; see `cratis-arc-react-separate-view-model` (where installed).

For the specs, see `cratis-specifications-test-typescript-behavior` (where installed).

## Avoid

- A top-level `pages/`, `components/` or `hooks/` tree that mirrors the features.
- A slice screen that opens another slice's dialog itself.
- Importing from a file inside another slice's folder.
- Moving or editing a generated proxy to make an import shorter.
