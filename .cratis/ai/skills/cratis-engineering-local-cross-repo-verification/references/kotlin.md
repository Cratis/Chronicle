<!-- cratis-ai-managed: skills/cratis-engineering-local-cross-repo-verification/references/kotlin.md -->
<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# Kotlin and Gradle

## Contents

- How the substitution works
- Artifact map
- Default path
- Pins that need a disposable copy
- Kernel image boundary
- Capability catalog
- Not supported in this SDK

## How the substitution works

The helper has no Gradle commands. Instead, each producer publishes its real artifacts (POM, jar,
sources) into the local Maven repository (`~/.m2/repository`) under a stamp version, and the
consumer resolves them through `mavenLocal()`. Unlike a source substitution, this proves the
published artifacts and their declared dependencies.

Two rules make it work:

- **Version.** Every Cratis JVM build reads its version from the `version` Gradle property, so
  `-Pversion=V` publishes at `V`. Use the helper's stamp with `-SNAPSHOT` appended: the
  producers sign every publication whose version does not end in `-SNAPSHOT`, and a local
  publication has no signing key.
- **Order.** Publish upstream first, and pass the same version to every consumer selection.

Paths such as `/abs/Chronicle.Kotlin` are placeholders; `$local` is the helper path from the
skill's Prepare step.

## Artifact map

All coordinates use the group `io.cratis`.

| Repository | Artifacts | Cratis pins it carries |
|---|---|---|
| Fundamentals.Kotlin | `fundamentals`, `fundamentals-jackson` | none |
| Chronicle.Kotlin | `chronicle`, `chronicle-testing`, `chronicle-spring-boot-starter` | Fundamentals and `chronicle-contracts` as literals in `Source/build.gradle.kts` |
| Arc.Kotlin | `arc`, `arc-testing`, `arc-ksp`, `arc-gradle-plugin` (plugin ID `io.cratis.arc`), `cratis`, `arc-spring-boot-starter`, `arc-chronicle-spring-boot-starter`, `arc-observability-spring-boot-starter`, `arc-openapi-spring-boot-starter`, `arc-rxjava3`, `arc-spring-data-jpa`, `arc-spring-data-mongodb` | Fundamentals as a literal in `Source/build.gradle.kts`; Chronicle through the `chronicleVersion` property |
| Chronicle (kernel) | `chronicle-contracts`, from `Source/Clients/Kotlin` | none |

Consumer switches: Arc.Kotlin and Fundamentals.Kotlin add `mavenLocal()` ahead of Maven Central
when given `-PuseMavenLocal=true`; Chronicle.Kotlin has no such switch. The helper's `closure`
and `plan` do not know these repositories: order producers by hand from this map.

## Default path

The example proves an unreleased Chronicle.Kotlin fix in Arc.Kotlin, which needs no file edits.

```bash
producer=/abs/Chronicle.Kotlin
consumer=/abs/Arc.Kotlin
```

1. **Reproduce.** In the consumer, run the regression test with released pins:
   `./gradlew :Integrations:Chronicle:test --tests 'TestClass' --no-configuration-cache`. Done
   when it fails for the reported reason.
2. **Producer.** Run the producer's CI build (`./gradlew build --no-configuration-cache`) and
   commit the change, because the stamp names the commit. Done when
   `git -C "$producer" status --porcelain` prints nothing.
3. **Publish.**

   ```bash
   version="$(bash "$local" stamp "$producer")-SNAPSHOT"
   cd "$producer"
   ./gradlew publishToMavenLocal "-Pversion=$version" --no-configuration-cache
   ```

   Done when `~/.m2/repository/io/cratis/chronicle-spring-boot-starter/$version/` holds a POM
   and a jar.
4. **Verify resolution.** From the consumer:

   ```bash
   ./gradlew :Integrations:Chronicle:dependencyInsight --dependency io.cratis:chronicle \
     --configuration runtimeClasspath -PuseMavenLocal=true "-PchronicleVersion=$version" \
     --no-configuration-cache
   ```

   Done when the selected version is `$version`. Pass both properties on every later command;
   nothing is written to the consumer.
5. **Prove.** Rerun the regression test, then the consumer's CI gate
   (`./gradlew clean build --no-configuration-cache`, plus any separate contract task the
   workflow runs), with both properties. Done when all pass; a skipped test is not proof.
6. **Clean up.** Remove exactly the stamped folders,
   `rm -rf ~/.m2/repository/io/cratis/*/"$version"`, never the whole repository. Run
   `bash "$local" check` on both repositories; it finds the stamp in tracked edits and untracked
   files. Done when it reports `0 leaks`.
7. **Ship.** Release the producer first, then update the consumer's pin (here the default of
   `chronicleVersion`) through its normal workflow and rerun the gate without the properties.

## Pins that need a disposable copy

A literal pin, or a consumer without a `mavenLocal()` switch, needs an edit. Make it in a
disposable worktree with the regression test committed first, never in the consumer checkout:

