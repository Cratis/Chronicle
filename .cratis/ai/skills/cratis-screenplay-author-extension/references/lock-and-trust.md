<!-- cratis-ai-managed: skills/cratis-screenplay-author-extension/references/lock-and-trust.md -->
# Lock, cache, signing and trust

Read this when you lock, restore or sign a package, or when the compiler, the CLI or Stage refuses one.

## Lock

- `screenplay.lock` is plain text beside the model root. Commit it and never edit it by hand; `cratis extension restore` and `update` write it. It holds `lock 1`, then per entry `extension`, `range`, `resolved`, `version`, `digest`, `contract` (SHA-256 of `contract.play`) and `publisher`. A malformed lock is `PLAY1111`.
- Compiler states: reference not in the lock `PLAY1107`, contract not restored `PLAY1108`, contract differs from its hash `PLAY1109`, lock written for another range `PLAY1110`. The language server and MCP show the first, second and fourth as warnings.
- Contracts are read by digest from the vendored `extensions/` folder beside the lock, then the user cache (`SCREENPLAY_EXTENSION_CACHE`).

## Trust

- `.cratis/extensions.json`, committed, has `publishers[]` entries with `publisher`, `key` (`sha256:<fingerprint>`, required for OCI, ignored for npm) and `references` (`*` wildcards; omit to allow all). An interactive terminal asks once and records approval. CI and agents fail `Unallowed`; report it to the owner instead of adding the publisher.
- Refusals: `NotSigned`, `SignatureInvalid` (a changed key is never offered for trust), `Unallowed` and `Mismatched` (the lock records another publisher).

## Signing

- OCI needs a key-based cosign signature (ECDSA P-256) tagged `sha256-<digest>.sig`. Sign with `cosign sign --key <private key> -a publisher=<identity> -a key=<base64 body of the public key> <image>@<digest>`; Stage and the CLI read `publisher` and `key` from the signed payload. Keyless signing is not trusted.
- On npm, the registry signs `name@version:integrity`, and the publisher is the scope or the name.

## Registry credentials

`cratis config set extensions.registry.<host>.token --secret`, or `.username` with `.password --secret`. Use `extensions.npm.registry` for another npm registry and `extensions.registry.<host>.bearer-realm-authority` to approve a token service. Never put credentials in the model or the lock.
