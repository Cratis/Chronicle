<!-- cratis-ai-managed: skills/cratis-screenplay-onboard-workspace/references/csharp.md -->
# The Screenplay compiler in a .NET host

## Contents

- When to use it
- Compile source text
- Compile files and folders
- Read the tree
- Print and write `.play`
- Validate one scope
- Register inline languages and triggers
- Migrate from code
- Catalog

## When to use it

The CLI and the MCP server are the default way to compile, check and change a model. Reference the `Cratis.Screenplay` package only when your own .NET tool must read `.play` models in process: an exporter, a documentation generator, a build step or an editor host.

```bash
dotnet add package Cratis.Screenplay
```

Everything on this page works on **syntax**: what the documents say, with names resolved. It does not produce the executable semantic model, run specifications or read implementation attachments. For those open the model root as described in `cratis-screenplay-handoff-slice` (profile `cratis/screenplay`), and use `cratis-screenplay-accept-model` for the acceptance gate.

## Compile source text

```csharp
using Cratis.Screenplay;

var compiler = new ScreenplayCompiler();
var result = compiler.Compile(source);

foreach (var diagnostic in result.Diagnostics)
{
    Console.WriteLine($"({diagnostic.Location.Line},{diagnostic.Location.Column}) {diagnostic.Severity} {diagnostic.Code}: {diagnostic.Message}");
}

if (result.Success)
{
    var application = result.Value!;
}
```

- `Success` is true when a tree was produced and no diagnostic is an error. Warnings and information leave it true.
- `Compile` parses and resolves cross references, so it reports every event, policy, concept and type the document names but does not declare. Use it for a document that is a whole application.
- `Parse(source, path)` parses without resolving references. Use it only when you assemble an application from several documents yourself; otherwise compile the folder.
- `CompileProjection`, `CompileSpecification` and `CompileCapture` compile a standalone projection, specification or capture fragment.
- `DiagnosticFormatter.Format(file, diagnostic, source, useColors)` renders a diagnostic the way the CLI prints it.

## Compile files and folders

A folder of `.play` files is one application. Compile it as one:

```csharp
using Cratis.Screenplay.Files;

var compilation = new PlayFileCompiler().CompileFolder(rootDirectory);
var application = compilation.Result.Value!;
```

| Call | Compiles |
| --- | --- |
| `CompileFolder(root)` (default) | Every `.play` file beneath the folder, merged into one application and resolved together. |
| `CompileApplication(path)` | The application the file is the root of: that file and everything its imports reach. This is what the CLI does for a file. |
| `CompileFile(path)` | That one document on its own. |
| `CompileIn(root)` (edge case) | Every file as a separate document, one result per file. A slice file that uses an event declared in a sibling file reports it as undeclared. Use it only for unrelated documents that share a folder. |

`CompileFolder` and `CompileApplication` also accept documents you already hold in memory, as `PlayFileContent(RelativePath, Content)` values, so an editor can compile unsaved buffers. `CompileFolder` merges every document regardless of order; `CompileApplication(entryPath, documents)` follows imports from the entry document.

Give unrelated applications separate roots: everything beneath a root is merged.

## Read the tree

Derive from `ScreenplaySyntaxWalker` and override only the node kinds you need. The walker visits everything else, including nested features and events declared inline in a command, so a construct you did not ask about cannot break your tool.

```csharp
using Cratis.Screenplay;
using Cratis.Screenplay.Syntax;

public class EventCollector : ScreenplaySyntaxWalker
{
    public List<EventSyntax> Events { get; } = [];

    public override void VisitEvent(EventSyntax syntax)
    {
        Events.Add(syntax);
        base.VisitEvent(syntax);
    }
}

var result = new ScreenplayCompiler().Compile(source);
if (result.Success)
{
    var collector = new EventCollector();
    collector.VisitApplication(result.Value!);
}
```

- **Naming:** the method is `Visit` plus the node type name without `Syntax`: `CommandSyntax` → `VisitCommand`.
- **Descend or prune:** calling `base.Visit…` walks the node's children; leaving it out stops at that node.
- **Every node:** override `VisitNode(SyntaxNode)` to see each node of any kind before its children, including kinds added later.
- **Abstract kinds** (expressions, policy conditions, projection blocks, screen directives, mappings, keys): override the base method to treat all forms alike, or a concrete method to single one out.
- **Roots:** `VisitApplication`, `VisitProjection`, `VisitSpecification`, `VisitCapture`. Every `Visit` method is public, so a walk can start at one slice with `VisitSlice`.
- **Order:** pre-order, children in the order the construct is written.

Do not loop over modules, features and slices yourself: features nest, and such loops miss declarations.

**Alternative: a root visitor.** When the tool is one transformation of the whole document, implement `IApplicationSyntaxVisitor<T>` (or `IProjectionSyntaxVisitor<T>`, `ISpecificationSyntaxVisitor<T>`, `ICaptureSyntaxVisitor<T>`) and pass it to `Compile(source, visitor)` or `CompileFolder(root, visitor)`. The visitor runs only when compilation succeeds, and the result carries your value with the diagnostics. A root visitor does not traverse children for you.

Both read written structure, not resolved executable meaning. Generate target code from the executable model, never from syntax names.

## Print and write `.play`

```csharp
using Cratis.Screenplay.Printing;

var text = new ScreenplayPrinter().Print(application);
```

