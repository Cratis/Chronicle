<!-- cratis-ai-managed: skills/cratis-platform-contribute-change/references/kotlin.md -->
# Contribute to the Kotlin SDKs

## Entry checks

- **Chronicle.Kotlin** - `./gradlew build` verifies client behavior and the checked-in binary API, including integration modules. For an intended API change, regenerate the baseline with `./gradlew apiDump`, inspect it and commit it with the implementation.
- **Arc.Kotlin** - `./gradlew build` compiles, tests and checks API baselines for the Spring Boot implementation. For intended API changes, include the `./gradlew apiDump` output and a Java consumer test; the Kotlin test is not evidence for a Java call. Log executable parity evidence in a pull request comment; keep the boundary of any partial row.

For a changed parameter binding contract, run a consumer spec in the affected Gradle module. A changed API baseline without that spec demonstrates shape only, not binding behavior.

## Documentation gates

Both SDKs ship `verify-markdown.sh` and `validate-client-snippets.py` in their Documentation folders. Run the scripts from the repository root. Chronicle's Markdown script lints and checks links; run the Python script separately to compile snippets. Arc's CI runs its Markdown script with `--strict-toolchains`; it also validates local snippet links and compiles client snippets, requiring a JVM toolchain in strict mode. The separate client-snippet CI workflow also checks that invalid snippets fail.
