<!-- cratis-ai-managed: skills/cratis-platform-start-application/references/typescript.md -->
# Start an Arc application in TypeScript

## Not supported in this SDK

There is no `cratis new` template with a TypeScript backend. For a TypeScript server, create a Node
project, then configure and verify the Arc HTTP host with `cratis-arc-host-application` (where installed). If that skill
is not installed, run this from the new project root (replace `pi` with your harness):

```sh
cratis ai install --profiles cratis/arc/server-typescript --harnesses pi --languages typescript
```

If TypeScript is only the frontend, scaffold for the chosen backend language instead. The `cratis`
template already includes a React frontend that calls the backend through generated proxies.
