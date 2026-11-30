<!-- cratis-ai-managed: skills/cratis-chronicle-select-client/references/kotlin.md -->
# Select the Kotlin application artifact

For a Kotlin service that appends from a coroutine, add the `io.cratis:chronicle` Maven coordinate to the service's Gradle dependency catalog and select the latest published artifact. Use JDK 17 or later.

Resolve dependencies and compile the service. The compile classpath should include the application client and its contracts. If only `chronicle-contracts` appears, fix the direct dependency: generated messages do not provide the suspending event-sequence append API. Before rollout, check the append result in a disposable namespace on the intended kernel.
