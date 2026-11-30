<!-- cratis-ai-managed: skills/cratis-chronicle-inspect-observer/references/elixir.md -->
# Inspect the selected supervised client

In the running application, use the same supervised client and namespace as the write for **both** reads. For example, when the write uses the configured namespace of `:bank_chronicle`:

```elixir
opts = [client: :bank_chronicle]
Cratis.Chronicle.Observers.get_all(opts)
```

If the write used a namespace override, add that same `:namespace` to `opts`. On `{:ok, observers}`, find the configured observer ID. If present, read `Cratis.Chronicle.FailedPartitions.get_for(observer_id, opts)` and inspect only failures for the affected partition. Report a lookup error as an error rather than an empty list. Do not switch to the default client if an explicitly named client is unavailable.
