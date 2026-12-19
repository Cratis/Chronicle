<!-- cratis-ai-managed: skills/cratis-engineering-local-cross-repo-verification/references/docker-images.md -->
<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# Docker images

## Contents

- Chronicle kernel
- Consumer selection
- Stop, restore, clean

## Chronicle kernel

Use the producer's current Dockerfile as the source for build inputs. For
`Docker/DevelopmentSlim/Dockerfile`, both published kernel output and Workbench
assets must exist before `docker build`. From the Chronicle root:

```bash
# Native arm64 daemon; use linux-x64 and out/x64 for an amd64 daemon.
dotnet publish Source/Kernel/Server/Server.csproj -c Release -r linux-arm64 \
  -p:PublishReadyToRun=true -p:DisableProxyGenerator=true -p:DefineConstants=DEVELOPMENT \
  -o Source/Kernel/Server/out/arm64 \
  "-p:Version=$stamp"
cd Source/Workbench
yarn install --immutable
yarn build
cd ../..
docker build --platform linux/arm64 -f Docker/DevelopmentSlim/Dockerfile \
  -t "cratis/chronicle:$stamp-development-slim" .
docker image inspect "cratis/chronicle:$stamp-development-slim"
```

Run each heavy command through the host's queue wrapper when one exists. The
Workbench build produces `Source/Workbench/wwwroot`; do not substitute an empty
folder to get a green Docker build. Its build can regenerate tracked proxies.
Check the diff immediately; use an isolated worktree or revert only known
disposable generated drift before repeating. A broad checkout can destroy work.

Keep the development publish flags aligned with the producer's CI: the
`DEVELOPMENT` constant enables test reset APIs; ReadyToRun affects throughput.
The Docker copy script selects `out/arm64` or `out/x64` according to the image
architecture. Keep the publish RID, output folder and Docker platform aligned.
The development-slim image has no embedded MongoDB: the test/compose network must
supply it. `Docker/Development/Dockerfile` is the bundled-development alternative;
build it with `-f Docker/Development/Dockerfile` and tag it
`cratis/chronicle:$stamp-development`. Inspect its current inputs too; do not
substitute that tag for a fixture requiring `-development-slim`. Debug vs Release builds can differ materially in throughput; keep
Release for comparable kernel performance and state the actual architecture.
For a throughput comparison use the same architecture, build configuration and emulation status; if they differ, report the measurements separately, not as evidence of equivalent performance.

## Consumer selection

Studio integration specs select the local stamped kernel through:

```bash
export CHRONICLE_KERNEL_VERSION="$stamp"
# Run Studio's actual regression spec and integration gates in this shell.
```

Its fixture selects `cratis/chronicle:<version>-development-slim`. Do not put the
suffix in `CHRONICLE_KERNEL_VERSION` twice. Testcontainers can use the pre-existing
tag without a registry push. Inspect its logs to confirm that tag was started;
a custom pull policy may override local reuse. The image must be in the daemon
the test process actually uses, not merely another Docker context.

For an Aspire AppHost, the default tag is `latest-development` in run mode
and `latest` in publish mode. Installing a stamped Aspire package changes
neither. For a local-only run, build the bundled development image, export
`CHRONICLE_LOCAL_IMAGE_TAG="$stamp-development"`, and chain the explicit
override onto the existing Chronicle registration in an isolated worktree:

```csharp
var localTag = Environment.GetEnvironmentVariable("CHRONICLE_LOCAL_IMAGE_TAG")
    ?? throw new InvalidOperationException("Set CHRONICLE_LOCAL_IMAGE_TAG for this run.");

builder.AddCratisChronicle().WithImageTag(localTag);
```

Keep any existing resource name and configuration. Use `-development-slim`
only when the AppHost already supplies an external MongoDB replica set. In the
test daemon, check `docker inspect --type container --format '{{.Config.Image}} {{.Image}}' "$container"`,
where `container` identifies the running Chronicle container. Require the
stamped tag and the expected local image ID (from `docker image inspect`)
before counting the run as proof. Restore the scratch-only AppHost change and
unset `CHRONICLE_LOCAL_IMAGE_TAG` after verification.

Go, Gradle and Mix consumers select the kernel through their own test variables or
build properties; see Kernel image boundary in your language reference. Gradle
accepts an unused project property silently, so confirm the build actually wires
any property you pass into its fixture.

Other consumers can use an untracked compose override with the stamped `image:`
value, or their fixture's documented image option. Run `docker compose config`
with the same compose files/options to inspect the resulting selection. Never
commit a local tag or push the image as part of local proof.

## Stop, restore, clean

After proof, stop task-owned containers, unset `CHRONICLE_KERNEL_VERSION`, remove
only task-owned compose overrides and run the helper's `restore` plus `check`.
Review `clean --stamp "$stamp"` and then `clean --stamp "$stamp" --apply`.
The helper lists matching tags and runs `docker rmi` without force; images still
in use can fail removal. Resolve the owning container instead of adding `-f`.
A Docker probe unavailable or over its deadline is a reported skip, not evidence
that no local tags remain. Do not replace this with global Docker pruning.
