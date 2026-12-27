<!-- cratis-ai-managed: skills/cratis-platform-upgrade-application/references/typescript.md -->
# Upgrade `@cratis/*` packages in a frontend or a Node backend

## Contents

- Ranges and the lockfile
- Raise the packages
- Peer dependencies
- Crossing a Components major
- Node backend and Chronicle client
- Verify

Names and paths in examples are illustrative.

## Ranges and the lockfile

A scaffold writes caret ranges for every `@cratis/*` package. A caret range admits every later release of the same major, so an install without a lockfile can pick up a newer release than the one you tested, independently of the versions the backend is pinned to.

- Commit the lockfile. It is the pin.
- In CI and in image builds, install from the lockfile and fail when it does not match the manifest (`yarn install --immutable`, `pnpm install --frozen-lockfile`, `npm ci`).
- Raise versions only in a deliberate upgrade change that contains manifest and lockfile together.

## Raise the packages

Packages form groups that share one release number. Raise a whole group or none of it:

| Group | Packages |
| --- | --- |
| Arc frontend | `@cratis/arc`, `@cratis/arc.react`, `@cratis/arc.react.mvvm`, `@cratis/arc.vite`, `@cratis/arc.locale.nb`, `@cratis/eslint-plugin-arc` |
| Components | `@cratis/components`, every installed renderer adapter (`@cratis/components.primereact`, `@cratis/components.primereact10`, `@cratis/components.mui`, `@cratis/components.designsystemet`), `@cratis/components.conformance`, `@cratis/components.locale.nb`, `@cratis/eslint-plugin-components` |
| Fundamentals | `@cratis/fundamentals`, `@cratis/eslint-config` |
| Arc for Node (backend) | `@cratis/platform`, `@cratis/arc.core`, the host adapter (`@cratis/arc.express`, `@cratis/arc.fastify`, `@cratis/arc.hono`), storage (`@cratis/arc.mongodb`, `@cratis/arc.drizzle`), `@cratis/arc.chronicle`, `@cratis/arc.testing`, `@cratis/arc.proxygenerator`, `@cratis/eslint-plugin-arc-core` |

The package name does not tell the group: the Arc frontend packages and the Arc for Node packages both start with `@cratis/arc`, yet they are two products with unrelated release numbers. Never align one with the other.

1. When Components crosses a major, do its pre-upgrade step first ("Crossing a Components major").
2. Raise the Arc frontend group. With a .NET backend, use the release of the backend's Arc packages: Arc publishes its NuGet packages and these npm packages under the same number, and the generated proxies are written by the backend's release.
3. Raise Fundamentals and Components, choosing releases whose peer ranges accept the Arc release (next section).
4. Install, and read every warning.
5. Run the backend's proxy generation. A .NET build generates only when the project sets a proxy output path and generation is not switched off; a Gradle build generates only when proxy generation is enabled and an output directory is configured; a Node backend runs its generation script explicitly.
6. When Components crossed a major, apply its changes for the new major ("Crossing a Components major"). Then type-check, lint and build the frontend.
7. Commit manifest and lockfile together.

## Peer dependencies

`@cratis/components` declares as peer dependencies the range of `@cratis/arc` and `@cratis/arc.react` it works with, a `@cratis/fundamentals` range, and the React major it requires. The Arc React package accepts a wider React range than Components does, so Components decides the React major. Each renderer adapter and the conformance package declare a peer on exactly the `@cratis/components` version they were released with: they move with it, to the same version, in the same change.

A peer warning at install means two groups are out of step; it is not noise. Read the `peerDependencies` of the Components version you install and select releases that every range accepts. The ranges have an upper bound as well: the newest Arc can be above what the Components release accepts, and then the fix is a newer Components or an older Arc, not a higher number everywhere. Never silence the warning with an override or a resolution: that hides an untested combination.

## Crossing a Components major

A Components major is not a version bump: imports, provider setup, styling selectors and some callbacks can change. Follow Components' migration guide, and use its migrator instead of editing every usage by hand. When the guide documents a direct path across more than one major, follow that path; do not adopt the major in between.

- The migrator is a separate command-line package. Launch it with the package manager's one-off runner, bounded to the version range the migration guide gives; never add it to the application's dependencies and never run `latest`.
- Each command is safe to run again. Resolve every diagnostic and every marker it leaves in the code before continuing.
- Some commands run before the package is raised and some after. Coming from the major directly before the target, the import migration runs first, on the old release: apply it, pass lint, type check, specs and build on the old release, and save that state (source, manifest and lockfile) before raising anything. The remaining commands produce source for the new major and run after the bump.
- The migrator refuses an installed version outside the majors it supports. On the direct path from an older major, no command runs on the old release: make the preparatory import changes by hand, and run every command, the import migration included, only after the new major is installed.
- After the bump, update the provider setup and the stylesheet imports and make the source changes the guide lists before expecting the frontend to build. A failing build between the bump and those changes is expected, not a defect.

Order, commands and what changes by hand are in the matching `cratis/migrate/components-<from>-to-<to>` profile, which is not installed by default. Before the first step, run `cratis ai migrations list` in the repository root and add the profile it offers with `cratis ai migrations add <id>`. Never improvise the order or the commands from memory: if no profile matches the boundary, follow Components' migration guide for it.

## Node backend and Chronicle client

- Raise the Arc for Node group as one release. `@cratis/platform` brings Arc for Node and the Chronicle client `@cratis/chronicle`; it requests the client as a caret range, so the lockfile decides which client release runs.
- `@cratis/chronicle` has its own version line: its number says nothing about the kernel it fits, and no table pairs client releases with kernels. Client and kernel compare contracts at connect, and an incompatible pair fails the connection. Test the locked client release against the kernel version each environment runs before deploying.
- Arc's upgrade notes describe the C# host. For a Node backend, establish the behaviour from `cratis-arc-host-application`, `references/typescript.md`; never copy a .NET setting.

## Verify

- A clean install from the lockfile produces no peer warning.
- Type check, lint and production build pass against freshly generated proxies.
- The application's smoke check passes in the browser: one command, and the screen that shows its result.
