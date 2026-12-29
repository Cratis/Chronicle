---
name: cratis-platform-upgrade-application
description: Use when moving an existing Cratis application to newer Cratis packages, tools or images, pinning Cratis package and image versions before a first production deployment, planning or reviewing a Cratis dependency upgrade (which package versions pair, and the order of the steps), or when a build or run breaks after such an update. Not for the codemods and the renderer and CSS migration of a Components major (the matching Components migration profile), upgrading the Chronicle kernel itself (`cratis-chronicle-deploy-kernel`) or scaffolding a new application (`cratis-platform-start-application`).
---
<!-- cratis-ai-managed: skills/cratis-platform-upgrade-application/SKILL.md -->

# Move an application to newer Cratis packages, tools and images

## Contents

- How Cratis versions relate
- Default path
- What kind of change a step is
- Product-specific steps
- When a build or run breaks after an update
- Keep it current
- Avoid
- References

Read `references/<language>.md` for the application's backend (`.csproj` → csharp, `build.gradle.kts` with `*.kt` → kotlin, with `*.java` → java, Node server `package.json` → typescript); only the project's languages are installed. `references/typescript.md` also covers the `@cratis/*` packages of a React frontend.

## How Cratis versions relate

- **Each product has its own version line.** Arc, Chronicle, Fundamentals, Components, Specifications, AuthProxy, the CLI and the templates are numbered independently. Equal numbers across products mean nothing, and unequal numbers are not a mismatch.
- **Packages of one product move together.** All packages published by one product carry that product's release number: keep them on one version. A shared name prefix does not make packages one product. Arc publishes its NuGet packages and its frontend npm packages under the same number; Arc for Node and Arc for the JVM are separate products, each with its own number. Kotlin and Java are not two release lines: both use the same Arc Gradle plugin and the same `io.cratis:cratis` dependency.
- **Arc and Chronicle on .NET are paired by the `Cratis` package.** It brings an Arc release and a Chronicle client that fit each other. Default to that pair. Any other Arc and Chronicle combination is unverified, not known to work or to fail.
- **The .NET Chronicle client has the kernel's version number.** Each kernel build is verified to serve the contracts of earlier minors of its major, within the compatibility range that major declares. A client newer than the kernel is not certified by that verification, and across a major nothing is guaranteed. None of this exempts a pair at run time: the client asks the kernel to compare contracts when it connects, by default, and an incompatible pair is refused.
- **Other Chronicle clients (TypeScript, Kotlin and Java, Elixir) have their own numbers.** A client's major says nothing about the kernel major. There is no table that pairs client releases with kernels: client and kernel compare contracts at run time, and an incompatible pair is refused. Where the refusal shows depends on the client: most fail the connection, the Elixir client connects and then rejects the append.
- **Frontend packages float unless locked.** A scaffold writes caret ranges for `@cratis/*`, so an install without a lockfile moves within the major. `@cratis/components` declares the Arc range and the React major it accepts as peer dependencies.
- **A scaffold is not pinned until you check it.** The `cratis` scaffold floats majors in `Directory.Packages.props` (`Cratis` `25.*`); other .NET scaffolds resolve concrete versions unless a step failed: inspect `.csproj` and `Directory.Packages.props`. A Kotlin or Java scaffold asks for the latest release, which Gradle resolves and then reuses from its cache for a while, until you pin plugin and dependency.

## Default path

Work on a branch. Names and paths are illustrative.

