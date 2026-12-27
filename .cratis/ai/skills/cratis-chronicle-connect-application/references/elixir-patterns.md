<!-- cratis-ai-managed: skills/cratis-chronicle-connect-application/references/elixir-patterns.md -->
# Elixir: ask what a scope usually does (behavior patterns)

The kernel can mine established behavior from recorded events. `Cratis.Chronicle.Patterns` only queries those answers; nothing is mined in your node. An answer is an inference about the past, **not a prediction or a permission**. An empty list is an answer ("nothing is established"), not a failure; do not fill the gap. Names below are illustrative.

```elixir
alias Cratis.Chronicle.Patterns
alias Cratis.Chronicle.Patterns.FacetName

{:ok, patterns} = Patterns.get_patterns_at("dispatcher-17", nil, also_constraining: %{FacetName.aggregate_type() => "Parcel"})

for pattern <- patterns do
  {pattern.facets[FacetName.command_type()], pattern.confidence, pattern.occurrences}
end
```

The first argument is the scope (grouping key): a string, usually a user identity, not an event source ID.

| Call | Answers |
| --- | --- |
| `get_patterns_at(scope, moment \\ nil, opts)` | Default. What the scope usually does at this moment. `moment` is a `DateTime` (`nil` means now in UTC, so pass the user's local `DateTime` whenever the question is about a person); `Day` and `TimeBucket` come from the moment's **own offset**, not UTC. `also_constraining: %{facet => value}` adds facets to the question |
| `get_usual_actions(scope, context \\ %{}, opts)` | What is usually done in a hand-built context; at most one answer per action |
| `get_patterns(scope, context \\ %{}, opts)` | Which established patterns describe a hand-built context |
| `get_patterns_for_scope(scope, opts)` | Every pattern mined for the scope |
| `get_scopes(opts)` | `{:ok, [scope_id]}` known in the namespace |
| `time_bucket(datetime)` | The kernel's part-of-day rule: `:early_morning` (05–08), `:morning` (08–11), `:midday` (11–14), `:afternoon` (14–17), `:evening` (17–22), `:night` (22–05). Never write your own copy: a different rule asks about slots that were never mined and looks like "nothing established" |

- **An added facet is not a filter:** in `get_patterns_at` and `get_usual_actions` a pattern that names an action answers when everything else it was established on appears in the question (a pattern established on nothing else answers only an empty question). A pattern established only on the day and time bucket therefore still answers a question that also names the aggregate type. Read `facets` to see what each row was established on, and keep only the actions the application offers in that situation before showing them.
- **Facets:** use the `FacetName` functions as map keys: `command_type`, `initiator_type`, `initiator_id`, `on_behalf_of`, `caused_by_command`, `correlation_root_id`, `aggregate_type`, `year`, `month`, `day`, `time_bucket`. Values are strings.
- **Options:** every call takes `:client` and `:namespace`. `get_patterns`, `get_usual_actions` and `get_patterns_at` also take `:minimum_confidence` (`0.0` to `1.0`) and `:max_results`, which default to the server's settings; `get_patterns_for_scope` and `get_scopes` do not send them.
- **Rows:** `%Patterns.BehaviorPattern{grouping_key, facets, occurrences, confidence, support, weight, first_seen, last_seen}`. The action a row answers for is its `command_type` facet; a row without it only describes a situation.
- **Errors:** `{:error, :not_connected}` while the client has no channel; other failures are `{:error, reason}`; a client name that was never started raises `ArgumentError`. An error is never turned into an empty answer.
- Querying every pattern of a store regardless of scope is not exposed.
- Scope IDs and actor facets are query input, not credentials, and can be personal data.
