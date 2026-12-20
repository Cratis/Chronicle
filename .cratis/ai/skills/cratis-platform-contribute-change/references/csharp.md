<!-- cratis-ai-managed: skills/cratis-platform-contribute-change/references/csharp.md -->
# Contribute to the .NET platform

## Consumer proof

Start with the smallest spec project that references the package or host where the public behavior lives. Use plain framework specs; follow `cratis-specifications-isolate-behavior` for setup and assertions. Use a scenario when the engine or the hosted runtime behavior the scenario exercises is itself the contract under test.

For example, if Arc wrongly classifies a rejected Chronicle append, add a focused case in Arc's `Chronicle.Specs`. Assert that `ValidationResultReason.ConcurrencyViolation` distinguishes a retryable conflict from an ordinary validation failure, rather than matching prose. If the command-scenario engine is the contract that changed, exercise the scenario there instead. Neither a result conversion spec nor an in-memory scenario proves a live integration by itself.

When changing event-producing handlers, prove validation refusal without an append and success with the expected event. Return `Result<TEvent, ValidationResult>` for a handler-level refusal, or reject earlier in validation or `Provide()`. The non-event command contract and optional `ICommandOperation` are separate.

## Documentation gates

For Chronicle or Arc shared pages, validate the client snippets with `validate-client-snippets.py` in the owning Documentation folder using Python. Run the product's `verify-markdown.sh` for documentation changes; see the repository map for other .NET products.

## CLI registration

Read [CLI registration](csharp-cli-registration.md) when adding or changing a `cratis` command: its settings, body, output, exit codes, saved configuration, help, completion or `llm-context`.

## Arc MCP

Read [Arc MCP hosting and admission](csharp-arc-mcp.md) when changing exposure, transport, admission, discovery or invocation in Arc. For wiring an application's operation rather than changing the framework, use `cratis-arc-expose-mcp-operation`.
