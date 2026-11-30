<!-- cratis-ai-managed: skills/cratis-arc-generate-proxies/references/go.md -->
# Generate Go adapters and TypeScript proxies together

Use a handwritten client against the registered routes when the frontend contract is unverified. Arc.Go's generator has one tested profile for Arc, Arc React, and Fundamentals; that partial coverage does not establish compatibility with the current frontend packages. Choose generation only when the target frontend contract is verified, including any subscriptions the application uses.

The separately maintained generator module is not distributed with the root Go runtime release. If you can build tools from source, build `arc-gen` from a checkout of the released Arc.Go source, using Go 1.26 or later. From that checkout's `tools/` directory run `GOWORK=off GOTOOLCHAIN=local go install ./cmd/arc-gen`. If you can use only published packages, use the handwritten client instead.

In your application module, put `arc-gen.json` beside `go.mod`. Use your application's namespace and a fresh, dedicated client output directory. This profile is for an application whose artifact packages are under `features/`:

```json
{
  "formatVersion": 1,
  "name": "shop-frontend",
  "defaultNamespace": "Shop",
  "typescript": { "out": "web/src/api" }
}
```

Run `GOWORK=off GOTOOLCHAIN=local arc-gen -config arc-gen.json ./features/...`. Select the artifact packages, not the composition package. Check that it reports both adapter and TypeScript file counts and writes a client manifest and proxies. For each generated package, check the error from `RegisterArtifacts(builder)` before building the host. If you override `routes` in the profile, match the builder's route settings; the host refuses to build when they disagree.

Run the same command with `-check` before `./features/...` to detect stale files without rewriting them. Then compile the generated client against the frontend's actual dependencies and exercise the mapped calls and subscriptions it uses. This path emits Go adapters as well as TypeScript; it does not support proxy-only output.
