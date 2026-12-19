<!-- cratis-ai-managed: skills/cratis-technical-examples/references/source-and-format.md -->
# Choose an example source and format

A product's own contributing guide for its shared tabs takes precedence over
this reference.

## Short illustration

Use the smallest self-contained block that proves one point. Verify every
framework type, import, signature and option against first-party source at the
latest release. Say which domain types or setup the excerpt assumes. Do not
present a partial excerpt as a standalone application.

## Extract from a maintained sample

For a multi-step tutorial or a long example, write or find a buildable sample
or spec that is maintained with the product.

- Extract the displayed block from that source when the tooling supports
  extraction. Otherwise keep a reproducible snippet-equality check next to the
  sample and run it with the sample build in CI. Do not copy the code once and
  let the page drift.
- Dedent the extract to its natural indentation, and say what setup the omitted
  surrounding code provides.
- Link the extract to the exact sample file, not the repository root. The link
  is navigation, not a verification receipt. The site adds source links to
  client-snippet tabs automatically, so do not add them by hand there.

## Tabs for several clients

- **Implementations:** keep one explanation for all tabs. Compile each
  client's snippet against its own SDK and offer only implementations that
  exist. Never translate one client's call into another language by guess.
- **Domain names:** use the same domain type names in every tab. If the prose
  has to explain which name each tab uses, fix the snippets instead.
- **Domain concepts:** check every snippet for them, including snippets copied
  from client docs. A primitive standing in for a domain value is a defect in
  any tab.
- **Identifiers:** state each backend's id type and command-response wire type
  where they differ, for example a GUID in one backend and a string in
  another. Keep one id type per concept on every page of a series. Shared
  frontend code that depends on those types must be backend-neutral or tabbed
  per backend.
- **Surrounding prose:** read the prose before and after every tab group as a
  claim about each tab. Scope a client-specific sentence to its tab, and fix
  any sentence that a tab contradicts.
- **Notes inside a tab:** verify any gap against that client's released
  source. Show the real shape if it exists. Otherwise use the unsupported
  snippet marker only if its validator accepts it; if not, follow the
  omission and reporting procedure in the language reference. Do not make
  absence claims in shared prose.
- **Repeated facts:** before changing a fact that appears in several places,
  search the whole series for it and update every occurrence.

## Sample application

Keep the sample small enough for a new reader to finish. Each documentation
step should point at the exact sample file it relies on. Start from a state the
reader can reproduce, state how to reset it safely, and end in a result the
reader can see.