```bash
git -C "$consumer" worktree add --detach /abs/scratch/consumer-copy
```

- **Fundamentals.Kotlin → Chronicle.Kotlin or Arc.Kotlin.** Set every literal Fundamentals
  version in the consumer's build files to the stamp version. In Chronicle.Kotlin also add
  `mavenLocal()` before `mavenCentral()` in `dependencyResolutionManagement.repositories` of
  `settings.gradle.kts`; Arc.Kotlin takes `-PuseMavenLocal=true` instead.
- **Fundamentals → Chronicle → Arc.** Publish Fundamentals.Kotlin, then build and publish
  Chronicle.Kotlin from its disposable copy under its own stamp, then prove Arc.Kotlin's copy
  with both versions.
- **Kernel contracts → Chronicle.Kotlin.** In the Chronicle worktree run
  `Source/Kernel/Protobuf/generate-protos.sh` and `Source/Clients/Kotlin/generate-protos.sh`,
  then publish from `Source/Clients/Kotlin` as in step 3. Set the literal `chronicle-contracts`
  version in the Chronicle.Kotlin copy.
- **The `io.cratis.arc` Gradle plugin.** Plugins resolve through
  `pluginManagement.repositories`, which `useMavenLocal` does not touch: add `mavenLocal()`
  there too, and set the plugin version.
- **Any other consumer.** Add `mavenLocal()` to the repositories that resolve Cratis artifacts
  and set the stamp version on each Cratis coordinate it pins.

After recording the proof, inspect `git status --short` and the diffs in each copy. Use
`git restore --` with only the build/settings files and lockfiles whose changes are confirmed
to come from the proof; preserve unrelated work. When the copy is clean, remove it with `git worktree remove`
without force. Never commit from it.

## Kernel image boundary

Build the image as the Docker images reference describes, using the `-development` variant
(MongoDB included).

- **Chronicle.Kotlin.** Kernel-backed tests read `CHRONICLE_INTEGRATION_CONNECTION_STRING` and
  are skipped locally without it, so a green run without the variable is not proof.

  ```bash
  docker run -d --rm --name chronicle-kotlin -p 127.0.0.1:35000:35000 "cratis/chronicle:$stamp-development"
  until curl -skf https://localhost:35000/health > /dev/null; do sleep 2; done
  CHRONICLE_INTEGRATION_CONNECTION_STRING=chronicle://chronicle-dev-client:chronicle-dev-secret@localhost:35000 \
    ./gradlew build --no-configuration-cache
  docker stop chronicle-kotlin
  ```

- **Arc.Kotlin.** The real-kernel gate starts its own container from a property:
  `./gradlew :ContractTests:chronicleRealKernelTest --no-configuration-cache "-PchronicleKernelImage=cratis/chronicle:$stamp-development"`.

Review `bash "$local" clean --stamp "$stamp"`, then repeat it with `--apply` to remove the tag.

## Capability catalog

**Gradle and Maven**

- `publishToMavenLocal`: publishes every module of the producer build to `~/.m2/repository`.
- `-Pversion=V`: the version every Cratis JVM module publishes; append `-SNAPSHOT` locally.
- `-PuseMavenLocal=true`: Arc.Kotlin and Fundamentals.Kotlin resolve from the local repository
  first.
- `-PchronicleVersion=V`: Arc.Kotlin's Chronicle starter version.
- `-PchronicleKernelImage=IMAGE`: Arc.Kotlin's real-kernel gate image.
- `dependencyInsight --dependency GROUP:NAME --configuration runtimeClasspath`: shows which
  version won and why.
- `--no-configuration-cache`: as the Cratis CI runs every Gradle build.
- `CHRONICLE_INTEGRATION_CONNECTION_STRING`: enables Chronicle.Kotlin's kernel-backed tests.

**Helper commands that still apply**

- `stamp PRODUCER` and `stamp --train PRODUCER...`: the version base; append `-SNAPSHOT`.
- `check REPO [--staged]`: finds the stamp in changed and untracked files; blind to
  `mavenLocal()` lines without one.
- `clean --stamp STAMP [--apply]`: removes that stamp's image tags, not Maven artifacts.

## Not supported in this SDK

- `closure`, `plan`, `--map`: the dependency map has no Gradle rows; use the artifact map.
- `pack-nuget`, `pack-npm`, `verify-pack`: use `publishToMavenLocal` and inspect the stamped
  folders.
- `use-nuget`, `use-npm`, `--composition`, `--pin-transitive`, `--private-cache`: pass the
  properties, or edit a disposable copy. Mixed producer versions are separate stamped
  publications.
- `verify-assets`: use `dependencyInsight`.
- `restore`: no pin edits to undo when using properties; clean and remove a disposable copy as above.
- `list`, `finish`, `--task`, `clean --expired` and Maven cleanup: remove the stamped
  `~/.m2/repository/io/cratis/*/VERSION` folders yourself.
