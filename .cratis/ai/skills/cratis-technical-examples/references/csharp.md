<!-- cratis-ai-managed: skills/cratis-technical-examples/references/csharp.md -->
# C# technical examples

## Contents

- Prerequisites
- Snippet contract
- Snippet contexts
- Validators
- Package checks
- Page examples
- Grain contract examples
- Tutorial check
- Shared pages and the site
- Not supported in this SDK

## Prerequisites

Two client repositories hold C# snippets for shared pages. In each, `<docs>`
below stands for the repository's `Documentation` folder:

- **Chronicle** (the .NET client): its snippets fill `<ChronicleClientTabs>`.
  Its own SDK pages live under `<docs>/clients/dotnet/`.
- **Arc** (the C# backend): its snippets fill `<ArcBackendTabs>`. Its own SDK
  pages live under `<docs>/backend/csharp/`.

To run the gates you need the .NET SDK the repository's `global.json` asks
for, `python3`, and Node (the docs checks call `npx` and `node`). Run every
command from the root of the client repository you changed. Type and id names
in the examples below are illustrative.

## Snippet contract

- **One `csharp` fence:** each `<docs>/client-snippets/<id>.md` holds
  exactly one fenced block. A title after the language is allowed
  (```` ```csharp title="Program.cs" ````). Chronicle accepts only `csharp`.
  Arc accepts `csharp`, or a `text` fence that contains the unsupported
  marker. A `text` fence without the marker fails.
- **Nothing outside the fence:** neither validator rejects prose around the
  fence, but the site renders the whole file inside the tab.
- **Write the reader's usings:** put every `using` the reader needs at the top
  of the fence, and the validator hoists them. Both validators compile with
  implicit usings plus defaults of their own: Chronicle supplies the core
  client namespaces (events, event sequences, read models, model-bound
  projections, reactors), Arc the model-bound command and query namespaces.
  So a snippet with a missing `using` still compiles. Check usings by eye or
  with a package check.
- **Strict compile:** nullable reference types are on and warnings are errors.
  Analyzers are off, so analyzer diagnostics only appear in a package check.
  Arc's generated code also suppresses the "async method without await" and
  "variable assigned but never used" warnings.

Chronicle compiles every snippet into **one** generated file:

- Declarations share the global namespace with every other snippet and with
  the validator's own stand-in types. A type name that is declared anywhere
  else fails as a duplicate definition. Give the type a page-unique name
  (`InspectionRecordedOnce`), or wrap the snippet's types in a block-scoped
  namespace (`namespace InspectionExample { … }`). A file-scoped namespace
  (`namespace X;`) does not compile there.
- Usings are merged across snippets, except under `dynamic-consistency-boundary/`,
  `event-sources/` and `projections/graph/`, whose usings stay inside the page
  namespace. A merged `using` that makes a name ambiguous breaks other snippets. Importing `Microsoft.AspNetCore.Http`, for example,
  makes Chronicle's `[Tags]` ambiguous. Use an alias (`using HttpContext =
  Microsoft.AspNetCore.Http.HttpContext;`) or qualify the name.
- A statement snippet may use a type that another snippet declares. It
  compiles only while that snippet keeps the type, so rename both together.

Arc compiles each snippet in a namespace of its own, so names may repeat
across pages. A type the snippet declares wins over a fixture type with the
same name.

A Chronicle declaration snippet (no context entry needed):

```csharp
using Cratis.Chronicle.Events;

[EventType]
public record InspectionRecorded(string Inspector, bool Passed);
```

An Arc declaration snippet (no context entry needed). The command's `Handle`
receives its dependencies as parameters:

```csharp
using Cratis.Arc.Commands.ModelBound;

public interface IMaintenancePlanner
{
    Task Schedule(Guid machineId, DateOnly date);
}

[Command]
public record ScheduleMaintenance(Guid MachineId, DateOnly Date)
{
    public Task Handle(IMaintenancePlanner planner) => planner.Schedule(MachineId, Date);
}
```

## Snippet contexts

A snippet that is not a complete set of declarations needs an entry in the
validator, keyed by the snippet id. Add the entry in the same change as the
snippet. Remove it when you delete the snippet.

**Chronicle:**

- **Declarations** (types, classes, interfaces) need no entry.
- **Statements:** add the id to `BODY_SNIPPETS`, with a prelude that declares
  the locals the statements use. The prelude and the snippet become the body of
  a generated `static async Task` method, so `await` works. A prelude cannot
  declare types; those come from a declaration snippet or the stand-ins.

  ```python
  "maintenance/record-inspection/append": """
      IEventLog eventLog = default!;
      EventSourceId machineId = new("machine-42");
  """,
  ```

  The snippet itself is then just
  `var result = await eventLog.Append(machineId, new InspectionRecorded("inspector-7", true));`.
- **Per-page namespaces:** ids under `site-concepts/`,
  `dynamic-consistency-boundary/`, `event-sources/` and `projections/graph/`
  compile in a generated namespace per page, so type names may repeat across
  those pages. `projections/graph/` keeps its own tables of shared model types
  and statement bodies; copy a neighbouring entry there.
- **Kernel contributor snippets** (`contributing/kernel/…`) compile against
  the kernel projects. When a kernel type clashes with a client type, map the
  id in `DECLARATION_NAMESPACES` to a namespace whose aliases resolve the clash.

**Arc:** add `SNIPPET_CONTEXTS["<id>"] = SnippetContext(...)` only when the
snippet is not plain declarations. The fields are:

- `kind`: `declaration` (the default; emitted inside the snippet's
  namespace), `member` (fields, properties or methods of a type, emitted
  inside a generated record), `body` (statements, emitted inside a generated
  `static async Task Run()`), or `file` (a whole file that declares its own
  namespace, emitted verbatim after the usings).
- `fixtures`: names of the validator's shared domain fixtures the snippet
  draws types from. Reuse an existing fixture before adding one.
- `usings`: extra usings beyond the defaults and the fixtures' usings.
- `host`: for `member` only, the primary-constructor parameters of the
  generated record. They become the properties the fragment reads.
- `prelude`: code the rendered snippet deliberately leaves out and no
  fixture supplies, such as sibling members, nested supporting types or
  locals.
- `project`: a separate generated project for snippets that show whole files
  of one application, so their namespaces cannot clash with other pages.
  Leave it empty to use the shared project.

```python
"maintenance/schedule/handle": SnippetContext(
    kind="member",
    host="Guid MachineId, DateOnly Date",
    prelude="""
        public interface IMaintenancePlanner
        {
            Task Schedule(Guid machineId, DateOnly date);
        }
    """,
),
"maintenance/hosting/setup": SnippetContext(
    kind="body",
    usings=("using Microsoft.AspNetCore.Builder;",),
    prelude="string[] args = [];",
),
```

An entry whose id has no file fails as stale.

## Validators

| Check | Chronicle | Arc |
|---|---|---|
| Compile snippets | `python3 <docs>/validate-client-snippets.py` | same command |
| Pass output | `C# Chronicle client snippets compiled successfully.` (no count) | `Compiled N C# Arc client snippet(s) in M project(s) against Arc source successfully`, plus `skipped K unsupported marker(s)` when any are skipped |
| Failure | `Client snippet validation failed: …`, exit 1 | build errors or `Client snippet validation failed: …`, non-zero exit |
| Self-test | none | `--self-test` plants a reference to a missing type and fails unless every generated project rejects it |
| Skipped files | ids under `legacy/` | none |
| `bash <docs>/verify-markdown.sh` | markdownlint, then the authoring check's self-test and run; does **not** compile snippets | markdownlint, authoring check, links, then compiles snippets |
| CI | the client-snippet workflow compiles snippets when snippets, the validator, the client source, build props or `global.json` change | the markdown verification workflow compiles snippets |

- Both validators **compile only**; they never run a snippet. A runtime
  claim needs a real run (see Tutorial check).
- Both compile against the repository's own **source**, not the published
  package. Chronicle's validator also references kernel projects, so a snippet
  can compile there while using a type no client consumer can see. Run a
  package check for anything a reader will paste into an app.
- Chronicle prints no count. Before you rely on a pass, confirm that your id is
  not under `legacy/` and that the file holds one `csharp` fence. Every other
  file is compiled.
- Run Arc's `--self-test` after changing `SNIPPET_CONTEXTS`, fixtures or the
  validator.
- The validators write a generated project under
  `<docs>/.client-snippet-validation*`. Chronicle deletes it after each
  run. Never commit it.

## Package checks

The packages: `Cratis.Chronicle` (the client), `Cratis.Chronicle.AspNetCore`,
`Cratis.Chronicle.Aspire`, `Cratis.Chronicle.Testing`,
`Cratis.Chronicle.XUnit.Integration.v3` (namespace
`Cratis.Chronicle.XUnit.Integration`), `Cratis.Arc`, `Cratis.Arc.Core`
(namespaces `Cratis.Arc.*`), `Cratis.Arc.MongoDB`,
`Cratis.Arc.EntityFrameworkCore`, `Cratis.Arc.Chronicle`,
`Cratis.Arc.Testing`, `Cratis.Arc.Chronicle.Testing`, and `Cratis` (Arc
with its Chronicle integration in one package).

1. Create a scratch consumer in an ignored folder, written `<scratch>` here:
   a new folder such as `package-check` inside the repository's ignored
   `.ai-work` folder. Use `dotnet new web` for host or endpoint code, or
   `dotnet new console` for anything else:

   ```bash
   dotnet new console -o <scratch>
   cd <scratch>
   dotnet add package Cratis.Chronicle
   ```

   With no version, `dotnet add package` takes the latest stable release.
   Add every package the example needs.
2. Paste the example into the project with the declarations it relies on
   (the validator's stand-ins and fixtures are not available here), then run
   `dotnet build -p:TreatWarningsAsErrors=true`. This build also runs the
   analyzers the packages ship, Chronicle's `CHR…` and Arc's `ARC…`, which
   the validators skip.
3. When a compile is not possible, inspect the restored package in the NuGet
   global packages folder (`dotnet nuget locals global-packages --list`).
   The compile surface is `ref/<tfm>/` when the package has one, otherwise
   `lib/<tfm>/`. The Chronicle client ships `ref/`, so an assembly that sits
   only in its `lib/` (the kernel contracts, for example) is runtime-only and
   invisible to the reader. Arc packages have no `ref/` folder.
4. An attribute written without its suffix (`[EventType]`) is the type
   `EventTypeAttribute`. Check its namespace and that the constructor
   arguments and named properties used in the example exist.

Done when the scratch build passes. Delete the scratch folder afterwards.

## Page examples

Not supported in this SDK: no C# repository check compiles fences on the
SDK's own pages. Verify each fence by reading the released source and
compiling it in a package check. Give a file-name title only to a fence that
is the whole file and compiles as shown. Mark a partial fence's title with
` (excerpt)`.

## Grain contract examples

Use these checks for Chronicle kernel examples that change a grain interface,
class or silo-to-silo payload. They do not apply to ordinary client APIs.

- **Grain manifest:** build Kernel Core with the Orleans contract analyzer.
  It checks the committed `OrleansContracts.txt` against grain types,
  interfaces, versions and method signatures. Use the analyzer's code fixes
  to regenerate the manifest. For rolling compatibility, preserve existing
  wire identities and signatures; add methods and advance the versions of
  interfaces that gain them.
- **Payload snapshot:** build `GrainCompatibility.Specs` in Release with
  `-p:CratisProxiesOutputPath=` and run it with `--settings specs.runsettings`.
  The inventory spec checks serialized wire types and members against
  `GrainPayloadContracts.txt`. Review custom converter changes by hand:
  their payloads are opaque to the snapshot. On intentional drift, use the
  generated `GrainPayloadContracts.received.txt`, review the differences,
  then rebuild and rerun the spec.
- **Released compatibility:** run Grain Compatibility against the published
  baseline and current snapshots. Supply `--baseline` and `--current` for
  the grain manifests; supply `--payload-baseline` and `--payload-current`
  for the payload snapshots. The pairs can be combined. Exit 0 means the
  current snapshots serve that baseline, 1 means a breaking change, and 2
  means the tool could not compare them. Inspect the report; a snapshot
  match to the local build alone does not check the released baseline.
- **Rolling upgrade:** a zero-loss upgrade claim needs the `RollingUpgrade`
  integration check under append load; manifest comparison does not run a
  mixed cluster. Report a waived or skipped check as not run.

## Tutorial check

Not supported in this SDK: the C# repositories compile tutorial snippets
(`tutorial/…`) like any other snippet, but nothing assembles or runs them.
To claim a C# tutorial works, assemble its steps in a scratch app using the
published packages, run it against real infrastructure, and report the
result as observed by hand. For a tutorial that must stay proven, build it as
a sample with an extraction check (see Shared pages and the site).

## Shared pages and the site

- **No direct C# fences on shared pages.** On Chronicle, a shared page is any
  page outside `clients/` and `client-snippets/`. The authoring check fails on
  `csharp`, `cs` or `c#` fences there. On Arc, the site audit ratchets
  `csharp`, `cs` and `c#` fences against a baseline that may only go down.
  Put C# code on a shared page only through the tab macro. Detail that only
  applies to C# goes on the SDK's own pages.
- **Unreferenced snippets.** Chronicle's authoring check fails a snippet that
  no `ChronicleClientTabs` `snippet` attribute references. Arc checks nothing
  here, so before you add or delete an Arc snippet, search the docs for
  `snippet="<id>"` yourself.
- **Absence claims.** Chronicle's authoring check counts absence phrases on
  shared pages against a baseline that may only go down. Arc has no check, but
  the rule still applies.
- **Blocked signal.** For Arc C#, the site check reports the validator as
  blocked (a warning) when its output shows that `dotnet` is missing. Chronicle
  C# has no blocked signal, so a missing .NET SDK fails the site check
  outright.
- **Capstone extracts.** An Arc snippet under `capstone/` must equal, after
  dedenting, the source between `#region docs:<name>` and
  `#endregion docs:<name>` in the capstone sample application. Each region
  marker must occur exactly once. The site's helper tests check this in CI.
  To run the check locally, run `node --test scripts/check-capstone-snippets.test.mjs`
  from the site's `web/` folder, with the samples checkout beside the site or
  `CRATIS_SAMPLES_ROOT` set. Change the sample region and the snippet
  together.

## Not supported in this SDK

- **Unsupported-workflow marker (Chronicle):** a `text` fence fails, so every
  Chronicle C# snippet must compile. If the .NET client really lacks the
  workflow, add no C# file for that id. The tab is then dropped with a sync
  warning. Report the gap.
- **Validator self-test (Chronicle):** there is none. A pass covers every
  file outside `legacy/`, so check the id's location and fence instead.
- **Page-example check:** use a released source read plus a package check.
- **Tutorial check:** assemble and run the tutorial by hand, or move it into
  a sample with an extraction check.
- **Running snippets:** both validators only compile. Observe runtime
  behaviour against a real Chronicle and app.
- **Unreferenced-snippet and absence-claim checks (Arc):** check both by hand.
