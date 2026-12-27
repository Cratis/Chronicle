---
name: cratis-screenplay-author-extension
description: Use when implementing the backend handler for a Screenplay system ability (effect class, outcomes and reconciliation), creating or publishing a reusable extension package, or when pointing a model's system at a package and locking, restoring or updating it. Not for an integration only one application needs (declare the system's abilities in the model), nor for modeling the workflows or translations that use an ability (use cratis-screenplay-model-automation or cratis-screenplay-model-translation).
compatibility: Requires the Cratis CLI and Bash; a backend needs the toolchain of its language (.NET, Node.js, a JVM or Go).
---
<!-- cratis-ai-managed: skills/cratis-screenplay-author-extension/SKILL.md -->

# Author a Screenplay extension package

## Contents

- What an extension is
- When to use it
- Default path
- Runtime behaviour the package must honour
- Capability catalog
- Rules and pitfalls

## What an extension is

An extension package contributes a system's abilities, triggers, settings and screen components to any model that names it. It holds:

- `contract.play`: the manifest and every contribution. It is the only part the Screenplay compiler reads.
- An optional backend: a process that realizes abilities and inbound HTTP routes over Stage's gRPC extension protocol, and calls Stage back (host services) for settings, secrets, triggers, answers, logs and metrics.
- An optional frontend: React or mount components that a screen places; `screenplay` components are templates the renderer draws.
- Assets (icon, marketplace images) and static HTML placeholders that design tools draw instead of a live component.

Bind `system <Name>` with `extension "<reference>"` to get the contract's abilities and triggers (`<System>.<Trigger>`); copy nothing into the model. An `extension` is an OCI artifact (contract at `/extension/contract.play`, optional backend and frontend). An npm `package` provides frontend components only.

Stage loads only what `screenplay.lock` pins and admits it (digest, contract hash, signature, allow-list, requirements). It starts the backend when first needed in the execution tier the deployment configures, checks it against the contract at the handshake, and serves the frontend from the package.

## When to use it

- Several applications need the same integration: package the capability (book a pickup, send a message), not the business policy that decides when to use it.
- Only one application needs it: declare `system` with `ability` lines in the model, optionally with an `implementation`, instead of a package.
- Only a reusable widget: an npm `package` with `react` or `mount` components and no backend.
- Mapping outside observations into local facts is modeling, not packaging (`cratis-screenplay-model-translation`).

## Default path

Names below are illustrative. This path builds a package with a backend and one React component. For a backend-only package, leave out `--frontend`, the `component` and `frontend` lines and `--run-frontend`.

1. Scaffold the package and enter its folder:
   `cratis extension new -n ParcelCarrier --backend <csharp|typescript|kotlin|go> --frontend react --publisher <namespace>`.
   This creates `contract.play`, assets, placeholders, sources, scripts and `.extensionignore`. Its `Dockerfile` packages `dist/extension` for distribution; it does not run the backend.
2. Write the contract first and keep it the single source of truth:

   ```screenplay excerpt
   extension ParcelCarrier
     display name "Parcel carrier"
     description "Books parcel pickups and reports deliveries"
     icon "assets/icon.svg"
     image "assets/marketplace.svg"
       caption "Parcel pickup and tracking"
     requires platform web
     setting apiKey secret
     setting region
     setting brandColor public
     ability BookPickup idempotent
       parcelId String
       returns
         trackingNumber String
       outcome NoCapacity
     trigger ParcelDelivered
       trackingNumber String
     component TrackingWidget
       kind react
       platform web
       placeholder "placeholders/TrackingWidget.html"
       property trackingNumber String
       raises refreshed
         status String
       invokes BookPickup
     frontend "frontend/index.js"
   ```

   Keep the `backend runtime … assembly "…"` line the scaffold writes for your language (see Setup in your language reference). Change the scaffold's `requires stage "<range>"` so it admits the Stage release you target; otherwise Stage refuses the package (`RequirementsNotMet`).
