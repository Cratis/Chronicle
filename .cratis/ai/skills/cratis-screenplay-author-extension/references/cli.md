<!-- cratis-ai-managed: skills/cratis-screenplay-author-extension/references/cli.md -->
# Extension commands

Read this for the exact options, checks and exit codes of the extension commands. Rely on the exit code, never on a report existing.

## cratis extension new

- `-n|--name <NAME>`: give the package's PascalCase identifier without the wizard.
- `--kind extension|package`: use `package` for a frontend-only npm widget rather than an OCI extension.
- `--backend csharp|kotlin|go|typescript|none`: add a backend when the extension realizes abilities or routes.
- `--frontend react|mount|screenplay|none`: add browser code (`react` or `mount`, plus a `frontend` entry) or a renderer-owned `screenplay` component; omit for a backend-only integration.
- `--component react|mount`: select the component kind for an npm package.
- `--display-name <TEXT>`: override the human-facing name derived from the identifier.
- `--description <TEXT>`: set the manifest's summary on creation.
- `--publisher <NAME>`: set the actual OCI namespace or npm scope before publishing.
- `-o|--output <PATH>`: choose a destination other than the folder named for the package.
- `--template-path <PATH>`: use a local template folder instead of a template package.
- `--package <ID>`: choose a different template package.
- `--version <VERSION>`: select the template package release if the default is not the intended template.
- `--dry-run`: preview without writing.
- `--force`: write into a nonempty destination only when deliberate.
- `--no-prompts`: take options and defaults without asking, for automation.
- `--format table|json`: select JSON for automation.

Exit codes: 0 created, 1 failed, 2 invalid request or template.

## cratis extension verify

`cratis extension verify [TARGET]`. TARGET is a package folder, a `contract.play` file (its folder is verified) or a package reference.

- `--range`: which releases of a reference to check.
- `--baseline <FOLDER>`: compare with the previous release; `EXTV051` when something was removed.
- `--backend <origin>`: run the handshake against a dedicated test backend only; `Describe` replaces its host session.
- `--run-frontend`: run the frontend check under Node.js for trusted packages only. It executes package code and does not restrict network access.
- `--strict`: fail on warnings and skips. Without `--backend`, a package with a backend has a skipped backend check; without `--run-frontend`, a package with react or mount components has a skipped frontend check.

Checks: contract, manifest, contents (`EXTV020` backend missing, `EXTV021` no frontend, `EXTV022` undeclared file), placeholders, frontend (`EXTV060`), backend (`EXTV070`), digests (`EXTV040`/`EXTV041`) and compatibility (`EXTV050`). The backend check compares protocol major, name, package version when known (not for folders), abilities with their effect class (only when the contract states one), triggers, and settings with their secret flag. It also requires `Health` to report serving. It does not compare ability outcomes or contract majors, required settings or HTTP routes. Exit codes: 0 ok, 5 failed, 1 unresolved, 2 unreachable, 4 credentials.

## Packaging, restore, update and vendor

- `.extensionignore`: lists sources, specs and scripts that are not shipped (`src/`, `*.sln`, `**/Specs/`). `bin/`, `obj/`, `node_modules/`, `README*` and similar are always ignored.
- `cratis extension restore [--locked]`: pins unpinned references and fills the cache. Use `--locked` in CI; it never resolves.
- `cratis extension update [SYSTEM] [--dry-run] [--allow-incompatible]`: moves pins to the newest release in range, reports how each contract changed and every use it breaks. `--dry-run` reports without writing; `--allow-incompatible` writes the lock although uses break.
- `cratis extension vendor <FOLDER|oci://HOST/PREFIX>`: copies the pinned, verified packages and signatures for offline restore or a mirror.

Shared by verify, restore, update and vendor:

- `--root <PATH>`: choose the model root when not in it.
- `--source <FOLDER|oci://HOST/PREFIX>`: fetch from a vendor folder or mirror instead of the registry of origin.
- `-e|--environment <NAME>`: choose the environment supplying registry settings and credentials.
- `-o table|json`: select JSON for automation.

Restore, update and vendor exit codes: 0 ok, 1 not found, 2 unreachable, 4 credentials, 5 not locked, unallowed, unsigned, mismatched or incompatible.

- `screenplay restore`: restores contracts from a local directory without a network (see Offline and mirrors in [consume a package](consume.md)). Declarations of one extension reference must use the same version range: different ranges are reported at each declaration (`PLAY1108`) and restore exits `1` before resolving or writing anything. Omitting the range means `latest`.

## cratis run

`cratis run ./model -e <env>` runs the model folder that holds the lock; a single file is refused with exit `5`. Before starting Stage it exits `5` when a reference is not locked, a publisher is not allowed, or a setting or secret is missing. It restores packages the cache lacks; a failed restore exits with restore's code (`1` unresolvable, `2` unreachable, `4` credentials refused, otherwise `5`). `--stage-setting <Key>=<Value>` passes Stage configuration (key relative to `Stage`, never a secret). `--detach` is refused for models with extensions.
