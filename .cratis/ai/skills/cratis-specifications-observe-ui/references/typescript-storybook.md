<!-- cratis-ai-managed: skills/cratis-specifications-observe-ui/references/typescript-storybook.md -->
# Storybook interactions for React

## Contents

- Preview
- Docs, Controls and story kit
- Story with a play function
- Refused confirm
- Story test run
- Browser-mode spec

## Preview

Reuse the application's CSS entry file and metadata polyfill in `.storybook/preview.tsx`, not in each story. Keep Components CSS imports in order in the local CSS: `@cratis/components/tokens`, `@cratis/components/styles`, then `@cratis/components/theme` if the application uses its baseline appearance. If the app uses per-area styles, reuse those instead of adding the full stylesheet.

```tsx
import 'reflect-metadata';
import '../src/index.css';
import type { Preview } from '@storybook/react-vite';
import { CratisComponentsProvider } from '@cratis/components';

const preview: Preview = {
    decorators: [Story => <CratisComponentsProvider><Story /></CratisComponentsProvider>],
    parameters: { a11y: { test: 'error' } },
};

export default preview;
```

Match the application's `value` (locale, messages, router), renderer `library` and any vendor provider it needs; add `toaster` once if stories raise notifications. Use the app's memory-router decorator for links or navigation. Mirror `DialogComponents` registrations from `@cratis/arc.react/dialogs` when the story opens registered dialogs. If `overlayEnvironment` changes the portal destination, scope overlay queries there instead of to the body.

- **Default:** render the reusable view with fixed props, local state and callback spies, not the connected page. Don't mount `<Arc>` just because the app does. If a view only consumes `useIdentity`, provide `IdentityProviderContext` from `@cratis/arc.react/identity` with a fixed `identity`, `isLoading: false`, and `clearIdentity` instead of mounting its fetching provider. Supply a stable fixture identity with `id`, `name`, `roles`, `details`, `isSet`, `isInRole` and a local `refresh` that resolves to the fixture.
- **When the real Arc context is part of the composition:** start the project's browser interception before rendering in both Storybook and the story test runner. Stub `GET /.cratis/me` under the configured API base path with a fixed `id`, `name`, `roles` and `details` JSON response for signed-in state or a 401 for signed-out state. Use named fixtures for each query, validation and execute request the composition uses. For observable queries prefer giving the view fixed rows and controlled updates; if keeping the subscription itself, intercept the selected SSE or WebSocket transport as well, with deterministic initial data and updates. HTTP fixtures alone are not sufficient for WebSockets.
- **Command forms:** keep the generated client validator. Eager server validation is off by default; if the scenario doesn't observe it, keep it off (including any inherited `autoServerValidate` setting). If observing before-submit validation, keep that setting and stub the validation request or override the proxy's `validate()` to resolve to a fixed result. Stub execution separately. An `execute()` override does not stub `validate()` or any identity or query work.
- **Isolation check:** reject unexpected backend requests instead of forwarding them. Clean up story-local fixtures after each story and don't share mutable fake query state across stories. Keep the backend stopped when checking the preview and the story run.

Keep bundler CSS types enabled (usually `vite/client` for Vite). If direct side-effect imports of the Components stylesheet subpaths fail typechecking, prefer the local CSS entry above; if retaining direct imports, declare those exact subpaths in a project-included `.d.ts`. Typecheck the workspace's stories and `.storybook` files with a project that includes them: `tsc --noEmit -p <story-tsconfig>` if the normal frontend typecheck excludes them. Use the app's JSX, module resolution and path mappings.

## Docs, Controls and story kit

Add `@storybook/addon-docs` when publishing a reusable component's Docs page. Set `component` in typed meta and add `tags: ['autodocs']`; document the component's public contract on its props. Controls edit the selected story's `args`; specify `argTypes` only for public inputs that need a different control or clearer description. Keep the default controllable and add one named variant per meaningful state rather than copying a matrix of props. Drive behavior with `play`, not with prose instructions to click around. Reserve `tags: ['!test']` for documentation-only stories.

For showcase stories, import `StoryContainer`, `StorySection`, `StoryGrid`, `StoryDivider` and `StoryBadge` from `@cratis/arc.react/stories`. Import `@cratis/arc.react/stories/styles.css` once in the preview when using the kit; the components don't load it. The palette defaults to dark and uses `data-theme="light"` on an ancestor for a light preview. Wrap the showcase in `StoryContainer` (`size` accepts `sm`, `md`, `lg`, `full`; `asCard` adds card styling). Group examples in `StorySection`, display comparable variants in `StoryGrid`, and separate groups with `StoryDivider`. Use `StoryBadge` with a `variant` of `success`, `warning`, `error` or `info` to label an example, not to replace a production control.

## Story with a play function

Put the story beside the trigger component. This checks key activation after explicit focus, not how Tab gets there. Use the Native keyboard checks section for traversal and repeat.

