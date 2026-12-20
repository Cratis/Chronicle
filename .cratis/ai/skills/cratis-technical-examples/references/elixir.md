<!-- cratis-ai-managed: skills/cratis-technical-examples/references/elixir.md -->
# Elixir technical examples

## Contents

- Setup
- Snippet contract
- Snippet contexts
- Gates
- Page examples
- Package checks
- Not supported in this SDK

The Chronicle Elixir client's snippets fill the Elixir tab of
`<ChronicleClientTabs>`. Arc for Elixir contributes no shared snippets, so
shared Arc pages show no Elixir tab; its own pages carry Elixir code directly.
Names such as `ParcelDispatched` and ids such as `shipping/...` are
illustrative. In commands below, `<docs>` stands for the repository's
`Documentation` folder.

## Setup

You need Elixir and Erlang/OTP as the client's `mix.exs` requires, and Python
3. Fetch dependencies once in the client's Mix project folder,
`Source/chronicle` (`mix deps.get`), then run the validator from the
repository root. Without `mix` the validator fails with
`No such file or directory: 'mix'`, which the site reports as blocked. The
validator compiles the repository's own source, not the published package, so
a packaged API also needs a package check.

## Snippet contract

- **Fences:** a file holds one or more `elixir` fences, and each one is
  compiled. A `text` fence containing `does not support this workflow yet` is
  skipped. Any other fence language fails.
- **Ids:** `.md` and `.mdx` files with the same id fail as duplicates. Files
  under `legacy/` are compiled like any other.
- **Prose:** the validator ignores text outside the fences, but the site
  renders the whole file in the tab.
- **One shared file:** every declaration snippet is emitted as top-level code
  in one generated test file. A module name defined by two snippets fails, so
  give each module a page-unique name under `MyApp`. The validator already
  defines `MyApp.ReadModels.Account`, `MyApp.ReadModels.AccountInfo` and
  `MyApp.ReadModels.Order`; use them instead of redefining them.
- **Warnings are errors:** an unused variable, alias or import fails. Prefix a
  deliberately unused variable with `_`.

## Snippet contexts

A snippet is compiled as module definitions unless its id is in the
validator's `BODY_SNIPPETS` table. A snippet of expressions needs an entry
mapping its id to a list with one prelude per `elixir` fence, in order: code
that binds what the fence uses, or an empty string. The counts must match.
Each prelude and fence becomes one function inside a generated module.

```python
BODY_SNIPPETS = {
    "shipping/dispatch-parcel": [
        """
        parcel_id = "parcel-42"
        """,
    ],
}
```

## Gates

- **Snippet validator:** `python3 <docs>/validate-client-snippets.py`
  runs `mix test` with `--warnings-as-errors` on the generated file. Pass: exit
  0 with `Elixir Chronicle client snippets compiled successfully.` It prints no
  count, so confirm yourself that your snippet is not an unsupported marker.
- **Arc for Elixir excerpts:** `python3 <docs>/verify-snippets.py`
  from the Arc for Elixir repository root (see Page examples). Pass: exit 0
  with `Checked N excerpts, 0 drifted.`

## Page examples

**Arc for Elixir.** A fence whose first line is `# From: <path>`, with a path
from the repository root, is an excerpt of that file. A missing file fails.
Every other line of the fence must appear in
the file in order and contiguously; indentation and blank lines are ignored,
so an excerpt may be dedented. Fences without the marker are not checked.
Prefer an excerpt of a sample or module the repository compiles and tests.

```elixir
# From: Samples/<app>/lib/<app>/dispatch_parcel.ex
```

**Chronicle Elixir client.** Not supported (see below).

## Package checks

1. Create a scratch project outside the repository (`mix new scratch`).
2. Add the latest released `cratis_chronicle` or `cratis_arc` package to its
   dependencies (`mix hex.info <package>` shows the latest version), then run
   `mix deps.get`.
3. Paste the example unchanged and run `mix compile --warnings-as-errors`.

Done when it compiles against the published package. Delete the scratch
project afterwards.

## Not supported in this SDK

- **Validator self-test:** not supported. Break your new snippet once, confirm
  that the validator fails, then revert. Report the check as manual.
- **Page-example check (Chronicle Elixir client):** not supported. Compile the
  fence in a scratch project as in Package checks, or move it into a client
  snippet.
- **Shared-page tab (Arc for Elixir):** not supported. Put Arc Elixir code on
  Arc for Elixir's own pages, as an excerpt with a `# From:` marker.
- **Tutorial check:** not supported. Base a multi-step walkthrough on a
  maintained sample the repository builds, run it yourself and report the run
  as manual.
- **Unreferenced-snippet check:** not supported. Before you add or delete a
  snippet, search the shared Chronicle pages for `snippet="<id>"`.
