---
applyTo: "**/*.go,**/go.mod,**/go.sum"
paths:
  - "**/*.go"
  - "**/go.mod"
  - "**/go.sum"
audience: public
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/go.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Go conventions

Write idiomatic Go with explicit registration, constructors and standard `testing`; never carry over C# layouts (one type per file, `I` prefixes, `Async` suffixes, specification base classes). Repository context supplies module paths, layout and exact commands.

- Treat the `go` directive as the supported minimum, not your local compiler: verify every API against it and never raise it incidentally. Change `go.mod` only for authorized dependency work, review every tidy change and never leave a `replace` or workspace dependency a consumer would need.
- Never edit generated code; change its inputs and pinned generator.
- Keep public packages small and caller-oriented, implementation in `internal/`, and package initialization free of I/O, goroutines and global mutation. Document exported declarations, including nil and zero semantics, ownership, concurrency, cancellation, error identities and close behavior.
- A defined type over a UUID or struct does not inherit its codecs: forward its text and JSON codecs so the concept stays a bare scalar on the wire (`cratis-fundamentals-concept`, profile `cratis/application`).
- Return expected failures as the final `error`; a library never panics or exits for them. Expose error identity through `errors.Is` and `errors.As`, never strings, and never return a typed nil inside an `error`. Wrap with `%w` only deliberately: it makes the wrapped error's identity part of your API.
- Handle or log an error once, at one boundary. A partial or ambiguous write is not success and must not trigger a blind retry.
- Take `context.Context` first for blocking work, propagate it, call every cancel function and never replace caller cancellation with `context.Background()`. Context values carry request metadata, never dependencies.
- Inject `log/slog` rather than mutating global logging, and redact credentials and sensitive payloads.
- Give each goroutine an owner, a termination condition and a join; cancellation does not join it. Call `WaitGroup.Add` before starting the goroutine, never inside it, or `Wait` can return early. Bound workers, queues, buffers and retries; an `errgroup` at its `SetLimit` blocks `Go` until a worker finishes, so use it only where the caller may block.
- Never hold a lock while calling user code or doing slow I/O, and close a channel only after its senders stop. Stop when an iterator's `yield` returns false and release resources on every exit path.
- Preserve tenancy, checkpoints and duplicate delivery; never promise exactly-once effects. Validate remote TLS identities and use `crypto/rand` for secrets.
- Use standard `testing` with subtests and got/want messages. Mark helpers with `t.Helper`, keep files in `t.TempDir` and isolate shared state before `t.Parallel`. Synchronize with channels and joins, never sleeps; tie contexts to the test and cancel and join in `t.Cleanup`. Add a regression test for every fix.
- Run the repository's build, test, `gofmt`, vet and pinned golangci-lint gates, with race checks where supported, and report any tool that is missing.
