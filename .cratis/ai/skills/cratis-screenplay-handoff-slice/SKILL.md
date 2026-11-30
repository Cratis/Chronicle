---
name: cratis-screenplay-handoff-slice
description: Use when a modeler needs to hand an accepted Screenplay slice, scoped export and target obligations to an implementer. Not for approving the model (use cratis-screenplay-accept-model).
compatibility: Requires the Screenplay CLI.
---
<!-- cratis-ai-managed: skills/cratis-screenplay-handoff-slice/SKILL.md -->

# Hand off an accepted slice

1. Start at the application root. Confirm [acceptance](../cratis-screenplay-accept-model/SKILL.md) of this revision and identify the target. The example hands off Library author registration.
2. Export the full model and the registration-only excerpt, then copy the top-level `revision` field from each JSON file. Label the values **full model** (`library.json`) and **registration excerpt** (`registration.json`). If an export is unavailable, leave its revision pending:

   ```sh
   screenplay export model --output library.json
   screenplay export model --scope Library.Authors.RegisterAuthor --output registration.json
   ```

3. For a slice-only handoff, give the reader `registration.json`, the accepted full-model revision, the excerpt revision and the accepted example addresses and outcomes. Check the excerpt for the definitions it references. An export keeps application-level declarations but does not bring in other slices; supply any needed definitions from separate scoped exports. Name cross-slice checks such as `Library.Authors.ListAuthors` separately from the registration contract. For a source renderer, supply the accepted sources and identity state, not just the excerpt. For extensions, include `screenplay.lock` and restore from it (see `cratis-screenplay-author-extension`). For consumers that preserve unfamiliar semantic-model additions without executing them, use [unknown-preserving admission](references/unknown-preserving-reader.md).
4. For a screen consumer, run `screenplay export model --format ui --output screens.json`. Use the full UI contract because `AddAuthor` navigates to `Authors` in the separate `ListAuthors` slice. Check both screens, the registration action’s destination, and the expected identities and routes. UI export can exit successfully without identities or routes when the model does not bind. Add the HTTP contract below for a client integrating over HTTP.
5. List the target checks for the implementer: Aster appears in the open list under the agreed ID; a blank name produces `Name is required` and no new row. Map each check to its accepted example. Leave execution pending.

Order implementation by [dependency waves](references/ordering.md). Where an upstream change crosses services, include the receiver's local acceptance witness, not just a producer trace.

## Hand off to an HTTP client

For a registration-only client, run `screenplay export model --scope Library.Authors.RegisterAuthor --format openapi --output api.json`. Omit `--scope` only when the client needs the full application contract. Under `paths`, locate the operations in scope. For each, include the HTTP method and path, `operationId`, and `x-screenplay-id` in the handoff.

With the default model conventions, the execution operation is `POST /api/library/authors/register-author` with ID `Library.Authors.RegisterAuthor.RegisterAuthor`. Validation appends `/validate` to that path and `.Validate` to that ID; both share the command's `x-screenplay-id`. A separate listing contract includes `GET /api/library/authors/list-authors/all-authors` with ID `Library.Authors.ListAuthors.AllAuthors` and its own artifact ID; it is not in the registration-only export. Copy the artifact IDs from the export. If it is unavailable, identify the fields to extract and leave their values pending.

The OpenAPI `x-screenplay-observable` marker identifies a live model query. Treat the exported IDs as model metadata. Arc's generated OpenAPI uses the host's endpoint names as `operationId` (for example, `ExecuteLibrary.Features.Authors.Registration.RegisterAuthor`), not the Screenplay operation IDs. Get `x-screenplay-id` from the Screenplay export, not Arc. Confirm the target host's method, path and operation ID against its own OpenAPI before writing client requests.

| Arc client intent | Request on the confirmed host route | Expected result |
|---|---|---|
| Validate `RegisterAuthor` | `POST <command-route>/validate` with the command JSON | Runs authorization and validation, not the handler; no registration is recorded, even for valid input. |
| Execute `RegisterAuthor` | `POST <command-route>` with the same JSON | Runs the handler when authorized and valid. Check the command result and the registration outcome. |
| Read one `AllAuthors` snapshot | `GET <query-route>?waitForFirstResult=true` without a stream header or upgrade | One JSON query result, not a subscription. For MongoDB `Observe()`, do not omit `waitForFirstResult=true`: a no-wait GET returns 202 with `isReady: false` and can leave a watcher running. |
| Follow `AllAuthors` live | `GET <query-route>` with `Accept: text/event-stream` | Keep the connection open for later results; the first streamed result alone does not verify live delivery. |

On the target, check that validation adds no row and execution puts the agreed ID in both the snapshot and open stream.

## When it goes off the usual path

- **The compiler accepts a feature that the renderer cannot deliver:** record the selected target and its specific admission diagnostic or behavior gap. Assign one owner and one target check per unrendered behavior. Don't weaken the accepted outcome or edit renderer-managed files to make the handoff look complete.

Use `cratis-stage-render-slice` in `cratis/stage` for rendering, and `cratis-platform-deliver-slice` in `cratis/application` to verify delivery.
