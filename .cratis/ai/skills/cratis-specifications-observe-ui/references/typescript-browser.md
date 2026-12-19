<!-- cratis-ai-managed: skills/cratis-specifications-observe-ui/references/typescript-browser.md -->
# Browser checks for a React frontend

## Native keyboard checks

Use the existing Playwright harness against the isolated preview, or the project's equivalent browser runner. Keep the story's data fixtures. Focus a stable element immediately before the trigger, send `await page.keyboard.press('Tab')`, and wait for `expect(trigger).toHaveFocus()` before sending Enter. Use `page.keyboard` for the keys whose destination you're testing; a locator's `press()` focuses its target and skips the path to it.

For modal focus containment, wait for the dialog and its expected opening focus. Use a fixture with at least two tabbable dialog controls. For each boundary, start from the app's actual last or first tabbable control (focusing it here is setup, not evidence of traversal) and check native wraparound:

```ts
await last.focus();
await page.keyboard.press('Tab');
await expect(first).toHaveFocus();
await page.keyboard.press('Shift+Tab');
await expect(last).toHaveFocus();
await page.keyboard.press('Escape');
await expect(dialog).toHaveCount(0);
await expect(trigger).toHaveFocus();
```

Assert Escape closes only when that dialog permits it and isn't busy. Find overlays on the owning page, or in the preview frame if using the Storybook manager. A direct preview URL avoids traversing the manager chrome.

For a held-Enter regression, use an isolated fixture with a predefined primary button that is enabled and would execute if repeat were not suppressed. To reproduce a held opener key, focus the trigger and send `await page.keyboard.down('Enter')` to open the dialog. While Enter is still down, wait for focus on the enabled confirm in a fixture configured to focus it, then call `await page.keyboard.down('Enter')` again. The second keydown has `repeat: true`; two `press('Enter')` calls don't. Release with `await page.keyboard.up('Enter')` in `finally` and assert the fixture recorded no submission. Then send one fresh Enter and assert one submission, so a disabled or miswired confirm can't falsely pass. For a destructive action configured to focus Cancel or the title, assert that actual focus target instead; don't change the setting just to run the repeat test. Custom footer buttons need their own coverage if repeat protection matters.

## Live submission

Use the project's authenticated browser harness against the running application in a disposable namespace. Start on the page that lists the rows. Generate a unique value per run so a prior row cannot satisfy the check. This Playwright Test helper checks keyboard activation and waits for the observable UI effect on the same page:

```ts
import { expect, type Page } from '@playwright/test';

export async function verifyKeyboardRegistration(page: Page, name: string) {
    await page.getByRole('button', { name: 'Add depot' }).press('Enter');
    const dialog = page.getByRole('dialog', { name: 'Add depot' });
    await dialog.getByRole('textbox', { name: 'Name' }).fill(name);
    const confirm = dialog.getByRole('button', { name: 'Add', exact: true });
    await expect(confirm).toBeEnabled();
    await confirm.press('Enter');
    await expect(page.getByRole('row').filter({
        has: page.getByRole('cell', { name, exact: true }),
    })).toBeVisible();
}
```

`locator.press()` does not wait for enabled state. Keep the enabled assertion so a delayed validity update cannot swallow the key. Adapt the result locator to the actual presentation. If the dialog is missing, check the accessible name and portal destination. If the row never appears, don't reload: check command acceptance with `cratis-specifications-exercise-backend`, then diagnose the subscription with `cratis-arc-diagnose-live-query`.
