<!-- cratis-ai-managed: skills/cratis-platform-contribute-change/references/elixir.md -->
# Contribute to the Elixir SDKs

## Entry checks

- **Chronicle.Elixir** - `mix deps.get`, `mix format --check-formatted`, `mix compile --warnings-as-errors`, `mix test` in the owning Mix project.
- **Arc.Elixir** - in `Source/arc` (or the owning integration package), run `mix deps.get`, `mix format --check-formatted`, `MIX_ENV=test mix compile --warnings-as-errors`, `mix test`. For shipped changes affecting samples or the wire/proxy boundary, run `Samples/run-tests.sh` and `ContractTests/run.sh` from the root, respectively.

If an Arc query result changes, the contract check must verify deterministic generated proxies, compilation with strict TypeScript against the published frontend packages and a call against the running server. Passing Mix tests alone is not proof of proxy compatibility.

## Documentation gates

Run the owning SDK's Python check from the repository root: `validate-client-snippets.py` in Chronicle's Documentation folder compiles client snippets; `verify-snippets.py` in Arc's Documentation folder checks excerpts against their sources.
