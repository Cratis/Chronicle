<!-- cratis-ai-managed: skills/cratis-chronicle-select-client/references/csharp.md -->
# Select the .NET application client

For a standalone .NET worker, run this from the worker project directory:

```sh
dotnet add package Cratis.Chronicle
```

Restore and build the worker. Its dependency graph should include the application client, not just contracts. Then exercise the operation the worker needs against a disposable namespace on the intended kernel. A successful restore says nothing about whether that kernel accepts the operation.
