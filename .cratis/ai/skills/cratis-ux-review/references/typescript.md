<!-- cratis-ai-managed: skills/cratis-ux-review/references/typescript.md -->
# React UX review handoff

## Review-to-implementation handoff

Use these routes for a frontend using Cratis Components or Arc React. For a different frontend, hand the same observable acceptance outcome to its UI owner instead of adapting these component APIs.

- **Action names.** Prefer a visible label on `Button`. When space rules that out, `IconButton` requires an `aria-label` naming the action. A `tooltip` can add description but cannot substitute for the name. Route to `cratis-components-choose-control`; verify the name live through `cratis-components-accessibility`, not from the screenshot.
- **Access.** `RequireAvailable` presents feature availability, including distinct `unavailable` and `suspended` content. `RequireRole` separately presents identity-based denial via `forbidden`. For record eligibility consume the server's decision: pass the actual record arguments for an argument-dependent availability gate, or display a server-provided eligibility property for a record rule. Do not copy the rule into the client. Route UI wiring to `cratis-arc-react-bind-slice`; server-side checks still decide whether the operation can run.
- **Notification language.** `messages.notifications.region` and `messages.notifications.dismiss` name the region and dismiss action. They do not translate toast content. Supply localized title and description when dispatching a toast, or supply the localized copy options when adapting a command result through `toastCommandResult`. Route to `cratis-components-coordinate-feedback`.
