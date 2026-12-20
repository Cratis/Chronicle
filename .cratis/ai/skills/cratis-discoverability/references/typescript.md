<!-- cratis-ai-managed: skills/cratis-discoverability/references/typescript.md -->
# TypeScript discoverability

## Package discovery

- On npm, distinguish `@cratis/arc.core` (Node.js command and query pipelines), `@cratis/arc` (runtime used by generated Arc clients) and `@cratis/chronicle` (Chronicle client, not the kernel).
- Check the published package's own `package.json`, not the workspace root. Keep its `description`, `keywords` and `homepage` aligned with the package's README and docs.
