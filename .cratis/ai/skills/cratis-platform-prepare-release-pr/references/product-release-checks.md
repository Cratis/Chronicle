<!-- cratis-ai-managed: skills/cratis-platform-prepare-release-pr/references/product-release-checks.md -->
# Product release checks

## Studio

- Publish handles merged PRs with its own pending-PR aggregation, independently of the Release action's `release-window`. Read the aggregation mode, PR list and calculated version, then the required-check and compatibility verdicts. A single-PR merge can let the action calculate the bump; aggregate and recheck runs pass the calculated version and notes explicitly.
- A compatibility hold can prevent the release itself; deferred PR or pending-merge checks can also prevent the Release step from running. **Publish Recheck** checks for pending work when Publish is idle and dispatches Publish again from the default branch when compatible. A held merge can appear in that later run's range without having a tag at its own merge SHA.
- Verify the actual tag's ancestry and the artifacts relevant to the change (npm packages or container images). For a production claim, verify deployment separately. A deployment-only change can redeploy the currently released version without a new tag.

## Direct

- The compatibility gate can hold **deployment after publication**. Check the tag and images separately, then the compatibility output and deployment/smoke results. A green run with a hold and skipped deploy is not production evidence.
- **Release compatibility retry** checks production again and dispatches the production deployment when compatible; it does not publish a new release. Confirm the deployed version and smoke result before saying it reached production.

## Components

- Components 3 is in maintenance on the `support/3.x` branch, never released from `main`. The automatic release on `main` bumps from the highest stable release, which is on the current major, so it cannot release a 3.x fix, and dispatching Publish on `main` refuses an older-major version.
- Land a 3.x fix by pull request into `support/3.x`. Then propose dispatching **Publish** from `support/3.x` with the exact new 3.x version, unless the request authorizes the dispatch.
- The 3.x packages publish under the `v3-lts` npm dist-tag, and `latest` stays on the current major. Consumers on a `^3` range receive the fix through it; others install the exact version or `@v3-lts`.
- A 3.x release gets a plain `v3.x.y` tag and no GitHub release. Re-running a failed support run skips packages already published and continues where it stopped.

## Arc and Chronicle Go SDKs

- Publish runs on a push to `main` and releases only the canonical lowercase root module, after Go and Markdown verification. Check the GitHub release/tag and that the version resolves through the public Go module proxy at `github.com/cratis/arc.go` or `github.com/cratis/chronicle.go`. If indexing fails after tagging, request a retry of the failed jobs for that same tag rather than moving the tag or bumping again.
- Both Go SDKs are v0.x. Label a breaking API change `minor` and a compatible fix `patch`, and describe the break explicitly in the note.
- While `GO_RELEASE_MAJOR_CEILING` is `0` (the default), a `major` label fails the Go major-release policy check, because the bump would publish v1.0.0. Setting it to `1` is only for a maintainer-approved v1 launch that a human merges, never a way to pass one pull request; with `1`, the check permits the first v1 bump but rejects any further `major`. Values above `1` are rejected: v2 and later need a `/vN` module path and a separate release design, not a label workaround.
- Publish tags and indexes only the root module (`vX.Y.Z`). A root tag does not release a nested module, and nested-module publication is not set up. Never push a nested-module tag yourself; ask the maintainer how the change should ship.

## Fundamentals.Go

- Fundamentals.Go is v0.x and uses the same labels as the Go SDKs: `minor` for a breaking API change, described explicitly in the note, and `patch` for a compatible fix. Publish releases the root module on a push to `main`, and the root `major` label is subject to the same `GO_RELEASE_MAJOR_CEILING` check.
- A nested module releases only through a manual path, and only if the repository allow-lists it for publication. The `recipes` module is CI-tested source and is never tagged or published.
- For a publishable nested module, use one dedicated PR to `main` per module. Title it exactly `release(<module>): <bump>` (`patch`, `minor` or `major`), give it only the `no-release` label to suppress automatic root publication, and write the nested module's release notes as its body. After the merge, a maintainer dispatches **Publish nested module**, which computes the version from that module's own releases and rejects it if its major exceeds `GO_RELEASE_MAJOR_CEILING`. Read the repository's release documentation before proposing one.

## MCP artifacts

- **Chronicle MCP:** confirm the release tag and the versioned Docker Hub image `cratis/chronicle-mcp`, then confirm the MCP Registry entry `io.github.Cratis/chronicle-mcp` for that version points to the matching versioned image. A registry failure can leave the image published without an entry.
- **Arc MCP:** check the matching `Cratis.Arc.Mcp` package on NuGet. A GitHub release by itself does not show that the package is available.