1. **Baseline.** Make build, specs and the application's smoke check pass on the current versions, and record the versions in use: Cratis packages, kernel image, AuthProxy image, CLI.
2. **Plan every boundary.** For each product, list the majors between the current and the target version and read that product's upgrade notes for each one, in order. Read the release notes too when only a minor changes: a default can change inside a major. Classify each step with the table below before changing anything. Migration guidance for a major is not installed by default: run `cratis ai migrations list` in the repository root, and for each boundary it offers a `cratis/migrate/<product>-<from>-to-<to>` profile for, install it before the first step with `cratis ai migrations add <id>`. It joins the current profiles; remove it with `cratis ai migrations remove <id>` when the upgrade is merged. Where no profile matches a boundary, the product's upgrade notes are the source.
3. **Decide the kernel order.** If the change raises the .NET Chronicle client, no environment may run a kernel older than that client: within a major, upgrade the kernel first; across a major, move kernel and clients together unless the upgrade notes state that the boundary keeps the wire contract. For any other client, test the new client release against the kernel version each environment runs. The kernel upgrade itself is `cratis-chronicle-deploy-kernel`, `references/upgrade-and-recovery.md`.
4. **Do the steps that come before the bump.** Some product-specific steps (next section) run on the current release. Entered from the major directly before it, a Components major starts with an import migration that is applied and verified while the old package is still installed. On a direct jump across more than one major the migrator does not run on the old package: make the preparatory import edits by hand, and run the migrator only after the target is installed. Do these, repeat the baseline checks and keep the result as a checkpoint: source, manifest and lockfile together.
5. **Raise every Cratis package in one change.** Backend: all packages of each product to one release, with `Cratis` deciding the Arc and Chronicle pair on .NET. Frontend: every `@cratis/*` package, in releases whose declared peer ranges accept each other, then install and commit the lockfile. Details are in the language reference.
6. **Rebuild the backend and regenerate the proxies.** Run the generation the backend is configured with; do not assume a build did it. A .NET build generates only when the project sets a proxy output path and generation is not switched off. A Gradle build generates only when proxy generation is enabled and an output directory is configured. A Node backend runs its generation script as a step of its own. Fix callers, never generated files.
7. **Apply the remaining product-specific steps** for each boundary you listed, **then build the frontend.** A frontend that crossed a Components major is not expected to build before its provider, stylesheet and source changes for the target release are in. Type-check and build against the regenerated proxies.
8. **Verify.** Run the specs. Start the application against the local kernel and run its smoke check: one command, the event it appends, the read model, and the screen that shows it.
9. **Gate the deployment.** Before the new application version meets a deployed kernel, check it with `cratis chronicle check-release` (`cratis-chronicle-cli-operations`, `references/recovery-and-comparison.md`). Deploy with pinned package versions, the committed lockfile and a pinned kernel image.
10. **Update the tools.** Update the `cratis` CLI the way it was installed: `cratis update` upgrades a .NET tool and a Homebrew installation on macOS; on Linux, upgrade a Homebrew installation with Homebrew itself, and replace a native binary by installing the .NET tool. Then run `cratis ai update` in the repository (`cratis-chronicle-cli-operations`, `references/project-tooling.md`). Newer templates change the next scaffold; they never change this application.

Alternatives:

- **One product at a time** wins when several products cross a major in the same upgrade: finish and verify one product before starting the next, so a failure has one cause. Within one product still raise all its packages together.
- **Stay on the current major and take only minors** when a boundary needs work you cannot schedule now. Check the release notes for changed defaults all the same.

## What kind of change a step is

| Kind | What it touches | What it needs |
| --- | --- | --- |
| Compile-time | An API your code calls | Code edits. Crossing several majors, fix the accumulated errors against the target version and do not build at each intermediate one, unless a migration guide sets a checkpoint on the current or an intermediate release. When the guide documents a direct path across several majors, follow it |
| Changed default | Behaviour of unchanged code or configuration | A decision per default: adopt it, or set the previous value explicitly. Most fail nothing at build time, so read the notes; a few, such as Arc's read protection, do surface as a build or spec failure |
| Stored state | Data already written | A backup you have restored from, a rehearsal on a copy of the data, and every intermediate step in order: skipping a release does not skip its data change |
| Wire | The contract between kernel and clients | Kernel and clients moved in the stated order |
| Cluster | Kernel nodes of two versions in one cluster | Nodes replaced one at a time only when the kernel's upgrade notes confirm that the two releases can share a cluster; otherwise every node stopped, then all started on the new version |
| Configuration | Settings, endpoints, deployment | Settings edited in every environment |

Compile-time and changed-default steps belong to the application. Stored-state, wire and cluster steps belong to the kernel upgrade; this skill only schedules them.

## Product-specific steps