```tsx
import type { Meta, StoryObj } from '@storybook/react-vite';
import { expect, waitFor, within } from 'storybook/test';
import { AddDepotButton } from './AddDepotButton';

const meta = { component: AddDepotButton } satisfies Meta<typeof AddDepotButton>;
export default meta;

export const OpensAndEditsName: StoryObj<typeof meta> = {
    play: async ({ canvas, canvasElement, userEvent }) => {
        const trigger = canvas.getByRole('button', { name: 'Add depot' });
        trigger.focus();
        await userEvent.keyboard('{Enter}');

        const body = within(canvasElement.ownerDocument.body);
        const dialog = await body.findByRole('dialog', { name: 'Add depot' });
        await waitFor(() => expect(dialog.contains(dialog.ownerDocument.activeElement)).toBe(true));

        const name = within(dialog).getByRole('textbox', { name: 'Name' });
        await userEvent.type(name, 'North depot');
        await expect(name).toHaveValue('North depot');

        await userEvent.keyboard('{Escape}');
        await waitFor(() => expect(dialog).not.toBeInTheDocument());
        await waitFor(() => expect(trigger).toHaveFocus());
    },
};
```

If Enter appears to do nothing, check the trigger's accessible name and query the actual portal root before changing the component. Use `fn()` from `storybook/test` in `args` for callbacks you assert with `toHaveBeenCalledOnce` or `toHaveBeenCalledWith`. Check status, field errors and callback effects rather than vendor DOM structure.

## Refused confirm

Use this off the default path, when a validation refusal has browser-visible behavior to prove. Render the command dialog with a fixture proxy. This example assumes an unprotected generated command, no response payload and no populated query fields. Keep eager server validation disabled for this fixture; with real Arc mounted, isolate identity as in Preview. If you can't inject the fixture, check the refusal in the live harness instead.

```tsx
import type { Meta, StoryObj } from '@storybook/react-vite';
import { expect, waitFor, within } from 'storybook/test';
import { CommandResult } from '@cratis/arc/commands';
import { ValidationResult, ValidationResultSeverity } from '@cratis/arc/validation';
import { CommandDialog } from '@cratis/components/CommandDialog';
import { InputTextField } from '@cratis/components/CommandForm';
import { AddDepot } from './AddDepot';

class RefusedAddDepot extends AddDepot {
    override async execute() {
        return CommandResult.validationFailed([
            new ValidationResult(ValidationResultSeverity.Error, 'This name is already in use.', ['name'], null),
        ]);
    }
}

const RefusalDialog = () => (
    <CommandDialog<AddDepot> command={RefusedAddDepot} title='Add depot' okLabel='Add'>
        <InputTextField<AddDepot> value={c => c.name} title='Name' />
    </CommandDialog>
);
const meta = { component: RefusalDialog } satisfies Meta<typeof RefusalDialog>;
export default meta;

export const AnnouncesRefusal: StoryObj<typeof meta> = {
    play: async ({ canvasElement, userEvent }) => {
        const dialog = await within(canvasElement.ownerDocument.body).findByRole('dialog', { name: 'Add depot' });
        const fields = within(dialog);
        const name = fields.getByRole('textbox', { name: 'Name' });
        await userEvent.type(name, 'North depot');
        const add = fields.getByRole('button', { name: 'Add', exact: true });
        await waitFor(() => expect(add).toBeEnabled());
        await userEvent.click(add);

        await waitFor(() => expect(name).toHaveFocus());
        await expect(name).toHaveAttribute('aria-invalid', 'true');
        await waitFor(() => expect(fields.getByRole('status')).not.toBeEmptyDOMElement());
    },
};
```

Match the fixture's result type to the real command if it has a typed response. If confirm stays disabled, check client validation, pending query population, and required properties; supply valid fixture inputs (including `initialValues` for values not edited in the story). The story proves refusal feedback, not the server rule that leads to it.

## Story test run

Use the project's existing story test command. For a React/Vite Storybook without a runner, add the dev dependencies `@storybook/addon-vitest`, `vitest`, `@vitest/browser-playwright` and `playwright`; add `@storybook/addon-a11y` if running axe checks. Register the Storybook addons in `.storybook/main.ts`. On local machines run `yarn playwright install chromium` after installing dependencies; on Linux CI runners use `yarn playwright install --with-deps chromium` if system dependencies aren't preinstalled. Use the project's package manager's equivalent if it doesn't use Yarn.

Add `vitest.storybook.config.ts` beside `.storybook`:

```ts
import { storybookTest } from '@storybook/addon-vitest/vitest-plugin';
import { playwright } from '@vitest/browser-playwright';
import { defineConfig } from 'vitest/config';

export default defineConfig({
    plugins: [storybookTest()],
    test: {
        name: 'storybook',
        browser: {
            enabled: true,
            headless: true,
            provider: playwright(),
            instances: [{ browser: 'chromium' }],
        },
    },
});
```

Run `vitest run --config vitest.storybook.config.ts` through a package script from that directory, locally and in CI. Check that the expected story ran and that the command exited zero. Use `configDir` for nonstandard Storybook config; `storybookScript` starts Storybook in watch mode and `storybookUrl` controls the hyperlinks printed on failures. `tags.include`, `tags.exclude` and `tags.skip` select tests. Set `disableAddonDocs` to `false` only when the test needs to render MDX. `initialGlobals` fixes toolbar globals such as theme for the run. A successful build does not replace these tests or the story typecheck.

## Browser-mode spec

If the composition does not belong in Storybook and the project already runs Vitest browser mode, mount it with its providers and fixtures, then unmount it during cleanup. Use `page` and `userEvent` from `vitest/browser`, and use Vitest's retrying `expect.element` for locator assertions. Use its Playwright-backed input for native keys; see Native keyboard checks in your language reference for the equivalent Playwright sequence. Point the test at the fixture, not a real backend, unless it intentionally checks live delivery.
