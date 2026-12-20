<!-- cratis-ai-managed: skills/cratis-technical-examples/references/typescript.md -->
# TypeScript technical examples

## Contents

- Setup
- Snippet contract
- Snippet contexts
- Writing code that passes
- Gates
- What the validators run
- Page examples
- Tutorial check
- Package checks
- Not supported in this SDK

Two repositories own TypeScript example code. The Chronicle TypeScript client's
snippets fill the TypeScript tab of Chronicle client tabs. Arc for TypeScript's
snippets fill the TypeScript tab of Arc backend tabs. Their validators differ,
so find the owning repository before you write. Names such as
`ParcelDispatched` and ids such as `shipping/...` are illustrative. In paths
and commands below, `<docs>` stands for the repository's `Documentation`
folder.

## Setup

| | Chronicle TypeScript client | Arc for TypeScript |
|---|---|---|
| Feeds | `<ChronicleClientTabs>` on shared Chronicle pages | `<ArcBackendTabs>` on shared Arc pages |
| Install first | `yarn` at the repository root | `yarn install --immutable`, then `yarn build` |
| Compiles against | the client's TypeScript source; no build needed | the workspace's built packages, so rebuild after changing source |
| Decorator modes | legacy and standard, both on every snippet | standard only |
| Validator | `python3 <docs>/validate-client-snippets.py` | the same, or `yarn docs:snippets` |

You need Python 3, Yarn as pinned by the repository's `packageManager` (through
Corepack), and the Node.js version that the SDK's getting-started page requires.
On an older Node.js the Chronicle client fails as soon as it is imported. Both
validators compile repository code, not the published package, so a packaged
API also needs a package check (see Package checks).

## Snippet contract

Both repositories keep one file per example at
`<docs>/client-snippets/<id>.md`. Use `.mdx` only when the file itself
needs MDX. The id is the path without its extension and must equal the id used
by the other clients. A `.md` file and an `.mdx` file with the same id fail as
duplicates. The site allows no files under `legacy/`.

| Rule | Chronicle TypeScript client | Arc for TypeScript |
|---|---|---|
| Fences | Exactly one tagged fence; prose outside it is ignored | Exactly one fence and nothing else in the file |
| Fence tag | `typescript`, or `text` for the unsupported statement | Same. Any other tag fails, and so does the statement inside a `typescript` fence |
| Unsupported snippet | Skipped from compilation | Skipped, and its `SNIPPETS` entry must be `None` |
| Inventory | Not checked; an unreferenced snippet passes | Every file needs a `SNIPPETS` entry and every entry a file. With the Arc docs checkout, the ids must also equal those that shared pages request for TypeScript, apart from the site-owned exceptions the validator lists |
| `legacy/` folder | Skipped by the validator, so code there publishes uncompiled | Compiled like any other folder |

An unsupported snippet states the reason and the alternative:

````markdown
```text
TypeScript does not support this workflow yet: <why>. <what to do instead>.
```
````

## Snippet contexts

### Chronicle TypeScript client

The validator merges every snippet into one generated module. It rewrites the
imports so that they point at the client source.

- **Declaration snippet (default):** imports plus top-level declarations.
  Because every snippet shares one module, each top-level class, enum,
  function and constant name must be unique across all of the repository's
  snippets. When a short name is taken, prefix it with the page topic. The
  validator itself declares `Account`, `AccountInfo`, `Order` and `OrderStatus`
  for statement snippets, so never declare those names again.
- **Statement snippet:** map its id to a prelude in `BODY_SNIPPETS`. The body
  becomes an `async` function that takes `store: IEventStore`, so the snippet
  may `await` and use `store`. The prelude declares the locals that the snippet
  uses but does not show. The types come from declaration snippets in the same
  module.
- **Deliberately invalid snippet:** map its id to the expected error name in
  `RUNTIME_INVALID_ERRORS`. The snippet must still compile, and loading it must
  throw that error. An entry without a file also fails.
- **Imports:** write each import on one line, in the form
  `import { A, type B } from '<module>';`. The module is `@cratis/chronicle`,
  `@cratis/chronicle/testing`, `@cratis/chronicle.contracts` or
  `@cratis/fundamentals`. A side-effect `import 'reflect-metadata';` is also
  allowed. Any other form, including an `import type { … }` statement, a
  multi-line import or another `@cratis/chronicle/<subpath>`, is left as
  written and does not reach the client source.

A statement snippet and its prelude:

