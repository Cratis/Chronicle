<!-- cratis-ai-managed: skills/cratis-chronicle-select-client/references/go.md -->
# Select the Go module for the host

For a standalone service using Go 1.26, add the application module in the service's module directory. For example:

```sh
go get github.com/cratis/chronicle.go
```

Inspect the resolved module graph: the client module, not just generated protocol types, should be available to the worker. If Arc owns the host, `github.com/cratis/arc.go/integrations/chronicle` is a separate module. Choose the standalone client unless the host has a separately released integration module. A release of the Arc root module does not release the nested module. Verify the required operation against the intended kernel.
