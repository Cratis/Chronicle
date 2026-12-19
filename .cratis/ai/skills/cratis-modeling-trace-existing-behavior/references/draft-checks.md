<!-- cratis-ai-managed: skills/cratis-modeling-trace-existing-behavior/references/draft-checks.md -->
# Check and run a recovered draft

## Validate the draft

`cratis screenplay validate [PATH]` compiles a root `.play` file with its imports, or every `.play` file beneath a folder as one application, and lists every compiler diagnostic. Validate a recovered draft in its own folder, and only once a draft was actually written.

- `--executable`: also require the model to bind into an executable model; run it before hand-off. An `--authoring-only-constructs` draft cannot bind. It never writes files.
- `--target cratis` with `--executable`: add in-memory target admission; `--name <NAME>` sets the application name it uses. `--no-render-admission` skips target admission and checks only source and binding.
- `--check <SELECTION>`: structural completeness checks: `data-bindings`, `input-surfaces`, `field-origins`, `query-keys`, `event-consumers`, `navigation`, `personas`, `purposes`, `privilege`, `enum-pinning`, `all`, or diagnostic codes; repeat or comma-separate. Findings are warnings, not proof of runtime completeness.
- `--warnings-as-errors` (alias `--warnaserror`): fail on compiler and completeness warnings, for a gate.
- `--scope <Module[.Feature[.Slice]]>`: report source diagnostics for one part and its direct dependents, with whole-application counts kept separate.
- `--open-questions report|fail`: list the model's open questions, or fail while any remain.
- Gate file `screenplay.json`: supplies defaults for these values. `--print-gate` shows the effective gate and where each value came from without compiling; `--no-gate-file` ignores the file and uses only the command line. Gate policy and acceptance belong to `cratis-screenplay-accept-model`.

## Run it in a sandbox

`cratis run [PATH]` boots a `.play` file, or a folder searched recursively, in a throwaway local Stage sandbox (needs Docker). Use it to exercise a recovered draft with synthetic data after `cratis screenplay validate --executable` passes; a run that works is still evidence, not acceptance. The full sandbox workflow belongs to `cratis-stage-run-sandbox`.

- **Engine:** `--engine semantic|eventmodel` picks the Stage runtime; choose `eventmodel` only as an explicit fallback when the semantic engine cannot run the draft. `--tag <TAG>` pins the Stage image instead of the one this CLI renders with.
- **Seed data:** `--sample-data [PACK]` seeds user-authored sample data into the disposable sandbox; without `PACK` it uses the profile bindings and the active pack. Keep it synthetic.
- **Configuration:** `--stage-setting KEY=VALUE` (repeatable, colon-separated keys without the Stage prefix, never secrets) sets Stage configuration. `-e <NAME>` picks the environment whose identity-provider and mail values apply. `--package-set <FILE>` names approved custom UI packages and `--packages <FOLDER>` where they are; only those folders are mounted, read-only.
- **Ports and images:** `--port` and `--workbench-port` publish the Stage API and Chronicle Workbench; `--auth-port` and `--lobby-port` publish AuthProxy and the onboarding lobby when the model declares authentication or onboarding; `--authproxy-tag` and `--ante-tag` pin those images. `--allow-remote` publishes the unauthenticated sandbox on all IPv4 interfaces instead of loopback: an explicit local choice, not authentication.
- **Lifecycle:** `--detach` waits until the Stage is ready, prints its addresses and leaves it running; stop it with `cratis stop`. `--timeout <SECONDS>` bounds the readiness wait. `--verbose` streams container output instead of startup progress.