````markdown
```typescript
const result = await store.eventLog.append(parcelId, new ParcelDispatched('carrier-7'));
if (!result.isSuccess) {
    console.log(result.constraintViolations);
}
```
````

```python
# an entry in BODY_SNIPPETS
"shipping/dispatch-append": """
    const parcelId = 'parcel-42';
""",
```

### Arc for TypeScript

Every file has a `SNIPPETS` entry. The entry is `MODULE` for a whole module,
`Context(...)` for a fragment or a layout, or `None` for an unsupported
snippet. Each real snippet compiles as its own module in a temporary project.

- **`host`:** text around a fragment, with `<<SNIPPET>>` where the snippet
  goes. Use a class for member fragments, or statements such as a builder
  variable for statement fragments.
- **`imports`:** the framework imports that a fragment relies on without
  showing them.
- **`siblings`:** `(module stem, snippet id)` pairs that the snippet imports by
  relative path. The snippet then compiles against the snippet shown beside it.
- **`sources`:** `(module stem, repository path)` pairs, copied verbatim, so
  the snippet compiles against the sample file it mirrors.
- **`fixture_imports`:** on by default. Names that the snippet uses without
  declaring are imported from the validator's fixture modules. Turn it off when
  the reader copies the snippet's own imports, so that a missing import fails.
- **`location`:** the folder where the snippet's file sits. Relative imports
  then resolve as they would in the application layout.
- **`files`:** the fence shows several files from one folder. Each file starts
  with `// <location>/<Name>.ts`, carries its own imports and becomes its own
  module. The fence needs at least two markers.

A member fragment and its context:

```python
DISPATCH_PARCEL = """
@command()
export class DispatchParcel {
    @field(String) carrier!: string;

<<SNIPPET>>
}
"""

# an entry in SNIPPETS
"shipping/dispatch-parcel-handle": Context(
    host=DISPATCH_PARCEL,
    imports=("import { field } from '@cratis/fundamentals';",
             "import { command } from '@cratis/arc.core';")),
```

````markdown
```typescript
handle(): string {
    return `Dispatched with ${this.carrier}`;
}
```
````

## Writing code that passes

These rules apply to Chronicle event types and read models. The client
validator checks them in both decorator modes and validates every schema.

- Declare every serialized member as a public instance field with
  `@field(Type)` from `@cratis/fundamentals`, or give the member a default
  value. Standard decorators emit no type metadata, so an untyped member fails
  with `Cannot determine the type of <Type>.<member>`.
- For an array, give the element type:
  `@field(Array, { genericArguments: [ItemType] })`.
- On a concept class, declare `static readonly valueType = String` (or
  `Number`, `Boolean`, `Guid` or `Date`).
- Never use constructor parameter properties such as
  `constructor(readonly carrier: string)`. Assign fields in the constructor
  body, and give each parameter the same name as its field.
- Keep constructors safe to call without arguments. Do not validate, freeze or
  cause side effects in them. Do not use getters or accessors as serialized
  members.

```typescript
import { eventType } from '@cratis/chronicle';
import { field } from '@cratis/fundamentals';

@eventType()
export class ParcelDispatched {
    @field(String) carrier: string;

    constructor(carrier: string) {
        this.carrier = carrier;
    }
}
```

Arc for TypeScript compiles under `strict`, `verbatimModuleSyntax` and
`noUncheckedIndexedAccess`, with standard decorators only:

- Use definite assignment for fields that the framework sets:
  `@field(String) carrier!: string;`.
- Expect an indexed access to be typed `T | undefined`.
- Write each import on one line, with single quotes and a closing semicolon.
  Otherwise the validator fails with `keep each import on one line`.
- Give relative imports a `.js` extension. Page examples and the tutorial
  compile under NodeNext, which requires it.

Both SDKs:

- Import interfaces and other type-only bindings with the inline modifier:
  `import { eventType, type IEventStore } from '@cratis/chronicle';`. This
  form passes both validators and readers' `verbatimModuleSyntax` projects.
- Both SDKs ship ES modules. Use `import`, never `require`.
- In a runnable sample, keep class names and constructor parameter names
  intact. Do not let a minifier rename them. Chronicle names an event type after
  its class by default, and it reads constructor parameter names.

## Gates

**Chronicle TypeScript client**, from the repository root:

```bash
yarn
python3 <docs>/validate-client-snippets.py
```

A pass exits 0 and prints the following, in order:

1. `Legacy decorators: N TypeScript snippets compiled.`
2. The same line for standard decorators.
3. The runtime lines.
4. `TypeScript Chronicle client snippets validated successfully.`

