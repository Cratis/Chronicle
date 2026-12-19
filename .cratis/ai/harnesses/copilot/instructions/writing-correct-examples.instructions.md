---
applyTo: "**/Documentation/**/*.md,**/Documentation/**/*.mdx,**/web/src/content/docs/**/*.md,**/web/src/content/docs/**/*.mdx"
paths:
  - "**/Documentation/**/*.md"
  - "**/Documentation/**/*.mdx"
  - "**/web/src/content/docs/**/*.md"
  - "**/web/src/content/docs/**/*.mdx"
audience: public
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/writing-correct-examples.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Writing correct examples

Use `cratis-technical-examples` to verify examples; readers paste them verbatim.

- Verify every API and behavior at the latest release tag of the package or tool the reader uses; omit and report anything unverified, because docs and working trees can be ahead or behind.
- Check the receiver, import, arguments and defaults; shared names do not imply shared APIs. Omit default arguments so non-default choices stand out.
- Use small, concept-fitting examples outside the library/book/author domain; say once that names are illustrative so readers do not mistake domain names for framework APIs.
- Derive substantial examples from a compiling sample or spec. Label an excerpt and link the setup it omits; leave no pseudo-code or `// ...` gap for the reader to fill.
- On a multi-client page use each client's own snippets; never hand-translate an example into a client.
- Run a substantial example and show its observable result; a site build proves rendering, not behavior.
- Retire a workaround only after its original failing case passes on the release.
- Teach usage, not release history: keep release and source evidence in the review report, not the page.