- `Print` has overloads for an application, a projection, a specification and a capture.
- Printing **normalizes layout** (two spaces per level, canonical member order) rather than keeping the source bytes. Comments stay with the declaration or line they annotate; blank-line placement is not kept.
- Printing a valid tree, compiling the text and printing again gives identical text. That proves a stable syntax form, not that the model still means the same; compile and check the result.
- Strings are escaped and numbers use `.` regardless of culture; do not pre-escape values.

`PlayFileWriter` turns one application into the folder layout:

```csharp
using Cratis.Screenplay.Files;

var writer = new PlayFileWriter();
var files = writer.Expand(application);   // PlayFileContent values, nothing written
writer.WriteTo(application, root);          // creates folders, overwrites the files it names
```

`WriteTo` leaves other files beneath the root alone, so a removed slice can leave a stale file that the next folder compilation merges back in. Write to a fresh folder. The expanded layout has no imports, so modules, features and slices come back sorted by name. Expansion throws `AmbiguousPlayFilePath` when two sibling names differ only in casing.

To change an existing model with identities, comments and sibling order preserved, use the workspace tools in `cratis-screenplay-edit-workspace` instead of print-and-overwrite.

## Validate one scope

For the same scoped check as `screenplay --scope`, also reference `Cratis.Screenplay.Mcp`:

```csharp
using Cratis.Screenplay.Completeness;
using Cratis.Screenplay.Mcp;

if (!ScopedDiagnostics.TryValidate(sources, "Billing.Invoices.SendInvoice", CompletenessChecks.None, out var result, out var error))
{
    Console.Error.WriteLine($"{error.Kind}: {error.Message}");
    return;
}
```

- `sources` is an `IReadOnlyDictionary<string, string>` of the whole application keyed by application-relative path. An overload takes a file or folder path instead.
- It returns `true` whenever the scope resolves uniquely, even if the model has errors. On `false`, `error.Kind` is `UnknownScope`, `AmbiguousScope`, `InvalidPath` or `UnreadablePath`; nothing is thrown.
- The result carries the scope's `Diagnostics`, its `AffectedScopes`, `UnresolvedEventConsumers`, and `WholeApplicationErrorCount` and `WholeApplicationWarningCount`.
- A clean scope is not a clean application: only direct dependents are checked. Read the whole-application counts before relying on it.

## Register inline languages and triggers

`new ScreenplayCompiler()` recognizes the inline code tags `csharp`, `java`, `typescript`, `react`, `html` and `sql`, and the host triggers `Startup` and `Shutdown`. Pass a registry to recognize more:

```csharp
using Cratis.Screenplay.Languages;

var compiler = new ScreenplayCompiler(new ScreenplayLanguageRegistry(
    inlineLanguages: ["python"],
    triggers:
    [
        new TriggerDefinition("GitPushed", ["repository", "branch", "sha"]),
        "PullRequestMerged"
    ]));
```

- **Inline language:** the tagged body is kept as opaque text in the tree. Registering a tag supplies no implementation and makes nothing executable.
- **Trigger:** lets `when <Name>` in a reaction resolve to a signal your host raises. A registered trigger wins over a built-in of the same name.
- **`Values`:** with a list, a reaction may select only those values. With an empty list, the trigger carries nothing and any selection is reported. With `Values` omitted (the bare name form), selections are not checked.
- Registration gives the compiler a name and an optional shape, not a producer. When the model's readers need to know what the signal means or carries, declare a `trigger` in the model instead (see `cratis-screenplay-model-automation` (profile `cratis/screenplay`)).
- Construct keywords such as `projection` and `command` are fixed; a registry cannot add one.

The registry applies only to that compiler instance. The CLI and the MCP server use the default registry.

## Migrate from code

`screenplay migrate` is the default. To run the same migrations inside a tool:

```csharp
using Cratis.Screenplay.Migrations;

var migrator = new ScreenplayMigrator();
var plan = migrator.Plan(from: sourceVersion, to: ScreenplayVersion.Current);
var report = migrator.MigratePath(path, plan);
```

`sourceVersion` is the Screenplay language version the files are written in, as a `ScreenplayVersion`. `MigratePath` and `Migrate(documents, plan)` write nothing. `report.Outcome` is `Migrated`, `NeedsReview` or `Failed`; each `FileMigration` in `report.Files` holds `Original`, `Migrated`, `Changes`, `Reviews` (places a person must decide) and `Diagnostics`. Write `Migrated` yourself only after reading the reviews.

## Catalog

| Package | Use |
| --- | --- |
| `Cratis.Screenplay` | Compiler, syntax tree, walker and visitors, printer, file compiler and writer, migrator, workspace and model-root API. |
| `Cratis.Screenplay.Mcp` | The MCP server's operations as a library, including `ScopedDiagnostics`. |
| `Cratis.Screenplay.Tool` | The `screenplay` .NET tool. |

| Type | Members |
| --- | --- |
| `CompilationResult<T>` | `Value`, `Diagnostics`, `Success`. |
| `Diagnostic` | `Severity` (`Error`, `Warning`, `Information`), `Code` (a `PLAY` code), `Message`, `Location`. |
| `SourceLocation` | `Line`, `Column` (both from 1), `Path` (set when compiled from a file or folder). |
| `ApplicationCompilation<T>` | `Sources` (the files read), `Result`. |
