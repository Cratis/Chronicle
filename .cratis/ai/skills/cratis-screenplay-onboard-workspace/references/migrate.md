<!-- cratis-ai-managed: skills/cratis-screenplay-onboard-workspace/references/migrate.md -->
# Migrate details

## Contents

- The JSON report
- A source that changed mid-run
- Migrating one file in VS Code

## The JSON report

In the JSON report, an optional top-level `diagnostics` array holds diagnostics from files outside the migration (`path` is root-relative) and application diagnostics with a `null` path; it is omitted when empty, and an error in it makes the `outcome` `needsReview`, so a single-file migration can exit `2` on errors elsewhere in the model.

## A source that changed mid-run

Migration also stops, exits `1` and names the files already written when a source changed after it was scanned; rerun it to use the current source.

## Migrating one file in VS Code

For an isolated saved file, VS Code **Screenplay: Migrate document** asks for the source major, replaces the editor text and reports changes and review items in **Screenplay migration** output. Review the edit before saving. Use the CLI for cross-file changes.
