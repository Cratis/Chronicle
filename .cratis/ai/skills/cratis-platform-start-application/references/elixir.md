<!-- cratis-ai-managed: skills/cratis-platform-start-application/references/elixir.md -->
# Start an Arc application in Elixir

## Not supported in this SDK

There is no `cratis new` application template for Elixir. Create a Phoenix or Plug service, then
configure and verify the Arc HTTP host with `cratis-arc-host-application` (where installed). If that skill is not
installed, run this from the new project root (replace `pi` with your harness):

```sh
cratis ai install --profiles cratis/arc/elixir --harnesses pi --languages elixir
```
