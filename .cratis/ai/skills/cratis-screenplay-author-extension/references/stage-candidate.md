<!-- cratis-ai-managed: skills/cratis-screenplay-author-extension/references/stage-candidate.md -->
# Prove a package in Stage

## Contents

- Steps
- Stage settings
- Admission refusals
- Inspection endpoints

A folder check and a strict handshake prove the package is well formed and that its backend describes the contract. Neither proves that Stage admits the locked package, activates its backend or settles an invocation. Prove those in a throwaway test model, on a Stage with the same release and backend execution configuration as the intended deployment, before a release is used. Names are illustrative.

## Steps

1. **Candidate.** Make sure `requires stage` in the *packaged* `contract.play` admits the Stage release under test. Use a test release identifier and an approved test namespace (`--publisher` at scaffold time). Publish with `bash scripts/publish.sh <version>` and have the authorized publisher sign the pushed digest with a key-based cosign signature carrying the `publisher` identity and the base64 public `key` (see Signing in [lock, signing and trust](lock-and-trust.md)).
2. **Lock.** In the test model, reference the candidate and run `cratis extension restore`. For an already locked reference, run `cratis extension update <System> --dry-run` and then without `--dry-run`. Check that `screenplay.lock` names the new digest, contract hash and expected publisher.
3. **Settings.** Set every contract setting and named secret in the test environment (`cratis config --requires ./model`).
4. **Execution tier.** Configure how Stage runs the backend before anything invokes it: admission can succeed while activation is refused. The published package is a `FROM scratch` artifact holding `/extension`; it is for distribution and has no runtime entry point.
   - **Container** (for `dotnet`, `node` or `jvm` packages not trusted to share a host, and runtimes other than the ones listed here): build a separate runnable image from the same `dist/extension/backend` output. Use a base image for the backend runtime, start the contract's `assembly` file from the entry point, and have the process read `STAGE_EXTENSION_LISTEN` (Stage sets it to `0.0.0.0:8080` inside the container). Push the runtime image and pin it by digest in `Stage:Extensions:Execution:Containers:<System>:Image`; without an image Stage refuses activation. Bind `Stage:Extensions:HostAddress` and `HostPort` on a private interface that the backend can reach, and set `Stage:Extensions:AdvertisedHostEndpoint` to the corresponding private host-services URL. Arrange for Stage to reach the backend's published gRPC port in return.
   - **Shared host** (only when the deployment trusts the package's publisher or reference under `Stage:Extensions:Execution:Sharing` and runs an approved host for that runtime): configure `Stage:Extensions:Execution:Hosts:<runtime>:Command` instead of an image. A trusted package with no host configured for its runtime is refused, not moved to a container.
   - **Native** (`go`, `native`): Stage runs the packaged entry point itself, so it must be built for the platform Stage runs on.

5. **Run.** Use `cratis run ./model -e <environment>` if its Stage sandbox can execute the intended tier (for example, a Native backend built for the sandbox). Pass Stage settings with `--stage-setting <Key>=<Value>`, keys relative to `Stage`, never secrets. The stock CLI sandbox does not supply a container launcher to Stage. For Container tier, use a Stage sandbox provisioned to run `docker` or the configured compatible client, with the network and runtime image access described above. Load the same model root, lock and settings there. See [extension commands](cli.md) for CLI exit codes. Read `GET /stage/extensions`: the package must be in `packages` with `signatureVerified: true`, not in `refused`. For `RequirementsNotMet`, check both Stage and Screenplay requirements against the test environment; correct only a range that misstates compatibility, then rebuild.
6. **Invoke.** Drive the ability from a workflow action. A state-machine entry can also invoke it; a reaction branch cannot. Read `GET /stage/invocations` and require the expected settled result with the locked package digest. Read `GET /stage/extensions/activation`: the system must be `Active` in the intended tier with an empty `refusal`. A `once` ability stopped for reconciliation means the backend reported "may have happened"; check what the backend answers on failure.
7. **Webhooks** (if the package exposes them). The semantic sandbox maps the delivery ledger but not the public extension ingress or browser component settings/invoke endpoints. Test webhook delivery separately in an integration host that maps ingress and the ledger; do not count a missing route as a signature rejection. Send one correctly signed and one wrongly signed request to `/extensions/<System>/<route>`. Use distinct payloads so the second request is not absorbed as a replay: a changed signature header alone does not change the delivery identity. Ingress stores writes and answers `202` before the backend sees them. Read `GET /stage/extensions/deliveries`: the valid delivery should be `Delivered`, the invalid one `Rejected` with `responseStatus` `401`.
8. **Triggers** (if the package declares them). Test resumption separately from webhooks: start a workflow run that waits for `<System>.<Trigger>`, then make an ability call raise that trigger through its host services with the run's correlation key (the C# SDK or a raw-protocol backend; other SDKs cannot pass one, so their raises resume nothing). Expect `Raised` and the run to resume. `NotRouted` means nothing waited for that trigger and correlation. No SDK gives an HTTP route handler host services, so a webhook handler cannot raise the trigger.

To debug a backend outside a package, start it yourself and point Stage at it with `Stage:Extensions:HostPort` and `Stage:Extensions:Backends:<System>:Endpoint`. This is a diagnostic only: it bypasses package admission and tier selection and proves nothing about the locked artifact.

## Stage settings

`cratis run` turns the protocol on and passes settings and secrets for you; set the rest with `--stage-setting`, or directly when you run Stage yourself.

- `Stage:Extensions`: `HostPort` (non-zero turns the extension protocol on), `HostAddress`, `AdvertisedHostEndpoint` (the host-services address a container reaches), `DescribeTimeout`, `Backends:<System>:Endpoint` (a backend you started yourself).
- `Stage:Extensions:Execution`: `IdleTimeout` (ten minutes unless set), `SweepInterval`, `StartTimeout`, `StopTimeout`, `ListenAddress`, `BackendsDirectory`, `Sharing:Publishers|References` (exact values or prefixes ending in `*` that may share a host process), `Hosts:<runtime>:Command|Arguments`, `Containers:<System>:Image|Command|Arguments` (`Command` replaces `docker` with a compatible client).
Under `Stage:Extensions:Inbound`:

- `MaxAttempts`: cap delivery attempts before marking the delivery `Failed`.
- `RetryDelay`: set the wait before the second attempt; it doubles after each failure.
- `MaxRetryDelay`: cap the wait between attempts.
- `ReplayWindow`: suppress repeated deliveries after settlement other than `Failed`; open deliveries are always deduplicated.
- `MaxOpen`: bound open deliveries before ingress answers `503` with `Retry-After`.
- `PollInterval`: set how long the dispatcher sleeps when nothing is due.
- `AttemptTimeout`: bound the time for the backend to answer one delivery attempt.

For package admission:
- `Stage:Extensions:Packages`: `CacheDirectory`, `Allow:Publishers|References`, `Publishers:<publisher>:Keys`, `RequireSignatures` (on unless the deployment turns it off; never the project or model), `Registries:<host>:Username|Password`, `NpmRegistry`, `MaxPackageBytes`, `MaxPackageFiles`, `RequestTimeout`.

## Admission refusals

A refused package appears under `refused` with a reason:

- `NotAllowed`: neither deployment nor project allows the package or its publisher; nothing is fetched.
- `Malformed`: incomplete lock entry, unservable reference, invalid package or contract, missing named file, unsafe placeholder or unsafe file. Run `cratis extension verify`.
- `NotFound`: the registry lacks the locked digest, is unreachable or needs credentials.
- `DigestMismatch`: the content does not hash to the locked digest; it changed after locking.
- `ContractMismatch`: the packaged contract is not the one the lock pinned.
- `NotSigned`: no signature while signatures are required.
- `SignatureInvalid`: no signature by a key of the locked publisher covers the package.
- `TooLarge`: over `MaxPackageBytes` or `MaxPackageFiles`.
- `RequirementsNotMet`: the package requires a Stage or Screenplay version this Stage is not.

## Inspection endpoints

Sandbox tooling only; a published runtime does not map them.

- `GET /stage/extensions` (`/view` renders it as a page): inspect loaded `packages` (with `signatureVerified`) and `refused` packages.
- `GET /stage/extensions/activation` (`/view` renders it as a page): inspect each system's reference, `tier`, `state` (`Inactive`, `Starting`, `Active`, `Stopping`), activation policy, last activation and stop, calls in flight and `refusal`.
- `GET /stage/extensions/deliveries` (`?status=Pending|Retrying|Delivered|Rejected|Failed`): inspect receipts and backend results (`responseStatus`, attempts, next attempt, replays, reason); the list omits bodies and header values.
- `POST /stage/extensions/deliveries/retry` with `{"id":"<delivery id>"}`: requeue after addressing the reason for `Failed` or `Rejected` (`202`; `409` otherwise; `404` unknown).
- `GET /stage/invocations` (`?status=stopped` for those awaiting reconciliation): inspect identity, capability, effect class, status, origin, attempts, outcome, reason and package digest.

Separately, the browser posts to `/stage/extensions/activation/screens/<screen route>` on navigation to start any backends used by that screen, without waiting for them (`202`). This is not proof they started; inspect their activation state.
