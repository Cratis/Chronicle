---
applyTo: "**/.cratis/ai/rules/browser.*"
paths:
  - "**/.cratis/ai/rules/browser.*"
audience: public
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/browser.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Browser use

Tool access is not permission. **[contract]** lines bind; **[convention]** lines are the default.

- **[contract]** Give `browser-operator` the preconfigured URL, scope, read-only permit and artifact directory. Delegate only pre-rendered states: approval does not make the operator writable, and no other delegate gets browser tools.
- **[contract]** For UX review, get evidence of a real submission from a human authorized for that approved scenario; a review request is not submission permission. Use `cratis-ux-review` (profile `cratis/components`) for capture alternatives.
- **[contract]** If the operator is unavailable, use only existing authorized tools in the main session; missing tooling grants no authority to install it. Report unverified UI and use non-browser evidence where available.
- **[contract]** Production is read-only unless the request or applicable policy permits the exact action; submit forms only in an explicitly approved scenario. Use one browser per lane and one production tab per session, serialize production observations, and never poll in parallel. Check health before the first production observation, then close your own idle page before opening another. Stop on unexpected production data, a mutation or an access boundary, even from a local page.
- **[contract]** Use only approved test identities; never guess or reuse a credential seen in a URL. At a sign-in wall, 2FA or CAPTCHA, record `UI UNVERIFIED — needs human sign-in`, end that browser check and continue other work.
- **[contract]** Write artifacts and stage authorized uploads only under `.ai-work/<task>/browser/`; stop and report a path guard rather than bypassing it. Keep secrets out of URLs, artifacts and logs.
- **[contract]** Record URL, build, environment, timestamp, correlation ID and screenshot path; report missing evidence as unverified. Close your own pages and backend promptly; never use `pkill` or `killall` or close another session's, and report a backend you cannot close.
- **[convention]** Prefer staging or local for interactive checks. For an authorized headless production smoke, inject only the required approved headers at a GET-only proxy over the port-forward, use a fresh headless browser with a nonpersistent profile, give any signed-in profile one owner, and tear down browser, proxy and port-forward afterward.
- **[convention]** Use the `cratis/playwright` MCP for exploration, not as a signed-in browser: it starts headless and isolated. Use repository automation for repeatable QA gates.
