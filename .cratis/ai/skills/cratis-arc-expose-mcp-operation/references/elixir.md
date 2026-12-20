<!-- cratis-ai-managed: skills/cratis-arc-expose-mcp-operation/references/elixir.md -->
# Expose an Arc operation as an MCP tool in Elixir

Not supported in this SDK: an Arc MCP endpoint, tool catalog, MCP scopes, tool authorizers and the tool-call audit. Do not adapt the C# reference or export HTTP operations as tools automatically.

Do this instead: keep the command or query on its normal Arc transport with its own authorization, and let a separately owned and separately secured service publish the tool. That service authenticates the MCP caller itself and calls the operation as an ordinary authorized client; it must not forward the MCP caller's bearer token.