N leaves out unsupported snippets and `legacy/`, so a new snippet raises N by
one. Any failure, including missing dependencies, prints
`Client snippet validation failed: …` and exits 1. The repository has no
separate docs script. Its client-snippets CI workflow runs this validator when
snippets, the validator or the client source change. The validator has no
flags.

**Arc for TypeScript**, from the repository root:

```bash
yarn install --immutable && yarn build
python3 <docs>/validate-client-snippets.py --arc-documentation <Arc checkout>/Documentation
python3 <docs>/validate-client-snippets.py --self-test
yarn ci:docs
```

- **Pass:** exit 0 with
  `Checked N TypeScript snippet ids, matched against <path>: X compiled, Y state the workflow is unsupported.`
- **Defect:** exit 1. Each problem is printed as `FAIL …`.
- **Blocked:** exit 2 with
  `BLOCKED: could not validate the TypeScript snippets: …`. This happens when
  `node_modules`, the workspace `tsc` or the built packages are missing.
- **Shared-page parity:** without `--arc-documentation`, the validator looks
  for a sibling Arc checkout. When it finds none, it prints a `Note:` and skips
  the parity check. Point the validator at the Arc docs worktree that holds
  your page change.
- **`--keep`:** keeps the generated project and prints its folder.
- **`--self-test`:** plants violations and fails unless the validator catches
  each one. Run it after changing contexts, fixtures or the validator.
- **`yarn ci:docs`:** runs markdownlint, both self-tests, the snippet validator,
  the page-example check and the repository's script tests.

**Site check:** the variant check reports Arc for TypeScript's `BLOCKED` line
as blocked, so the check passes with a warning unless it runs in CI form.
Chronicle TypeScript has no blocked marker. If dependencies are missing, the
site check fails, so run `yarn` in that checkout first.

## What the validators run

**Chronicle TypeScript client:** after both type checks, the validator bundles
the client and does the following under standard decorators, without a kernel:

- loads every declaration snippet that declares a class;
- validates the JSON schema of every event type and read model;
- compiles every declarative projection and model-bound read model;
- builds graph definitions and graph views;
- loads each `RUNTIME_INVALID_ERRORS` snippet and requires the named error.

It never calls statement snippets.

**Arc for TypeScript:** after compiling, the validator runs a discovery check
over the vertical-slice snippets. That check covers proxy generation, Node
artifact discovery, the Chronicle projection compiler and the read-model
schema. It runs commands and reactors in process against an in-memory
Chronicle scenario, and runs the real-time chat backends as an in-process
application. No kernel is involved, and every other snippet is compile-only.

Append results, observer and projection output, and kernel-enforced
constraints need a live run. To observe a Chronicle TypeScript claim, start a
local development kernel:

```bash
docker run -d --name chronicle -p 127.0.0.1:35000:35000 cratis/chronicle:latest-development
```

Then add a scratch entry file:

```typescript
import 'reflect-metadata';
import { ChronicleClient, ChronicleOptions } from '@cratis/chronicle';
import { ParcelDispatched } from './ParcelDispatched.js';

const client = new ChronicleClient(ChronicleOptions.development());
const store = await client.getEventStore('ExampleCheck');
const result = await store.eventLog.append('parcel-42', new ParcelDispatched('carrier-7'));
console.log(result.isSuccess);
client.dispose();
```

Run `npx tsc && node dist/index.js`, then `docker rm -f chronicle`. The
development image accepts well-known credentials, so keep it on loopback.

## Page examples

**Chronicle TypeScript client:** no check compiles fences on its own pages.
Read the released source, then compile the fence in a scratch consumer in both
decorator modes (see Package checks).

**Arc for TypeScript:** run `python3 <docs>/validate-page-examples.py`
(`yarn docs:examples`). Its `--self-test` plants a TS2322 error and a strict
TS7006 error, and fails unless both are caught.

- **Scope:** every `.md` file under `<docs>`, except client snippets. Of
  the `typescript`, `ts` and `tsx` fences, only titled complete files are
  selected for compilation. Untitled fences are not compiled.
- **Complete file:** a title that is a safe relative `.ts` or `.tsx` path,
  such as `title="Features/Shipping/DispatchParcel.ts"`. A page's complete
  files are written at their title paths into one project and compiled
  together, so they may import each other through relative `.js` paths. The
  project uses NodeNext, `"type": "module"`, and the node and vitest-globals
  types.
- **Partial:** a title that ends in ` (excerpt)`, ` (illustrative)` or
  ` (generated excerpt)` is counted but not compiled.
