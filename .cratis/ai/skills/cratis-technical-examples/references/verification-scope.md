<!-- cratis-ai-managed: skills/cratis-technical-examples/references/verification-scope.md -->
# Example verification scope

## Know what the owning gate actually checks

When the example or nearby prose names a packaged API, check the published
artifact as well as released source. Use the package
checks for [TypeScript](typescript-package-checks.md) or
[C#](csharp-package-checks.md). A missing dependency means the package
check was not run.

Look for a snippet validator before designing another checker. The Arc and
Chronicle .NET repositories use `validate-client-snippets.py`
for supported **C#** fences in the client snippets under their documentation folders; Arc’s
validator has a `--self-test` that plants a failing snippet. Other client
repositories own their own validators and toolchains. Check the validator's
reported count and exclusions: unsupported markers or legacy snippets are not
proved compilable just because the run passed. Run the owning validator for
every changed client snippet, or name a missing toolchain and rely on its
required CI gate. These checks **do not** compile ordinary Markdown/MDX fences
elsewhere in product documentation. For those, verify against real source and
a runnable sample/spec or an explicit snippet comparison; do not claim
coverage from a site build or a validator that never scans the page. In the
private change note, map changed ordinary Markdown/MDX fences, commands,
configuration and output to the source revision and validator or sample that
actually covers each block. Mark uncovered blocks and unrun checks explicitly;
source-equal, compiled and runtime-demonstrated are different results.

A compiling tab is not a working tab. For each backend, confirm that the
artifact is discovered and registered, that proxy generation emits the file
and types the page names, and that any runtime behavior the page claims (live
updates, constraint rejection) was observed against a real kernel and sink. If
a tab's code compiles but fails at runtime, don't publish it with a workaround
in the prose after it. Put working code in the tab and document the limitation privately until the tab works.

A simple process beats a large unmaintained examples gallery: give the reader
one small success first, then link to a fuller sample when they need it. Update
examples alongside public API changes and incoming reports of copy/paste failure.
