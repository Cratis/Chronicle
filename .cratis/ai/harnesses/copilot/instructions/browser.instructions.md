---
applyTo: "**/.cratis/ai/rules/browser.*"
paths:
  - "**/.cratis/ai/rules/browser.*"
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/browser.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Browser use

Read before using a browser. Tool access is not permission.

- **[contract]** Delegate to `browser-operator` with the URL, scope, permit and artifact directory. That role is read-only. No other delegated role gets browser tools. If the role is unavailable, the main session may use existing authorized browser tools; never install a missing tool as a fallback. Report any unverified UI and use non-browser evidence where available.
- **[contract]** Production is read-only unless the request or applicable policy permits the exact action. Use one production tab per session, check health first, and do not poll in parallel. Stop on unexpected production data, a mutation, or an access boundary, even if the page itself is local. Submit forms only in an explicitly approved scenario.
- **[contract]** Use only approved test identities. On sign-in, 2FA or CAPTCHA, record `UI UNVERIFIED — needs human sign-in` and continue other work.
- **[contract]** Write artifacts or stage authorized uploads only under `.ai-work/<task>/browser/`. Stop and report a path guard; do not bypass it. Keep secrets out of URLs, artifacts and logs.
- **[contract]** Record URL, build, environment, timestamp, correlation ID and screenshot path; report missing evidence as unverified. Close only your own pages and backend. Never kill or close another session; report if your backend cannot be closed.
- **[convention]** Prefer staging or local for interactive checks. For an authorized headless production smoke, use a fresh browser and a GET-only proxy over the port-forward. Assign one owner to any signed-in profile and tear down the browser, proxy and port-forward afterward.
