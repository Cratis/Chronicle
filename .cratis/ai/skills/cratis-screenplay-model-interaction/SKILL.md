---
name: cratis-screenplay-model-interaction
description: Use when a modeler needs to bind a Screenplay form or screen to an operation, navigation destination or performer-specific action. Not for wiring an accepted interaction in React (use cratis-arc-react-bind-slice).
compatibility: Requires the Screenplay CLI.
---
<!-- cratis-ai-managed: skills/cratis-screenplay-model-interaction/SKILL.md -->

# Bind the Add author form and authors list

Use the command and observable query from [declaring the Authors slice](../cratis-screenplay-declare-slice/SKILL.md). In the existing `model/Authors/registration.play`, insert the form directly under `module Library`. Insert each `screen` block inside the existing slice that owns its command or query, alongside those declarations. The headers below show placement; do not redeclare the slices in another file.

1. Bind the form to `RegisterAuthor` and label the editable name. Do not add an `id` field. The AddAuthor dialog (`cratis-components-submit-form` skill in `cratis/components`) initializes the generated command with a fresh ID.
2. Make Add a screen action: it does not require a selected row. Navigate to Authors only after successful submission.
3. Bind the list to `AllAuthors` so the screen uses the modeled collection instead of a second local list.

```play
module Library
  form AddAuthorForm for RegisterAuthor
    field name label "Name"
  feature Authors
    slice StateChange RegisterAuthor
      screen AddAuthor
        action RegisterAuthor for screen
          label "Add"
          navigate to Authors
    slice StateView ListAuthors
      screen Authors
        data Author[] via query AllAuthors
        title "Authors"
        toolbar authorActions
          item addAuthor navigate to AddAuthor
            label "Add author"
```

From the directory containing `model`, run `screenplay export model --format ui --output screens.json`. In `screens.json`, verify the Authors screen title, the toolbar item's `AddAuthor` destination, the Add action's `RegisterAuthor` command and `Authors` destination, and the live `AllAuthors` data binding. Check the form separately in `registration.play`: `form AddAuthorForm for RegisterAuthor` binds the editable name; a screen export alone need not contain the form declaration.

Choose a row gesture when the action is to inspect a specific record. Bind the screen's collection with `data Author[] via query AllAuthors`. Put the interaction on the table displaying that collection, not at screen level. With an existing `AuthorDetails` screen whose input is `authorId`, pass the activated row's key explicitly:

```play
screen Authors
  data Author[] via query AllAuthors
  table AuthorRows
    column name
    on double click
      navigate to AuthorDetails
        with authorId from item.id
```

For an action `for item`, explicit bindings win, then compatible case-sensitive field names. A required non-generated scalar identifier may use a single key of the same nominal concept. Two UUIDs are not interchangeable just because they share a primitive. Where several collections could supply the subject, narrow to one displayed table or bind explicitly. Never choose the first row to resolve ambiguity.

If the command returns `registeredAuthorId`, pass it to the destination with `with authorId from registeredAuthorId` under the `navigate to AuthorDetails` action. Put the navigation in the form's `on submit` block. If the interaction issues the command directly with `execute <Command>`, put the navigation in its `on success` block. Use the bare returned name, not `$response.registeredAuthorId`, and check that the target renderer binds it. A failed submission has no returned value; do not read an old selection as a substitute.

For conditional actions, the first matching `when` wins. An `otherwise` branch is not a way to run a row action with no row. A change handler should act on the changed item, not the previous selection. A visibility guard is never the command's authorization policy.

For a template, a performer-backed query or a renderer discrepancy, [check composition and provider boundaries](references/shell-and-data.md). For a C# attachment, see [snapshot and live performer bodies](references/csharp-performers.md).

For a decision that generates an identifier, attaches code, or compares time-sensitive inputs, [choose the command contract](references/decision-inputs.md) before you bind the form.

Choose a shared [module gate](references/shell-and-data.md#gate-a-module-preview) when the feature is a preview. Keep permissions separate.

For locale-dependent text, [write companion strings](references/localized-strings.md).

For an opt-in Scene web form that collects query arguments, [wire the TypeScript host](references/typescript.md). The component is not portable Screenplay form syntax; on other targets bind the actual query through the host's own form.

## When it goes off the usual path

- **Submission is refused:** keep the registration screen open and show the command's outcome. Navigate to Authors only on success.
- **A gesture is in the UI export but does nothing:** check renderer support and record the gap. An exported interaction is not a working target interaction.

Use `cratis-arc-react-bind-slice` (in `cratis/arc/react`) to implement the accepted interaction.
