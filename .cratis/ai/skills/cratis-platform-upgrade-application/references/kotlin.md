<!-- cratis-ai-managed: skills/cratis-platform-upgrade-application/references/kotlin.md -->
# Upgrade Cratis in a Kotlin application

## Contents

- The scaffold floats
- Pin
- Upgrade
- What does not carry over from .NET
- Verify

Names and paths in examples are illustrative.

## The scaffold floats

A scaffolded `build.gradle.kts` requests the Arc Gradle plugin `io.cratis.arc` and the dependency `io.cratis:cratis` as `latest.release`. Gradle resolves them when it builds and caches the answer for up to 24 hours by default, so the same commit can build against a newer Cratis release the next day. `io.cratis:cratis` is one dependency that brings Arc, its Spring Boot wiring and the Chronicle integration.

## Pin

Do this before the first shared build, not at the first upgrade.

Default: replace both `latest.release` values with the exact release you tested. Plugin and dependency are released together under one number: use the same release for both. Kotlin and Java projects use the same plugin and the same dependency, so one release number serves both.

```kotlin
plugins {
    id("io.cratis.arc") version "<release>"
}

dependencies {
    implementation("io.cratis:cratis:<release>")
}
```

Alternative for the dependency only: keep `latest.release` on `io.cratis:cratis` and enable Gradle dependency locking, with the lock state committed; an upgrade is then a deliberate rewrite of the lock state. Project dependency locking does not fix the plugin version, so write the plugin version explicitly in either case. The two can then drift apart: change the plugin version and rewrite the lock state in the same change, and check that the locked `io.cratis:cratis` version equals the plugin version.

## Upgrade

1. Change plugin and dependency to the new release in one edit. With a locked floating dependency, change the plugin version and rewrite the lock state together, then confirm both resolve to the same release.
2. Keep the scaffold's `dependencyManagement` block, including both coroutines entries. If startup fails with a `NoSuchMethodError` from a coroutines class after the upgrade, that block is missing or behind what the new release is built with (`cratis-platform-start-application`, `references/kotlin.md`).
3. Run `./gradlew build`. It compiles and runs the Arc processor. It regenerates the proxies only when proxy generation is enabled and a proxy output directory is configured in the `cratisArc` block, as the scaffold does; otherwise the proxies are stale after the build. With `latest.release` still in place, `./gradlew build --refresh-dependencies` picks up a new release without waiting for the cache.
4. Raise the frontend's `@cratis/*` packages (`references/typescript.md` when installed), then build the frontend against the regenerated proxies.
5. Inspect what was resolved before choosing versions for production: `./gradlew dependencies --configuration runtimeClasspath`.

## What does not carry over from .NET

- The Chronicle client for Kotlin and Java has its own version line. Its number says nothing about the kernel it fits, and no table pairs client releases with kernels. Client and kernel compare contracts at connect; an incompatible pair fails the connection. Test the release against the kernel version each environment runs.
- No verified Arc and Chronicle pairing is published for the JVM. Use the Chronicle client that `io.cratis:cratis` brings; do not set its version yourself.
- Arc's upgrade notes describe the C# host. Establish the behaviour of the Kotlin backend from `cratis-arc-host-application`, `references/kotlin.md`; never copy a .NET registration, property or diagnostic.

## Verify

- `./gradlew build` passes twice in a row with the same resolved versions.
- The application starts against the local kernel and connects.
- The smoke check passes: one command, the event it appends, the read model, the screen.
