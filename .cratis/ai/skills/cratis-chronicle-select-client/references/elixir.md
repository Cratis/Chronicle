<!-- cratis-ai-managed: skills/cratis-chronicle-select-client/references/elixir.md -->
# Select the Elixir application dependency

For a Mix application that supervises Chronicle work, add `:cratis_chronicle` to `deps` using the dependency declaration from its latest Hex release. Run `mix deps.get` in the application.

Inspect `mix deps`: the application client should resolve its own `:cratis_chronicle_contracts` requirement. If only the contracts package is present, add the application dependency rather than starting generated message modules as workers. Verify that the supervised application performs its intended operation against a disposable namespace before deployment.
