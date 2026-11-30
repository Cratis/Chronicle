<!-- cratis-ai-managed: skills/cratis-arc-host-application/references/go.md -->
# Start a Go host

Create the builder with `builder, err := arc.NewBuilder(arc.Options{})`. Before `builder.Build()`, register each model-bound command, for example `commands.Register[Greet](builder, commands.Handle(Greet.Handle))` for a command whose `Handle` returns a greeting. Return registration and build errors instead of starting a partially configured host.

Let `app.Run(ctx, "127.0.0.1:8080")` own the listener. Invoke the greeting command with a known name and check the returned greeting.

## Choose an embedded handler when the listener already exists

If another HTTP server owns the listener, call `app.Start(ctx)` before mounting Arc as an `http.Handler`; do not also call `Run`. At shutdown, start HTTP server shutdown and `app.Shutdown(cleanupCtx)` concurrently with fresh bounded contexts, then wait for both. Otherwise HTTP shutdown can wait on live streams that Arc has not canceled yet.
