<!-- cratis-ai-managed: skills/cratis-screenplay-authentication-and-onboarding/references/platform.md -->
# Platform preset

`platform standard` records the standard realization profile. It is optional, written once per application (across the root document and its imported application-root files) with no colon or indented body. It requires a separately authored `agents` block with `tokens personal`, and it adds no authentication providers, onboarding behavior or agent operations: the allowlist stays explicit and existing authorization still applies. `platform standard-oauth` is recognized but refused until OAuth agent tokens are supported. The marker is outside the executable semantic model; rendering and runtime equivalence belong to Stage.

| Code | Meaning | Fix |
|---|---|---|
| `PLAY1260` | `platform` is malformed, has an indented body or repeats across the application. | Write `platform standard` once at the application root, with no body. |
| `PLAY1261` | `platform standard` has no explicitly authored `agents` block with `tokens personal`. | Author the block separately; the preset adds no exposure. |
| `PLAY1262` | `platform standard-oauth` is not yet supported. | Use `platform standard` with personal tokens. |