3. Implement the backend so it realizes exactly what the contract declares. It must use the same extension name, the package version, every ability with its effect class and outcome names, every trigger, setting and secret, and its HTTP routes. Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir); only the project's languages are installed.
4. Replace the sample component and rename its placeholder to the contract path. Export only the declared components under their contract names (see Frontend components). Remove unused files from packaged asset and placeholder folders; the verifier rejects undeclared files.
5. From the package root run `bash scripts/test.sh`, `bash scripts/build.sh` and `bash scripts/package.sh`. `dist/extension/` and `backend/` are build output, so keep edits in sources.
6. Run `cratis extension verify dist/extension`. Then start a dedicated test backend (`STAGE_EXTENSION_LISTEN=127.0.0.1:50051` plus the backend's start command) and run `cratis extension verify dist/extension --backend http://127.0.0.1:50051 --run-frontend --strict -o json`. `--run-frontend` executes the package's frontend code under Node.js, which is right for your own package. Under `--strict` a skipped check fails, so require exit `0`.
7. Publish with `bash scripts/publish.sh <version>` (builds, packages, pushes the OCI image) and sign the pushed digest with a cosign key (see Signing in [lock, signing and trust](references/lock-and-trust.md)). Publish a `package` kind to npm.
8. Prove it in a model before release: follow [prove a package in Stage](references/stage-candidate.md). It configures the execution tier (a Container tier needs a separate runnable backend image), then proves admission, activation, an invocation, webhooks and trigger resumption. To consume a released package, follow [consume a package](references/consume.md).

## Runtime behaviour the package must honour

- **Effect classes.** `safe` (no external effect) is retried freely. `idempotent` is retried with the same idempotency key, and the backend must pass that key to the outside system. `once` is never retried after an unknown outcome: the invocation stops for reconciliation. `once` is the default.
- **Answer honestly.** *returned* (optionally with a declared outcome) when done; *accepted* when the answer comes later; *not sent* only when the call certainly never reached the outside system (retried even for `once`); otherwise *failed*, with "effect ruled out" only when the effect cannot have happened. An exception, timeout or dropped connection counts as "may have happened".
- **Per attempt** the backend gets tenant, system, invocation id, idempotency key (the same on every attempt), attempt number (from 1), deadline (also the gRPC deadline), causation, W3C traceparent, the input JSON and host services.
- **Handshake.** Stage calls `Describe` first. It refuses a backend that speaks another protocol major, or that lacks any contract ability under the same name and contract major with the same effect class and outcome names. Leave the contract major at its default. Stage does not compare triggers, settings or routes there. A refused invocation is *not sent*, which is safe to retry, and the handshake is retried on the next attempt. Stage accepts abilities the contract does not declare, but `cratis extension verify --backend` fails them (`EXTV070`).
- **Settings.** A `public` setting may reach a browser. A setting with no modifier stays with the backend. A `secret` reaches only the backend, through the host's secret call.
- **Activation and tiers.** `on demand` (stops after an idle timeout) unless the contract or the system says `always`. Tiers: no backend → None; `go`/`native` → Native; `dotnet`/`node`/`jvm` → SharedHost when the deployment trusts the package to share a host, otherwise Container; any other runtime → Container. A Container backend needs an image configured for the system; the published package is not runnable. A started backend reads `STAGE_EXTENSION_LISTEN` (host:port), `STAGE_EXTENSION_SYSTEM` and `STAGE_EXTENSION_PACKAGE_DIGEST`.
- **Triggers.** A backend raises a trigger through the host services of an ability call. It resumes workflow runs waiting for `<System>.<Trigger>` about the same correlation key, starts no reactions and is not remembered; passing a correlation key is C#-only. Deduplicate before raising.
- **Answers later.** For an ability marked `answers later`, return *accepted*, keep the invocation id, and answer later through host services with the outlet and a payload. Unanswered invocations leave through `expired`.
- **Inbound HTTP.** `/extensions/<System>/<path>` reaches the backend by declared route prefix. GET, HEAD and OPTIONS pass through. POST, PUT, PATCH and DELETE are stored and answered `202` before the backend sees them, then delivered at least once; the backend's answer goes to the delivery ledger, not the sender. Answer `401` to an invalid signature to reject it for good. SDK route handlers get no host services, so cannot raise triggers.
- **Telemetry.** Log and record metrics through host services; traces continue through `traceparent`. Redact secrets and personal data.
- **Where Stage performs invocations.** Workflow actions (`next`, outcome name, `failed`, `expired`), state-machine entries and components placed on screens. A reaction branch that invokes an ability is refused (`STAGE-ESM-016`), as is an action or state entry invoking an ability the runtime cannot run, such as inputs it cannot compose (`STAGE-LIFECYCLE-010`).
- **Browser calls.** Where Stage exposes the component endpoints, a placed component may invoke only listed abilities, for a signed-in person who passes the screen's policy. If the wait ends before settlement, Stage answers `202` (`Pending`) with the invocation identity. Only public settings reach the browser.

Exact statuses, retries, limits, forwarded headers, refusal codes and telemetry names are in [runtime details](references/runtime-details.md).

## Capability catalog

### Contract (`contract.play`)

- `extension <Name>`: exactly one per file.
- `display name "<text>"`, `description "<text>"`, `icon "<path>"`: always; required (`PLAY0999` when missing).
- `image "<path>"` with an optional child `caption "<text>"`: marketplace images, when the package is listed. Repeatable; png, jpg, webp or svg.
- `requires stage "<range>"`: Stage releases the package supports; enforced at admission.
- `requires screenplay "<range>"`: supported Screenplay releases; checked by verify and Stage.
- `requires platform web|ios|android|desktop`: advertise supported platforms.
- `requires runtime <name> <version>`: declare a runtime dependency; this is not how Stage selects the backend tier.
- `activation always | on demand [idle after <n> seconds|minutes|hours|days]`: `always` when the backend must keep running between calls; `idle after` to change how long an idle backend lives. A system's own line overrides it.
- `setting <name> [public | secret]`: `secret` for credentials, `public` only for what a browser component may see, no modifier for backend-only configuration. Both modifiers is `PLAY1103`.
- `ability <Name> [safe | idempotent | once]`: one per operation, effect class by retry safety. Typed inputs, `returns` (at least one field), `outcome <Name>` for each result a workflow branches on (no payload; not `next`, `refused`, `failed`, `returned` or `expired`), `answers later` when the outside answer is asynchronous, and `description`. Same grammar as a model's ability. Contract types resolve in the model's scope, so the model must declare any concept a contract uses.
- `trigger <Name>` with typed payload lines: when the outside system reports something a workflow waits for.
- `component <Name>`: declare a widget a screen places.
- `kind react|mount|screenplay`: React, framework-neutral browser mount, or renderer template (`PLAY1100`).
- `platform <name> ...`: list the component's supported platforms (`PLAY1101`).
- `placeholder "<path>"`: static preview; required for react and mount (`PLAY1102`).
- `property <name> <Type>`: typed input to a component.
- `raises <signal>` with typed fields: notify the placement's interaction.
- `invokes <Ability>`: allow a browser call to a declared ability (`PLAY1104`).
- `backend runtime <dotnet|node|jvm|go|native|…> <version> assembly "<file>"`: when the package realizes abilities, triggers or routes; omit it for a frontend-only package.
- `frontend "<path>"`: the frontend entry module, when it has react or mount components.
- Duplicate names, ignoring case, are `PLAY1105`; any other line is `PLAY0998`.
- Placeholder: static HTML only. No script, no event attributes, no `javascript:` URLs, no external references (inline styles, `data:` images), at most 256 KB (`PLAY1113`).

### Model side

- `extension "<reference>" [version <range>]` under `system`: binds the system to a package. No version means latest. `2` means latest 2.x, `2.3` latest 2.3.x, `2.3.1` exact, `"^2.3"` and `"~2.3"` are ranges. A system with an extension declares no abilities of its own (`PLAY1106`).
- Reference forms: catalog `"owner/name"` (resolves to `ghcr.io/owner/extension-name`), full OCI `"host/repo"` for another registry, and `"npm:@scope/name"` for frontend-only packages.
- `secret <Name>` (top level, optional `description`) with `setting <name> [in <Rehearsal>] from secret <Name>`: for contract secrets. `setting <name> [in <Rehearsal>] = <value>`: a fixed non-secret value. A rehearsal without its own value calls the live system with production's ([consume](references/consume.md#settings-in-a-rehearsal); `PLAY1219`). Unmapped settings use `systems.<System>.<setting>`. Mapping errors: `PLAY0990`–`PLAY0997`.
- `activation …` on the system: overrides the package's activation for this application.
- `component <System>.<Component> <name>` on a screen places it, with `property` for inputs, `on <signal>` and `with <input> from signal.<value>`, checked as `PLAY1114`–`PLAY1117`. When `<signal>` is a signal the component's contract declares, `on <signal>` runs when the placed component raises it; it never starts an application trigger of the same name, and an application trigger never runs it. Any other name stays an application trigger. An unsupported `ui profile` platform is warning `PLAY1118`.
- `<System>.<Trigger>` is what a workflow waits for.
- Provider compatibility: a replacement provider must offer the same abilities, triggers, components, properties and signals with the same shapes, and may offer more. A trigger that a use relies on but the new provider lacks is `PLAY1112`.

### Lock, cache and trust

Format, diagnostics, refusals, the signing command and credential keys are in [lock, signing and trust](references/lock-and-trust.md).

- `screenplay.lock`: written by restore and update, committed, never edited; pins each reference's release, digest, contract hash and publisher. Unpinned, unrestored or stale states are `PLAY1107`–`PLAY1111`.
- Contract lookup: the vendored `extensions/` folder beside the lock, then the user cache (`SCREENPLAY_EXTENSION_CACHE`).
- `.cratis/extensions.json`: the committed publisher allow-list (publisher, key fingerprint, reference patterns). CI and agents fail `Unallowed` instead of approving.
- Signing: when publishing to OCI, a key-based cosign signature carrying `publisher` and `key`; keyless is not trusted. npm uses the registry's signature.
- Registry credentials: `cratis config set extensions.registry.<host>.…` with `--secret`, never in the model or the lock.

### Command line

See [extension commands](references/cli.md) for detailed options, checks and exit codes.

- `cratis extension new`: once, to start a package (`--kind package` with `--component react|mount` for an npm widget).
- `cratis extension verify [TARGET]`: before every publish and in CI. TARGET is a package folder, its `contract.play`, or a package reference. `--baseline <FOLDER>` when releasing a new version, `--backend` and `--run-frontend` to run the handshake and the frontend check, `--strict` for release gates.
- `.extensionignore`: what the package does not ship.
- `cratis extension restore`: after adding or changing a reference; `--locked` in CI.
- `cratis extension update [SYSTEM]`: to move to newer releases in range; `--dry-run` first.
- `cratis extension vendor <destination>`: for air-gapped deployments or a mirror.
- `screenplay restore`: compile-only contract restore from a local directory.
- `cratis run ./model -e <env>`: runs the model folder. It exits `5` when a reference is not locked, a publisher is not allowed, or a setting or secret is missing, and with restore's code when restoring a missing package fails.

### Backend SDK concepts

The same in every SDK; exact names, and what an SDK lacks, are in your language reference (see Backend API).

- Extension builder: created with the extension name and the package version. Register each ability (name, effect class, handler, outcome names, contract major), each trigger, setting and secret (optionally required), and HTTP route prefixes with handlers. Serve on `STAGE_EXTENSION_LISTEN`.
- Outcomes: returned (output JSON, optional outcome name), accepted, not sent (reason), failed (reason, effect ruled out). A thrown or returned error becomes failed with the effect not ruled out.
- Host services: setting, secret (reading one through the other is an error), raise a trigger, answer, log (trace to critical, with attributes), counter, histogram. A host-service failure surfaces as the SDK's error.
- HTTP call: method, path below the mount, raw query, headers and raw body; the reply has status, body and headers.
- C#-only: the webhook signature helper (HMAC-SHA256, lowercase hex, optional `sha256=` prefix, optional signed timestamp with tolerance), a trigger's correlation key, and the delivery identity and attempt on an HTTP call.
- Python and other languages with no SDK: implement the `ExtensionBackend` gRPC service (`Describe`, `Invoke`, `HandleHttp`, `Health`) and call `StageHost` through the protocol instead; see [the protocol without an SDK](references/protocol.md).

### Frontend components

Use the browser SDK `@cratis/scene.extensions`; see [frontend components](references/frontend-components.md).

- Registration: export each component from the `frontend` entry under its contract name, wrapped as `react` (web only) or as a framework-neutral `mount` factory with update and unmount.
- Context: user, tenant, locale, theme, public settings and strings; invoke a listed ability, raise a declared signal, listen for a trigger. React components also get hooks for each.
- Composition: slot, context-provider and mounting helpers.
- Testing: a test context and the conformance checks, run in the package's specs; manifest validation helpers.

### Stage side

Both are in [prove a package in Stage](references/stage-candidate.md).

- Execution tiers and their configuration (container image, shared hosts, host-services endpoint): set before anything invokes the backend.
- Stage settings (including inbound retries and limits), admission refusals, and inspection endpoints for packages, backend activation, inbound deliveries (list and retry) and invocations: when proving or diagnosing.

## Rules and pitfalls

- Change the contract, the backend registration, the handlers and the specs together. The strict verify handshake catches a drift in name, version, abilities, triggers and settings; Stage's handshake catches one in ability names, contract majors, effect classes and outcomes. Neither checks HTTP routes, so cover them in specs.
- Never put a credential in a `public` setting, the model, the lock, a log attribute or a command line.
- A handshake does not invoke abilities, prove Stage admission or start the backend in its tier; prove those in Stage.
- Never edit lock hashes by hand, turn off signature requirements, or add a publisher to the allow-list just to make CI pass.
- Treat `skipped` as not verified. A report existing is not a pass; the exit code is.
