---
name: cratis-product-screenshots
description: Use when capturing, regenerating or checking before publication a screenshot or short recording of a Cratis tool (Chronicle Workbench, the Cratis CLI or its terminal Workbench, a freshly scaffolded template project) for documentation or a post. Not for judging a screen's design (use cratis-ux-review), verifying a command-and-output code example (use cratis-technical-examples) or drafting the post (use cratis-social-feed-post).
compatibility: macOS or Linux (on Windows, a Linux container or a separate OS account); Docker for a local Chronicle; Playwright for browser stills; VHS and ffmpeg for terminal clips; the .NET SDK for template projects.
---
<!-- cratis-ai-managed: skills/cratis-product-screenshots/SKILL.md -->

# Capture a publishable product shot

A product shot is a claim about the product. It is trustworthy only when its pixels show state that was observed on a system built for the picture, and it stays useful only when the script that made it is kept, so the set can be regenerated each release.

Capture from a throwaway local system seeded with invented data. Never capture a real account, a customer or hosted store, or the user's own home directory: whatever is in the frame gets published.

## Default path

1. **Name the claim.** Write the channel, its column width, the one thing the viewer must see and the state that proves it. Done when a reviewer could check it against the frame.
2. **Pick the surface that shows it.** Use Chronicle Workbench in the browser for server state, CLI output or the terminal Workbench for terminal work, and a scaffolded folder for a template. Never substitute another surface, a mock or an edited image: the shot would claim something the product did not show.
3. **Build the state.** Create a scratch directory with a private home inside the project's ignored `.ai-work` folder. When the claim needs a store, read [seeded Chronicle](references/seeded-chronicle.md). Done when a read command, not a sleep or an empty result, returns the state named in step 1.
4. **Prefer a still.** Record a clip only when the transition is the point.
5. **Capture from a kept script** with a fixed size, the private home and only processes the script started:
   - browser UI: read [browser stills](references/browser-stills.md);
   - CLI output or the terminal Workbench: read [terminal clips](references/terminal-clips.md);
   - a generated project: read [template projects](references/template-projects.md).

   Done when the script alone reproduces the output from a fresh scratch directory.
6. **Review every frame at the target width.** Read [publication review](references/publication-review.md) before accepting any still or clip, including someone else's. Done when nothing private, misleading or unreadable remains.
7. **Replay, hand off and tear down.** Rerun from fresh state and compare what is visible, not a byte hash: timestamps and identifiers move. Remove only the container, scratch directory and processes the script created. Done when the real home is unchanged and nothing the script started is still running.

Keep the seed, the shot script or tape, the render settings, the resolved image ID and tool versions, and the rerun command with the publishing project. Copy a capture into a repository only after review.

## Stop conditions

Stop and report when:

- the data is not invented demo data, or the container, port and home are not provably the script's own;
- the state the shot claims has not been observed;
- a sign-in, two-factor or CAPTCHA prompt appears and no authorized human can complete it. Never script or bypass it; record `UI UNVERIFIED — needs human sign-in`;
- cleaning up would mean removing a container by name or killing processes by pattern, which can take down someone else's work.

## Catalog

- **Still or clip:** a still for a state; a clip only for a transition, a live update or a keyboard flow.
- **Legibility per width:** render at the width the channel displays and read the labels there. When they fail, crop tighter or split the shot; never shrink the window.
- **Faulted state:** show a failure only when the product produced it. An append rejected by a constraint and a failed observer partition are different facts, so observe and capture them separately.
- **Floating inputs:** an image tag such as `latest-development` moves. Record what it resolved to, and expect the next regeneration to look different.
- **Finished capture:** hand it to `cratis-social-feed-post` (in `cratis/content`) for framing, the Cratis mark and alt text. Frame around captured pixels; never draw over them.

Operating each surface is owned elsewhere: `cratis-chronicle-web-workbench` (in `cratis/chronicle/web-workbench`), `cratis-cli-terminal-workbench` (in `cratis/cli/terminal-workbench`), `cratis-chronicle-cli-operations` (in `cratis/cli`), and the `browser` rule (all profiles) for who may drive a browser.
