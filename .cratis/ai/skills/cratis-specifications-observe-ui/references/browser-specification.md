<!-- cratis-ai-managed: skills/cratis-specifications-observe-ui/references/browser-specification.md -->
# Browser specifications with API arrange

Read this for a Playwright (or equivalent) browser specification of a user journey, wherever it lives: beside the component, in a dedicated browser-spec project or in any folder the repository already uses. Keep the project's existing runner, layout and Vitest or unit specifications; this guide adds the arrange discipline and chooses no folder convention.

## Arrange, act, assert

1. **Arrange through supported application APIs or commands.** Create the prerequisites a scenario needs (an account to act on, a record to edit) by calling the same command or endpoint the application exposes, authenticated as a test identity. Do not insert database fixtures, which skip validation and produce states the application cannot reach.
2. **Act through the UI.** Drive only the behavior under test with the page. Never move that behavior into setup: if the spec is about submitting a form, the submission goes through the form, not an API call.
3. **Assert what the user sees.** Wait for the visible result with a web-first assertion on the same page. Add a backend assertion only when the scenario is about the backend, and then it belongs to `cratis-specifications-exercise-backend`.

```ts
import { test, expect, type APIRequestContext } from '@playwright/test';

// Refuse to write unless the target is one the project lists as a dedicated test environment.
function authorizedTestTarget(): string {
    const baseUrl = process.env.TEST_BASE_URL;
    const allowed = (process.env.TEST_TARGET_ALLOWLIST ?? '').split(',').filter(Boolean);
    if (!baseUrl || !allowed.includes(new URL(baseUrl).origin)) throw new Error('No authorized test target configured.');
    return baseUrl;
}

// Arrange: a supported command creates the prerequisite with a unique name.
async function arrangeItem(request: APIRequestContext, baseUrl: string, name: string) {
    // No redirects: a sign-in redirect that ends in 200 must not pass as a created item.
    const response = await request.post(new URL(process.env.ARRANGE_ITEM_PATH!, baseUrl).href, { data: { name }, maxRedirects: 0 });
    expect(response.status()).toBe(200);
    // Check the endpoint's documented success result; an Arc command returns a command result.
    expect((await response.json()).isSuccess).toBe(true);
}

test('renaming an item shows the new name', async ({ page, request }) => {
    const baseUrl = authorizedTestTarget();
    const original = `item-${crypto.randomUUID()}`;
    const renamed = `${original}-renamed`;
    await arrangeItem(request, baseUrl, original);

    // Act: the behavior under test goes through the UI.
    await page.goto(baseUrl);
    await page.getByRole('row', { name: original }).getByRole('button', { name: 'Rename' }).click();
    await page.getByRole('textbox', { name: 'Name' }).fill(renamed);
    await page.getByRole('button', { name: 'Save' }).click();

    // Assert: the user sees the result without a reload.
    await expect(page.getByRole('row', { name: renamed })).toBeVisible();
});
```

Take the path, base URL, allowlist, test identity and namespace from the project's own configuration, and select the isolated test namespace in the authenticated request context (for example in a fixture) before the first write; the names above are placeholders, as are the control labels, which come from the application's accessible names in its own language.

## Boundaries

- **Authorized test environments only.** API arrange is not permission to mutate a shared or production environment. Run against a disposable or dedicated test environment and namespace, give each scenario its own unique data and clean up what it created through supported APIs. Stop and ask when the target environment is not clearly a test one.
- **Locators.** Prefer `getByRole` with an accessible name, then labels and visible text. Use a test id only as a deliberate fallback for an element with no suitable semantics; fix an inaccessible interactive control instead of papering over it with an id. If the project has a Playwright skill with locator references (role selectors, test ids, API login), use it for locator detail; this guide stands alone when it is absent.
- **Waits.** Wait for observable readiness (a visible element, an enabled control, a response the page awaits) with web-first assertions and bounded timeouts. Never sleep or poll with fixed delays, and raise a timeout only with a stated reason.
- **No hiding failures.** Do not wrap setup or assertions in retries that mask a rejected command, an authorization failure or a validation error. A 401, 403 or validation refusal during arrange is a finding: report it and fix the identity or data.
- **Isolation.** Keep scenarios independent of order and of each other's data so they run in parallel; a shared fixture mutated by one spec is a defect.
- **Authentication.** Arrange authentication through a supported API login or stored session state. A spec that is itself about authentication (sign-in, sign-out, session expiry) may drive login through the UI.

If arrange fails, diagnose the command with `cratis-specifications-exercise-backend`. If the UI result never appears, check the accessible name, then the live delivery with `cratis-arc-diagnose-live-query` rather than reloading.