- **Failures:** any other title, a title that is not a safe path, or the same
  title twice on a page fails as unclassified. The only exception is an
  `EXEMPT` entry with a stated reason. `EXEMPT` is a ratchet, so a stale entry
  also fails.
- **Getting-started entry equality:** the page must contain exactly one
  fence titled `Samples/Tasks/main.ts`. It must match the maintained entry
  file exactly, excluding its license header. This is a separate check from
  compilation; update the entry file and the fence together.
- **Output:** a pass prints
  `Compiled N titled fences; exempt E; excerpt X; scanned P product pages.`
  The check exits 2 with
  `BLOCKED: install dependencies and run yarn build first` when that setup is
  missing.

## Tutorial check

**Arc for TypeScript.** Prerequisites: Node.js, npm, Yarn, Python 3, Docker
and an Arc checkout.

```bash
yarn install --immutable
yarn build
ARC_DOCUMENTATION=<Arc checkout>/Documentation bash <docs>/tutorial-e2e/run.sh
```

The runner performs these steps:

1. Self-tests the assembler.
2. Builds the backend from the tutorial's TypeScript snippets and the browser
   code from the shared pages.
3. Installs the locally built, packed Arc packages, generates proxies,
   compiles, type-checks the frontend and runs a Vite build.
4. Starts an isolated MongoDB replica set and a loopback backend, then checks
   the tutorial's commands, queries and authorization over HTTP.

Any nonzero exit is a failure. The runner exits 2 when `ARC_DOCUMENTATION`
does not name the shared Arc docs or when Docker is unavailable. To assemble
without running, use
`python3 <docs>/tutorial-e2e/assemble.py <dest> --arc-documentation <path>`.
`--self-test` checks the assembler alone. CI's tutorial job runs when tutorial
snippets, the checker or the relevant package source change.

Tutorial snippets need exactly one `typescript` fence, with nothing around it.
Place decorators directly above their class, with no blank line in between.
Otherwise assembly fails with `Detached decorator`.

**Chronicle TypeScript client:** not supported (see below).

## Package checks

1. **Subpath.** Confirm that the documented subpath exists in the published
   package's `exports` map:
   `npm view <package> exports --json`. Examples: `@cratis/chronicle` and its
   `./events` and `./testing` subpaths; `@cratis/arc.core` and `./hosting`;
   `@cratis/arc.chronicle` and `./testing`.
2. **Scratch consumer.** Create a scratch consumer outside the repository:
   `npm init -y`, then `npm pkg set type=module`. Install the package with its
   peers (`npm view <package> peerDependencies`). Add `reflect-metadata` for
   Chronicle, plus `typescript` and `@types/node`.
3. **Settings.** Copy the `tsconfig.json` from that SDK's getting-started page
   and add `"noEmit": true`. Keep its NodeNext resolution: classic `node`
   resolution ignores `exports` and proves nothing about subpaths. Keep
   `skipLibCheck` too: the Chronicle contracts declarations need it under
   NodeNext.
4. **Compile.** Paste the example unchanged into the consumer and run
   `npx tsc -p .`. For a Chronicle example, also run
   `npx tsc -p . --experimentalDecorators --emitDecoratorMetadata`. A pass
   proves that each named binding is public on that subpath. An intermediate
   or internal module would not resolve.

## Not supported in this SDK

- **Validator self-test (Chronicle TypeScript):** not supported. Break your new
  snippet once and confirm that the validator fails, then revert it. Report
  the check as manual.
- **Page-example check (Chronicle TypeScript):** not supported. Compile the
  fence in a scratch consumer in both decorator modes, as in Package checks.
- **Tutorial check (Chronicle TypeScript):** not supported. Base a multi-step
  walkthrough on a maintained sample that the repository builds. Run it against
  a local kernel yourself, and report the run as manual.
- **Unreferenced-snippet check (Chronicle TypeScript):** not supported. Before
  you add or delete a snippet, search the shared Chronicle pages for
  `snippet="<id>"`.
- **Blocked signal (Chronicle TypeScript):** not supported. Install
  dependencies before you run the site check.
- **Legacy decorators in Arc snippets:** not supported. Arc for TypeScript
  compiles snippets with standard decorators only, so write snippets that way.
- **General sample-equality check:** not supported beyond Arc's getting-started
  entry check (see Page examples). Arc's `sources` supplies real dependency
  modules to compile against; it does not compare the fence to those modules.
  Where no equality check selects the fence, compare it by hand and report it
  as a one-time review.
