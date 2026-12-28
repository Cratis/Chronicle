---
name: cratis-direct-start-work
description: Use when new work (a feature, an improvement, or a product decision to act on) should be registered in Cratis Direct as a story so Cratis Direct plans and delivers it. Not for operating on an existing governed issue (use cratis-engineering-work-in-direct).
license: LICENSE
compatibility: Requires an MCP client signed in to the Cratis Direct server.
---
<!-- cratis-ai-managed: skills/cratis-direct-start-work/SKILL.md -->

<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# Start new work in Cratis Direct

Selecting `cratis/direct` opts the repository into this workflow. Seeing the skill or having a connection alone does not opt in. Start with the intended outcome and the tracked repositories. Ask the person if the organization or repository is unclear; do not guess or start implementing while you wait.

## Default path

1. **Connect.** Connect the `direct` MCP server with the person, following the connection step in [Work in a repository that Cratis Direct governs](../cratis-engineering-work-in-direct/SKILL.md). If a call returns `organization_required`, the person belongs to several organizations and has no default. With their agreement, use `direct_switch_organization` to set the default, or have the client send `X-Organization` to pin the call without changing the default. If a story tool is missing or returns `insufficient_scope`, have the person sign in again and approve `direct:mcp:story.read` and `direct:mcp:story.write`; for decision proposals, also approve `direct:mcp:decisions.propose` when needed. Done: the intended organization is confirmed and the story search returns.
2. **Search first.** Use `direct_story_search` with `repository` and title `text` in each intended repository. Follow `nextCursor` before concluding there is no match. Read promising matches with `direct_story_get`; reuse a matching story instead of creating a duplicate. Done: you have its story ID, or found no match.
3. **Record the story.** Use `direct_story_create` with `title`, `repositories` (1–20 tracked `owner/name` entries), `harness`, `session`, `idempotencyKey` and `description`. Describe the problem, the independently shippable slices, and a **Done when** that someone can verify. Omit customer names and secrets. Use `direct_story_update` to revise the title or description. Use a new idempotency key for each intended change; reuse it only to retry the identical call. Done: `direct_story_get` with the returned `handle` as `story` shows the description, even if search has not caught up.
4. **Hand off readiness and start.** Give the person the story link or ID and ask them to mark it ready in Cratis Direct when they judge it shaped. MCP refuses that person-only action; do not work around it. Once ready, Cratis Direct's planning agent files the issues. Once filing finishes, start the journey with `direct_story_start_journey` (`story`, `harness`, `session`, `idempotencyKey`; needs story write) or ask the person to; it follows from their ready mark and is refused until every issue is filed. Done: the person has the story and knows marking ready is theirs.
5. **Follow progress.** Read the story with `direct_story_get`, its issues with `direct_issue_list` using `story`, and an issue's journey with `direct_journey_get` using `repository` and `issue`. Use `direct_my_work` for what is waiting on the person and `direct_events_wait` for new inbox entries. A story, an issue or a journey status is not a dispatch. Done: you can name what is waiting and who must act. Implement locally only when Cratis Direct hands you the work; then use `cratis-engineering-work-in-direct`.

## When the work needs a decision or an answer

Use `direct_decision_propose` for product decisions that surface. Keep a proposal separate from the work it could authorize; it binds nothing until a person gives a verdict and accepts it. If the result is `returned`, fix the missing sections before asking for a verdict. Use `direct_question_ask` for questions a person must answer. Return the proposal or question handle and say what is waiting.

## When a story adds no value

For one small, clear change, file an issue with `direct_issue_file` instead. Resolve any returned duplicate candidates before proceeding. If the person asked to start governed work, use `direct_journey_start` on that issue; report any hold or approval handoff. Do not treat filing or requesting a start as permission to implement locally.

## Done when

The story exists with its description, the person has it and knows readiness and start are theirs, and no local implementation started outside work Cratis Direct handed out.
