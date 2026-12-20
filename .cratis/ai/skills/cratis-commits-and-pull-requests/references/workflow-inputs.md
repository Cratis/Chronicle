<!-- cratis-ai-managed: skills/cratis-commits-and-pull-requests/references/workflow-inputs.md -->
<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# Workflow inputs and outputs

## Policy workflow inputs

Check the caller's workflow for which inputs its referenced policy supports.

- `runs-on` — select a different runner when the normal runner cannot run policy.
- `release-intent` — control the `main` release-label gate; use only when the repository deliberately differs.
- `extra-allowed` — allow additional root Markdown file names, comma-separated.
- `extra-allowed-paths` — allow additional documentation directory prefixes, comma-separated.
- `agent-authors` — list agent logins (comma- or newline-separated) to warn when a valid trace is missing on checked pull requests.
- `require-agent-trace` — make that warning a failure for listed authors, regardless of label.

## Release-action inputs and outputs

For workflow maintainers; use the repository's existing publication workflow when delivering a pull request.

- `github-token` — supply a token when the workflow token cannot read pull requests or write releases with the required scopes.
- `version` — use an explicit version for an authorized manual release instead of deriving it from intent.
- `release-notes` — supply the body for an explicit manual release when no pull request body will be read.
- `tag-prefix` — align version tags with a repository's naming convention.
- `major-labels` — map alternate labels to a breaking release.
- `minor-labels` — map alternate labels to a compatible feature release.
- `patch-labels` — map alternate labels to a fix release.
- `no-release-labels` — map alternate labels to intentional non-publication.
- `release-window` — opt into batching by setting the wait in minutes; use a scheduled trigger and serialize publication across triggers.
- `hotfix-labels` — map alternate labels to bypass the release window.
- `close-resolved-issues` — turn off issue closing when the workflow should only publish; enabled closing requires `issues: write`.
- `should-publish` — gate downstream publication jobs on intent after the release job succeeds.
- `version` (output) — version to publish under.
- `tag` — release tag to verify against the intended commit.
- `prerelease` — select prerelease artifact handling.
- `isolated-for-pull-request` — select pull-request-only publication when indicated.
- `previous-version` — identify the predecessor for release comparison, when known.
- `pull-requests` — inspect the included pull request numbers in a batched decision.
- `reason` — distinguish unexpected non-publication from an intentional skip or a pending batch.
