<!-- cratis-ai-managed: skills/cratis-technical-examples/references/kotlin.md -->
# Kotlin technical examples

## Contents

- Setup
- Snippet contract
- Snippet contexts
- Gates
- Page examples
- Package checks
- Not supported in this SDK

Two repositories own Kotlin example code. The Chronicle Kotlin client's
snippets fill the Kotlin tab of `<ChronicleClientTabs>`. Arc for Kotlin's
snippets fill the Kotlin tab of `<ArcBackendTabs>`. Each repository also owns
the Java tab for the same pages, so a changed id usually needs its Java sibling
changed too. Names such as `ParcelDispatched` and ids such as `shipping/...`
are illustrative. In paths and commands below, `<docs>` stands for the
repository's `Documentation` folder.

## Setup

| | Chronicle Kotlin client | Arc for Kotlin |
|---|---|---|
| Kotlin snippets | `<docs>/client-snippets/` | `<docs>/client-snippets/` |
| Java snippets | `<docs>/client-snippets-java/` | `<docs>/client-snippets-java/` |
| Validator compiles | Kotlin and Java snippets, plus page examples | Kotlin and Java snippets |
| Warnings | do not fail the build | every warning is an error except unused declarations, parameters, variables and expressions, redundant `suspend` and name shadowing |
| No JVM | fails with `Unable to locate a Java Runtime`, which the site reports as blocked | exits 2 with `BLOCKED:`; never a pass |

You need a JDK, Python 3 and the repository's `gradlew`. Run every command
from the repository root. Both validators compile the repository's own source,
not the published artifact, so a packaged API also needs a package check.

## Snippet contract

Both repositories:

