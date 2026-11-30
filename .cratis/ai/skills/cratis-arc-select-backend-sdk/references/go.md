<!-- cratis-ai-managed: skills/cratis-arc-select-backend-sdk/references/go.md -->
# Go: check a typed command reply

In an empty directory with Go 1.26 or later run `go mod init example.org/library` and `go get github.com/cratis/arc.go`. Save this as `register_author_test.go`:

```go
package library_test

import (
    "context"
    "testing"

    "github.com/cratis/arc.go/commands"
)

type RegisterAuthor struct{ Name string }
type AuthorRegistered struct{ Name string }

func (c RegisterAuthor) Handle(context.Context) (AuthorRegistered, error) {
    return AuthorRegistered{Name: c.Name}, nil
}

func TestNativeReply(t *testing.T) {
    var registry commands.Registry
    if err := commands.Register(&registry, commands.Handle(RegisterAuthor.Handle)); err != nil {
        t.Fatal(err)
    }
    pipeline, err := registry.Build(commands.PipelineOptions{})
    if err != nil { t.Fatal(err) }
    result, err := commands.Execute[AuthorRegistered](context.Background(), pipeline, RegisterAuthor{Name: "Aster"})
    if err != nil { t.Fatal(err) }
    value, ok := result.Response()
    if !result.IsSuccess() || !ok || value.Name != "Aster" { t.Fatal("missing author reply") }
}
```

Run `go mod tidy` and `go test -run TestNativeReply .`. Expect `PASS`. The returned `AuthorRegistered` is a typed response; this handler does not append a Chronicle event.

The Chronicle integration and tools are separate Go modules. Do not assume they are published with the root module. To try the integration, download the source archive from the [Arc.Go Releases page](https://github.com/Cratis/Arc.Go/releases/latest) and follow **Run the task-board example** in the release's Go Chronicle integration guide. The recipe starts a development kernel and runs the example from `integrations/chronicle` with `GOWORK=off`; no workspace file is needed. The standalone pipeline above does not need either nested module.
