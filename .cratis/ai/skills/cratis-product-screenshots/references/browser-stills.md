<!-- cratis-ai-managed: skills/cratis-product-screenshots/references/browser-stills.md -->
# Capture a browser still

Chronicle Workbench in the browser is served by the Chronicle server at the root of its HTTPS address. It is a different product surface from the terminal Workbench in the Cratis CLI; a shot of one does not illustrate the other.

Who may drive a browser, and with which identity, is set by the `browser` rule (all profiles); it overrides this page. Write artifacts where that rule says, never put a secret in a URL, an artifact or a log, and never type, guess or script a credential.

## A human signs in

The Workbench shows a sign-in page to a visitor without a session, and signing in is a human's step. Ask a person authorized for the demo system to sign in once, in a browser window the helper below opens against the script's own container, and to press Enter in the terminal when the Workbench is showing. The helper never sees the credentials; it saves the resulting session to a file.

```bash
session_dir="$(mktemp -d "${scratch:?}/session.XXXXXX")"
export SHOT_SESSION="$session_dir/state.json"
```

```js
import { createInterface } from 'node:readline/promises';
import { chromium } from 'playwright';

const browser = await chromium.launch({ headless: false });
const context = await browser.newContext({ ignoreHTTPSErrors: true });
await (await context.newPage()).goto(process.env.SHOT_URL);
const prompt = createInterface({ input: process.stdin, output: process.stdout });
await prompt.question('Press Enter when the Workbench is showing. ');
prompt.close();
await context.storageState({ path: process.env.SHOT_SESSION });
await browser.close();
```

- **The session file is a credential.** `mktemp -d` creates a directory only the current user can enter, which protects the file whatever permissions it is written with. Create one for each run, keep it out of every repository and log, and remove it with `rm -rf "$session_dir"` as soon as the capture is done, not only at teardown.
- **Close the prompt.** Closing the readline interface releases the terminal; a helper that leaves standard input open keeps running after Enter and never returns to the script.
- `SHOT_URL` is the `https://127.0.0.1:<port>/` address from [seeded Chronicle](seeded-chronicle.md).
- When nobody authorized can sign in, or a headed browser is not available, do not work around it. Record `UI UNVERIFIED — needs human sign-in`, report that the browser shot was not captured, and continue with shots that need no sign-in.

## Shot script

Use Playwright with a fresh context that loads the saved session, a fixed viewport and a device scale factor of 2. The viewport sets the layout width in CSS pixels; the scale factor doubles the saved pixel density without changing the layout, so a 1440 by 900 viewport saves a 2880 by 1800 image.

```js
import { chromium } from 'playwright';

const browser = await chromium.launch();
try {
    const context = await browser.newContext({
        storageState: process.env.SHOT_SESSION,
        viewport: { width: 1440, height: 900 },
        deviceScaleFactor: 2,
        locale: 'en-US',
        colorScheme: 'dark',
        ignoreHTTPSErrors: true,
    });
    const page = await context.newPage();
    await page.goto(process.env.SHOT_URL);
    await page.getByText(process.env.SHOT_PROOF_TEXT).first().waitFor();
    await page.screenshot({ path: process.env.SHOT_OUT, animations: 'disabled' });
    await context.close();
} finally {
    await browser.close();
}
```

- `ignoreHTTPSErrors` is there because the development image serves a self-signed certificate. Set it only in a script whose URL is the loopback address of the container the script started; anywhere else it hides a real certificate problem.
- **Wait for the proof, not for time.** `waitFor()` returns when the element is visible and fails on timeout, so a page that never reaches the claimed state produces an error instead of a plausible image. Wait on text or a role that only the claimed state shows, such as the seeded observer's name beside its state.
- **A sign-in page means stop.** When the saved session is not accepted, the proof text never appears and the script fails. Do not add a sign-in step to the script; ask for a new human sign-in or record the shot as unverified.
- **Navigate the way a user does:** choose the seeded store and namespace, then the view. Take locators from the running page, and expect them to change between releases; a locator that stops matching is the signal to review the shot, not to loosen the wait.
- **Frame the claim.** Pass `clip: { x, y, width, height }` to `page.screenshot`, or call `screenshot` on a locator, to keep only the region that proves the claim. Pass `mask: [locator]` to cover a region that must not be published; a masked shot is still reviewed in full.
- `colorScheme` and `locale` fix the browser's preferred color scheme and language, so a page that follows them renders the same on every machine. Use one setting for the whole set.

## After the capture

- Check the saved pixel size matches viewport times scale factor.
- A fresh context holds only the saved demo session, no cookies or storage from a personal browser profile. Never point the script at a personal profile directory.
- Write output under the scratch directory, then continue with [publication review](publication-review.md).