- **One fence:** each file holds exactly one fenced block, either `kotlin` (a
  title is allowed: ```` ```kotlin title="Main.kt" ````) or a `text` fence
  containing `does not support this workflow yet`, which is skipped. Any other
  language, or a second fence, fails.
- **Ids:** `.md` and `.mdx` files with the same id fail as duplicates. Files
  under `legacy/` are compiled like any other.
- **Prose:** the validators ignore text outside the fence, but the site renders
  the whole file in the tab. Keep the file to the fence.

Chronicle Kotlin client:

- **One shared file:** every Kotlin snippet compiles into one generated file in
  one package, with its `import` lines hoisted and merged. A top-level name
  declared by two snippets fails, so give each type a page-unique name. The
  validator itself declares `AccountInfo` and imports `ChronicleClient`,
  `ChronicleOptions` and `IEventStore`, so a snippet missing those imports
  still compiles. Check imports by eye or with a package check.
- **Concepts pages:** ids under `site-concepts/<page>/` compile in a package of
  their own per page, so names only need to be unique within that page.
- **Schema validation example:** the validator requires the
  `events/appending/schema-validation` snippet to show `SchemaValidation`,
  `result.constraintViolations` and a `"path"`, and to never read
  `result.errors`.

Arc for Kotlin:

- **Sibling parity:** every id under `client-snippets` needs a file with the
  same id under `client-snippets-java`, and the reverse. An unsupported-marker
  file counts as a sibling.
- **Isolation:** each snippet compiles in its own generated package, so type
  names may repeat across snippets.

## Snippet contexts

**Chronicle Kotlin client.** A snippet is compiled as top-level declarations
unless its id is in the validator's `BODY_SNIPPETS` table. A snippet of
statements needs an entry mapping its id to a prelude: Kotlin that declares
what the statements use, or an empty string. The prelude and the body are
wrapped in a `suspend fun`, so suspending calls compile.

```python
BODY_SNIPPETS = {
    "shipping/dispatch-parcel": """
        val parcelId = "parcel-42"
    """,
}
```

**Arc for Kotlin.** Every snippet needs an entry in `SNIPPET_CONTEXTS`. A
missing entry, an entry for a file that no longer exists, an unknown kind or
fixture, or a `host` on a kind other than `member` fails.

- **`kind`:** `declaration` (default) for top-level declarations such as a
  command or validator; `member` for class members such as a `@Bean` factory
  or a `@Test`, emitted inside a generated class; `companion` for
  `@JvmStatic` query methods, emitted inside a companion object where a
  `@ReadModel` query lives; `file` for a whole file with its own `package`,
  emitted verbatim.
- **`fixtures`:** shared domain fixtures whose types the snippet uses. Every
  fixture type is imported.
- **`hides`:** fixture types not to import, because the prelude declares that
  name with a different shape.
- **`imports`:** framework imports the page leaves out.
- **`host`:** for `member` only, the constructor properties of the generated
  enclosing class that the fragment reads.
- **`prelude`:** supporting declarations no fixture supplies.

```python
"commands/dispatch-parcel": SnippetContext(
    fixtures=("<fixture>",),
    imports=(IMPORT_COMMAND,),
),
```

Run `python3 <docs>/validate-client-snippets.py --print <id>` to see the
source generated for a snippet id or fixture name.

## Gates

- **Chronicle Kotlin client:** `python3 <docs>/validate-client-snippets.py`
  compiles the Kotlin and Java snippets and the page examples in one Gradle
  run. Pass: exit 0 with `Kotlin Chronicle client snippets compiled
  successfully.` and `Documentation page snippets compiled successfully.` It
  counts page examples only (`Compiling N documentation page snippets (M
  skipped).`), so confirm yourself that your snippet is not an unsupported
  marker. CI runs it through `node --test
  <docs>/validate-client-snippets.test.mjs` with
  `VALIDATE_CLIENT_SNIPPETS_REAL=1`.
- **Arc for Kotlin:** `python3 <docs>/validate-client-snippets.py`
  compiles both languages. Pass: exit 0 with `Compiled N Kotlin Arc client
  snippet(s)` followed by each id and its kind. Exit 1 is a compile or
  contract failure.
  - `--self-test` plants a reference to a missing type in each language and
    fails unless compilation rejects it. CI runs it; run it after changing
    contexts, fixtures or the validator.
  - `--dry-run` generates sources without compiling. It is never a pass.
- **`bash <docs>/verify-markdown.sh`:** in the Chronicle Kotlin client
  it runs markdownlint and link verification and compiles nothing. In Arc for
  Kotlin it runs markdownlint, the authoring check, the source-contract check
  (see Page examples), the snippet validator and a table-of-contents check.
- **Site check:** for Arc, the site's Kotlin entry runs only the
  source-contract check, and the Java entry runs the compiler for both
  languages. A site run with the Java entry blocked has compiled no Arc Kotlin
  snippet.

## Page examples

**Chronicle Kotlin client.** Every ```` ```kotlin ```` and ```` ```java ````
fence on a `.md` page outside the snippet folders needs a directive within the
three lines above it. The directive, not the fence title, controls compilation.
A missing directive, an unknown mode or an unknown need fails. `.mdx` pages
are not scanned.

- `<!-- validate: declarations -->`: top-level declarations. Kotlin page
  declarations from all pages share one package, so names must be unique
  across pages.
- `<!-- validate: body needs=client,store -->`: statements, wrapped in a
  `suspend fun`. `needs` adds stand-ins: `client` (a `ChronicleClient`),
  `store` (an `EventStore`), `blockingStore` (an `EventStore` in Kotlin) and
  `employeeId` (a `String`).
- `<!-- validate: skip -->`: not compiled. Report the fence as unverified.

```markdown
<!-- validate: body needs=store -->
```

**Arc for Kotlin.** No check compiles page fences. `validate-doc-snippets.py`
confirms only that allow-listed framework symbol names on the pages exist in
source, that every `ARCKSP` diagnostic code the processor can report appears on
the diagnostics reference page, and that a few sample literals match. A
misspelled name outside its allow-list passes. Prefer a client snippet or a
sample extract for code that must compile.

## Package checks

1. Create a scratch Gradle project outside the repository. Copy the build
   setup from the SDK's getting-started page, including `mavenCentral()` and,
   for Arc, either the `io.cratis.arc` Gradle plugin or KSP with
   `io.cratis:arc-ksp`.
2. Depend on the latest released version of the artifact the example uses.
   Chronicle: `io.cratis:chronicle`, `io.cratis:chronicle-spring-boot-starter`,
   `io.cratis:chronicle-testing`. Arc: `io.cratis:arc`,
   `io.cratis:arc-spring-boot-starter`, `io.cratis:arc-testing`,
   `io.cratis:arc-spring-data-mongodb`, `io.cratis:arc-spring-data-jpa`,
   `io.cratis:arc-chronicle-spring-boot-starter`,
   `io.cratis:arc-openapi-spring-boot-starter`,
   `io.cratis:arc-observability-spring-boot-starter`,
   `io.cratis:arc-rxjava3` (from 7.28.0).
3. Paste the example unchanged and run `gradle compileKotlin`.

Done when it compiles against the published artifact. Delete the scratch
project afterwards.

## Not supported in this SDK

- **Validator self-test (Chronicle Kotlin client):** not supported. Break your
  new snippet once, confirm that the validator fails, then revert. Report the
  check as manual.
- **Page-example check (Arc for Kotlin):** not supported. Compile the fence in
  a scratch project as in Package checks, or move it into a client snippet.
- **Tutorial check (both):** not supported. Base a multi-step walkthrough on a
  maintained sample the repository builds, run it against a local kernel
  yourself and report the run as manual.
- **Unreferenced-snippet check (both):** not supported. Before you add or
  delete a snippet, search the shared pages for `snippet="<id>"`.
- **Sample-equality check (both):** not supported. Compare an extract with its
  sample by hand and report it as a one-time review.
