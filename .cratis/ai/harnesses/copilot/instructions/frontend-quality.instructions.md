---
applyTo: "**/*.tsx"
profile: application
paths:
  - "**/*.tsx"
audience: public
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/frontend-quality.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Frontend quality

- Never ship stub controls, lorem ipsum or invented counts as real UI, because users act on what they see. Remove the placeholder and its strings when real behavior lands.
- Trace every rendered value to a query, command response, user input or named constant; report one that traces to none as a gap, never fill it with a literal. State which screen states the change handles (at least pending, failure, empty, success; see `cratis-arc-react-bind-slice`).
- After replacing a component body, read to the end of the file; partial edits leave stale JSX, duplicate bodies and unreachable code behind.
- Show whether an action is offered from a read-model property or Arc availability, never a client copy of the business rule or threshold, which drifts from the server's decision.
- Keep a helper or component in its slice until a second slice needs it; promoting a one-off freezes it as shared API.
- Split a crowded component by behavior, not line count, so each part owns one concern, and keep keyboard reachability, visible focus and actionable errors in each part.
- Never use `dangerouslySetInnerHTML`; render values as React children, which escape them, since injected markup can run script in the user's session. If a feature needs stored HTML shown as markup, stop and ask.
- Give every interactive element, including icon-only buttons, an accessible name, since an unnamed control is announced only by its role, and walk a keyboard-only path through submit, refusal and dismissal. See `cratis-components-accessibility`.
