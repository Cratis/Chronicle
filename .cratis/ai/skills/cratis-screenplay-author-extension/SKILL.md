---
name: cratis-screenplay-author-extension
description: Use when a maintainer needs to create a reusable Screenplay extension package with an ability contract and backend. Not for consuming an existing provider in a translation slice (use cratis-screenplay-model-translation).
compatibility: Requires the Cratis CLI, Bash and the SDK for the selected backend.
---
<!-- cratis-ai-managed: skills/cratis-screenplay-author-extension/SKILL.md -->

# Build and check a backend ability

Use a package when several applications need the same integration contract. Package the greeting capability, not the business policy that decides when to greet. Choose `--kind package --component react` instead of `--backend csharp` when shipping only React components in npm.

1. From the parent of a new package directory, scaffold the C# backend (.NET 10 SDK for this template):

   ```sh
   cratis extension new -n LibraryGreeting --backend csharp --no-prompts
   cd LibraryGreeting
   ```

2. Read `contract.play` first. The scaffold declares `setting greeting public` and `ability Greet safe`, with `name String` input and a returned `message String`. Never put credentials in the public greeting setting. Stage rejects packages whose `requires stage` excludes the target, and the scaffold can declare such a range. Before building, follow [the Stage candidate procedure](references/stage-candidate.md) to correct the requirement for the test host without claiming untested compatibility.
3. Keep `src/backend-csharp/LibraryGreeting/Program.cs` and the contract in agreement. The sample registers `Greet` with `EffectClass.Safe`; `Greeter.Greet` takes the resolved greeting and JSON input. For `{"name":"Aster"}` and no setting it returns the message `Hello, Aster!`. A blank name yields `NotSent` because no effect occurred. Don't reuse that outcome for a side effect whose completion is unknown. Change the contract, registration, handler and specifications together when replacing this sample.
4. From the package root, run the generated specifications, build the backend and lay out the files exactly as they ship. Treat `backend/` and `dist/extension/` as build outputs: packaging replaces `dist/extension/`, so keep hand-edited files in source.

   ```sh
   bash scripts/test.sh
   bash scripts/build.sh
   bash scripts/package.sh
   ```

   The package should contain `contract.play` (with its manifest), declared assets and the backend assembly. For inspection without a running backend, choose `cratis extension verify dist/extension`; this is not readiness proof.
5. Start a dedicated test backend with `STAGE_EXTENSION_LISTEN=127.0.0.1:50051 dotnet dist/extension/backend/LibraryGreeting.dll`. Run `cratis extension verify dist/extension --strict --backend http://127.0.0.1:50051` and require all applicable checks to pass. `EXTV020` means the declared backend is missing: compare its path and filename with the packaged assembly. Never point verification at a backend attached to Stage: the `Describe` call replaces its host session. A skipped handshake (`EXTV070`) fails strict verification. Stop the test backend. The handshake does not invoke abilities or prove Stage package admission. Packaging and verification do not publish anything.
6. Use [the Stage candidate procedure](references/stage-candidate.md) to pin the rebuilt package in a test model and prove admission and invocation before using it.

When adding a released package to a model, [consume it from a reviewed lock](references/consume.md).
