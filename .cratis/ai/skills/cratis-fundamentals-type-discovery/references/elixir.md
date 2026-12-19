<!-- cratis-ai-managed: skills/cratis-fundamentals-type-discovery/references/elixir.md -->
# Type discovery in Elixir

Not supported in this SDK: a type universe, implementation sets, dependency injection and convention binding. Instead, define the contract as a behaviour and list the implementing modules explicitly in application configuration. Arc's own module scan finds only Arc artifacts, not implementations of your behaviours.

Names in the example are illustrative.

```elixir
defmodule MyApp.Exports.Format do
  @callback can_handle?(media_type :: String.t()) :: boolean()
  @callback render(summary :: map()) :: String.t()
end

# config/config.exs
config :my_app, :export_formats, [MyApp.Exports.Csv, MyApp.Exports.Json]

defmodule MyApp.Exports do
  def export(summary, media_type) do
    formats = Application.fetch_env!(:my_app, :export_formats)

    case Enum.filter(formats, & &1.can_handle?(media_type)) do
      [format] -> {:ok, format.render(summary)}
      [] -> {:error, :unsupported_media_type}
      _ -> {:error, :ambiguous_export_format}
    end
  end
end
```

- Add each new module to the configured list. It is the composition root that discovery replaces in C#.
- Declare `@behaviour MyApp.Exports.Format` in each implementation, so the compiler warns about missing callbacks.
