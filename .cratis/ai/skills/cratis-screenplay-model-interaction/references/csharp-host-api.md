<!-- cratis-ai-managed: skills/cratis-screenplay-model-interaction/references/csharp-host-api.md -->
# In-process Screenplay APIs for .NET hosts

## Contents

- Load a model
- Build the UI contract
- Write and read the contract
- Admit screens to the executable model
- Resolve action subjects
- Resolve a design theme
- Check shells against installed blueprints
- Read and write strings files

Use these when a .NET tool, test or host must read a model's screens itself. The CLI (`screenplay export`) runs the same code and stays the default. Everything here is in the `Cratis.Screenplay` package. Names in the examples are illustrative.

## Load a model

A model root with persisted identities opens as a workspace. It gives the executable model, so contracts carry identities and routes:

```csharp
using Cratis.Screenplay.Workspaces;

var opened = ScreenplayModelRoot.Open("models/helpdesk");
if (!opened.Success) throw new InvalidOperationException($"{opened.FailureKind}: {opened.Reason}");
var workspace = opened.Workspace!;
```

- Refusals arrive in `FailureKind` and `Reason`, not as exceptions. `PersistedIdentitiesRequired` means `.screenplay/identities.json` is absent; use the CLI or the folder path below.
- `workspace.Compilation` is a `CompilationResult<SemanticCompilation>`. When `Success` is false, its `Diagnostics` (`Severity`, `Code`, `Message`, `Location`) say why and there is no executable model.

A plain folder compiles to the merged application syntax only:

```csharp
using Cratis.Screenplay.Files;

var compiled = new PlayFileCompiler().CompileFolder("models/helpdesk").Result;
if (!compiled.Success)
{
    foreach (var diagnostic in compiled.Diagnostics) Console.Error.WriteLine($"{diagnostic.Code}: {diagnostic.Message}");
    return;
}
var application = compiled.Value!;
```

## Build the UI contract

```csharp
using Cratis.Screenplay.Ui;

var contract = UiContractBuilder.For(workspace);
var queueScreens = UiContractBuilder.Select(contract, "Support.Queue");
```

- `For(workspace)` reads the merged syntax, resolves extension contracts from the lock beside the model, and adds query and command identities, routes and `ModelRevision` when the workspace compiles. A workspace whose semantic compilation fails still yields its screens, without those; sources that do not merge into one application throw `InvalidOperationException`.
- `For(syntax, model, application, extensions)` is for syntax you compiled yourself. Pass `null` as `model` when you have none; the contract then has no identities or routes. Pass extensions so screens list the extensions they place:

  ```csharp
  using Cratis.Screenplay.Extensions;

  var playFiles = Directory.EnumerateFiles("models/helpdesk", "*.play", SearchOption.AllDirectories);
  var extensions = ExtensionContractResolver.Current.Resolve(application, playFiles);
  var fromSyntax = UiContractBuilder.For(application, null, "Helpdesk", extensions);
  ```

- `For(model)` reads the admitted screens an executable model holds (none if screens were not admitted). It reconstructs data, actions, navigation and regions from semantic records. `Scene` is absent unless the screen has admitted extension components. For those it describes extension references, property names (not authored values) and signal-to-command links. It does not reconstruct authored templates, toolbars, outlets or action presentation.
- `Select(contract, scope)` keeps screens whose slice is `Module[.Feature...][.Slice]` or lies under it. A scope that names no screen throws `InvalidSemanticModelScope`.
- A free screen appears once per slice that adopts it; a free screen no slice adopts is not in the contract.

What the contract holds: `Contract` (`screenplay-ui/1`), `Application`, `ModelRevision`, and `Screens`. Each screen has `Name`, `Slice`, `SliceId`, `Title`, `Description`, `Data` (`Query`, `ReadModel`, `Many`, `Fields`, `By`, `QueryId`, `Route`, `Live`), `Actions` (`Command`, `Label`, `Subject` `item`/`screen`, `Inputs` with `Name`, `Type`, `From`, plus `When`, `Then`, `CommandId`, `Route`), `Navigation` (`Screen`, `Trigger`, `By`, `Opens`), `Layout` (`Fits`, `Regions`, `Template`), `Scene` (templates, components, toolbars, outlets) and `Extensions`.