| Product | Where the steps are |
| --- | --- |
| Chronicle kernel: order, backup, rollout, majors | `cratis-chronicle-deploy-kernel`, `references/upgrade-and-recovery.md` |
| Chronicle kernel that holds unique constraint claims | `cratis-chronicle-constrain-append`, `references/operations.md` |
| Arc on .NET: defaults that changed | `references/csharp.md` in this skill |
| Arc or Components across a major | The matching `cratis/migrate/<product>-<from>-to-<to>` profile, installed as in step 2 |
| Specifications across a major | `cratis-specifications-isolate-behavior`, `references/csharp-running.md` |
| AuthProxy | Read both its upgrade notes and the release notes of every version you cross: a change to what an unchanged configuration does can be described in only one of them. Settings are in `cratis-authproxy-configure` |

Arc's upgrade notes describe the C# host. For a Kotlin, Java, TypeScript or Go backend, establish from that backend's own reference which behaviour applies; never copy a .NET registration or setting to another host.

## When a build or run breaks after an update

| Symptom | Likely cause | Do |
| --- | --- | --- |
| Restore reports a package downgrade or a version conflict | One package of a product was raised alone, or a pin on a Chronicle package is below what another package in the graph requires | Put all packages of the product on one release; raise or remove the pin, since a pin cannot lower a required dependency |
| Install warns about unmet peer dependencies | `@cratis/components` and the Arc, Fundamentals or React packages are out of step, or a Components renderer adapter is not on exactly the version of `@cratis/components` | Select releases whose declared peer ranges accept each other (`references/typescript.md`); the newest Arc can be above what the Components release accepts |
| Frontend type errors in files that import generated proxies | Proxies are stale, or their shape changed with the new Arc | Run the backend's proxy generation (step 6), then fix the callers |
| The application cannot connect to the kernel, or an append is rejected, with an incompatibility error | Client and kernel are on contracts that do not fit | Compare client and kernel versions; apply the kernel order in step 3 |
| The local run fails though no code changed | The scaffold's compose file runs `cratis/chronicle:latest-development` and pulls it on every start, so the local kernel moves while the packages stay pinned | Raise the Cratis packages to a release that fits the pulled kernel, or replace the tag with the development image of the kernel version you deploy (`<version>-development`) |
| Requests that worked now return 401, or discovery returns 401 or 404, outside development | Arc's secure defaults | `references/csharp.md`, "Secure defaults" |
| A command that takes a read model is refused at startup, at first use or when another change raced it | Read protection is enforced by default | `references/csharp.md`, "Read protection" |
| A Kotlin or Java build changed overnight | The build still resolves the latest release | `references/kotlin.md` or `references/java.md` |

If the cause is not here, compare the baseline versions from step 1 with what is installed now, then follow `cratis-platform-diagnose-slice` for a missing or stale outcome.

## Keep it current

Small, frequent upgrades cross one boundary at a time. Automate them:

- A scheduled job raises every Cratis package to the newest set of releases whose declared dependencies and peer ranges accept each other, product by product, never one package of a product alone and never each package to its own latest.
- Restore and build are the gate; add the specs when they are fast enough. A failed gate stops the change before it is committed.
- The job never crosses a major on its own when the application needs code or configuration changes for it; cap the major and upgrade it deliberately.
- Kernel and AuthProxy images are upgraded by a person or a reviewed change, never by a floating tag.

## Avoid

- Raising one Cratis package alone, or one package of a product ahead of the others.
- Choosing versions so that numbers look aligned across products.
- Deploying a .NET Chronicle client that is newer than the kernel it meets, or any other client untested against that kernel.
- Floating versions in a shared environment: `latest` image tags, caret ranges without a lockfile, `latest.release` in Gradle.
- Building at every intermediate major to fix compile errors when no migration guide asks for that checkpoint.
- Raising a package before the migration step that must run on the old release.
- Skipping the upgrade notes of a major you only pass through.
- Editing generated proxies to make the frontend compile.
- Switching a deployed host to the development environment to get old defaults back.

## References

- `references/csharp.md`: read when the backend is .NET — supported runtimes, keeping versions in one place, and the Arc defaults that changed.
- `references/typescript.md`: read when the application has a React frontend or a Node backend — ranges, lockfile, peer dependencies and the Chronicle client's own version line.
- `references/kotlin.md`: read when the backend is Kotlin — replacing the floating versions and upgrading the plugin and the dependency together.
- `references/java.md`: read when the backend is Java — the same for a Java project.