The source reader keeps authored `Available` gates on `UiData` and plain `UiAction` internally for admission. The resulting ESM carries those gates and the screen's own gates. `UiContractJson` omits them; `For(model)` does not project them back into a UI contract. Do not use exported UI JSON as an availability or authorization policy. Read full behavior wiring (refresh, set, notify, dialogs) from the syntax.

Source `Scene.Templates` names the templates explicitly referenced on the screen, any blueprint and requested range, and the named slot fills. It is not the resolved template chain. A .NET Scene host checks each reference with `Cratis.Scene.Engine.Templates.TemplateReferenceResolver.Resolve(reference, library)` from `Cratis.Scene.Engine`. Use `TemplateReference` from `Cratis.Scene.Model.Screens`: set the source to `Blueprint` with the authored name, blueprint and optional range, or `Own` with just the name. Supply the host's installed `TemplateLibrary`; handle a non-`Resolved` status instead of guessing a match.

## Write and read the contract

```csharp
File.WriteAllBytes("screens.json", UiContractJson.Write(queueScreens));
var loaded = UiContractJson.Read(File.ReadAllBytes("screens.json"));
```

- `Write` produces indented UTF-8 camelCase JSON with `\n` line endings, a trailing newline and no `null` members. The same contract always gives the same bytes, so the output is safe to commit and diff.
- `Read` throws `InvalidDataException` when the JSON holds no contract or a contract other than `screenplay-ui/1`.

## Admit screens to the executable model

```csharp
using Cratis.Screenplay.Semantics.Serialization;

var admitted = ExecutableScreens.Admit(workspace);
if (!admitted.Success)
{
    foreach (var refusal in admitted.Refusals) Console.Error.WriteLine(refusal);
    return;
}
File.WriteAllBytes("model.esm.json", SemanticModelSerializer.Serialize(admitted.Compilation!.Model));
```

- This is `screenplay export --screens`. `Refusals` name each screen and the reference the model cannot hold; fix the reference, never drop the screen.
- A workspace that does not compile refuses with one reason ("no executable model to admit screens to").
- A model with no screens comes back unchanged.
- `Admit(syntax, compilation, utcAssessmentYear)` is for a syntax and semantic compilation you already hold. `utcAssessmentYear` fixes the year whose generation horizon is assessed; pass it in tests for reproducible output, otherwise the current year applies.
- `ExecutableSemanticModelScope.Select(model, scope)` (namespace `Cratis.Screenplay.Semantics`) narrows the admitted model like `--scope`; it throws `InvalidSemanticModelScope` unless the scope names exactly one module, feature or slice.

## Resolve action subjects

```csharp
using Cratis.Screenplay;

var effective = ScreenActionSubjects.Resolve(application);
foreach (var diagnostic in effective.Diagnostics) Console.Error.WriteLine($"{diagnostic.Code}: {diagnostic.Message}");
var resolved = effective.Value;
```

- Returns a copy of the application in which each action, guarded action and toolbar item has its `Subject` (`ScreenActionSubjectKind.Item` or `.Screen`) and inputs filled in. The authored syntax is not changed.
- The compiler already reports these diagnostics. Call it only when you read actions from syntax; the UI contract already carries each action's resolved `Subject` and `Inputs`.

## Resolve a design theme

```csharp
using Cratis.Screenplay.Design;

var profile = application.UiProfiles?.FirstOrDefault(candidate => candidate.Name == "Agents");
var theme = DesignSystemResolver.Resolve(application, profile);
if (theme is null) return;
foreach (var problem in theme.Problems) Console.Error.WriteLine(problem);
foreach (var (token, value) in theme.Tokens) Console.WriteLine($"--{token.Replace('.', '-')}: {value};");
```

- `SelectTheme(application, profile)`: the profile's `theme`, else the design system's `default theme`; `null` when none is declared.
- `SelectMode(application, profile)`: the profile's `color scheme` when it names a declared mode, else the first declared mode; `null` when the design system declares no modes.
- `Resolve(application, profile)` applies both selections. `Resolve(application, theme, mode)` resolves one theme in one mode; loop over the modes to emit every mode. Both return `null` when there is no design system, the theme does not implement it, or the mode is not declared.
- The result has `DesignSystem`, `Theme`, `Mode`, `Tokens` (each resolved token keyed `<category>.<name>`), `Components` (each with `Variants`: `Parts`, and per state the parts merged over the variant's) and `Problems` (each unresolved token or part, by name). Check `Problems`; unresolved references are reported, not thrown.

## Check shells against installed blueprints

The compiler checks shells it can see in the document. A host that installs blueprints checks the rest:

```csharp
using Cratis.Screenplay.Parsing;

BlueprintDescriptor[] installed =
[
    new("Acme.Shells", "2.1.0",
    [
        new TemplateDescriptor("WorkspaceShell", TemplateDescriptorKind.Layout)
        {
            Slots = ["content", "sidebar"],
            Options = ["density"]
        }
    ])
];
var diagnostics = UiProfileShellBinder.Bind(application, installed);
```

- Reports, with the compiler's codes and messages: `PLAY0790` template not shipped, `PLAY0792` blueprint not installed, `PLAY0793` installed version outside the profile's `version` pin, `PLAY0794` template cannot be the shell, `PLAY0795` no `content` slot, `PLAY0796` option not exposed.
- `TemplateDescriptorKind` is `Layout`, `ScreenTemplate` or `DialogTemplate`. A layout can be the shell; a screen template only with `IsRoot` and `FitsSlot` false. When `Scopes` is set it must include `application`, and a `Type` of `ApplicationShell` must be a layout. `PrimarySlot` defaults to `content`. Leave `Options` `null` when the shell's options are unknown; they are then not checked.

## Read and write strings files

```csharp
using Cratis.Screenplay.Strings;

var files = new StringsFiles();
foreach (var file in files.FindIn("models/helpdesk"))
{
    var strings = StringsFile.Parse(files.ReadContent(file));
    Console.WriteLine($"{file.BaseName} {file.Locale ?? "(no locale)"}: {strings.Entries.Count()} keys");
}

var english = new StringsFile([new StringsEntry("tickets.fields.subject", "Subject")]);
File.WriteAllText("models/helpdesk/tickets.en.strings", english.Write());

var entry = new StringsEntry("tickets.assigned", "Assigned to {assignee}, don''t reply");
foreach (var part in entry.Parts())
{
    switch (part)
    {
        case StringsText text: Console.Write(text.Text); break;
        case StringsPlaceholder placeholder: Console.Write($"<{placeholder.Name}>"); break;
    }
}
```

- `FindIn(root)` matches `StringsFiles.Pattern` (`**/*.strings`) and orders results by `RelativePath`; `Path` is absolute. `BaseName` and `Locale` come from `<base>.<locale>.strings`; `Locale` is `null` without a locale segment.
- `Parse` skips blank lines and `//` comments and throws `InvalidStringsLine` (with the line number) for anything else. A key starts with a letter or underscore and continues in dotted word segments. A value is double-quoted, cannot contain `"` and has no escapes. Values stay verbatim: `Parse` applies no placeholder or quoting rules.
- `StringsValue.Parse(value)` and `StringsEntry.Parts()` return the value as ordered `StringsText` (`Text`) and `StringsPlaceholder` (`Name`) parts with ICU MessageFormat 1 apostrophe quoting removed: `''` is an apostrophe, `'{'` and `'}'` are literal braces, an unclosed quote runs to the end. A placeholder is one name or a number 0–32767 without leading zeros. They throw `InvalidStringsValue` (with `Position`, the 0-based index of the offending character) for an unbalanced brace, braces around anything but one name or number, or an apostrophe directly before `<` or `>`.
- `StringsCatalogValidator.Validate` takes `StringsCatalog` path and content pairs and returns diagnostics `PLAY1187` to `PLAY1190` for a catalog family; see [Check catalogs across locales](localized-strings.md#check-catalogs-across-locales). Neither `screenplay` nor the MCP server runs it.
- `Write()` emits the canonical form: one entry per line, keys padded to the longest. It drops comments and blank lines, so don't round-trip a hand-commented file through it.
