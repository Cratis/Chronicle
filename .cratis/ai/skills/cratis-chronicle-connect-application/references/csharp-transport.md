<!-- cratis-ai-managed: skills/cratis-chronicle-connect-application/references/csharp-transport.md -->
# Transport and credentials

Use `Cratis.Chronicle` and `Cratis.Chronicle.Connections`. A direct endpoint uses `chronicle://dispatch.internal` (port 35000 if omitted); a comma-separated host list targets several servers. Use `chronicle+srv://dispatch.internal` for DNS SRV discovery, and `srvNameServer` for private DNS. Do not log the URI, query, or builder; use `ChronicleConnectionString.Redacted` on the parsed instance.

```csharp
var endpoint = new ChronicleConnectionStringBuilder()
    .WithHost(kernelHost)
    .WithCredentials(clientId, clientSecret)
    .ToConnectionString();
var options = ChronicleOptions.FromConnectionString(endpoint);
options.Tls.SkipCertificateValidation = false;
```

Load the ID and secret at runtime. Use `.WithApiKey(apiKey)` instead of `.WithCredentials(...)` for API-key authentication. `.WithoutAuthentication()` (`auth=none`) is for deliberately anonymous kernels only. For a custom OAuth authority, token endpoint or requested scope set `options.Authentication.Authority`, `.TokenEndpoint` or `.Scope` to the provider's values. For a matching local kernel only, `ChronicleOptions.FromDevelopmentConnectionString()` supplies localhost and development credentials.

| When | Configuration |
|---|---|
| Internal CA or mutual TLS | `options.Tls.CaCertificatePath = caPath` supplies the trusted chain; `options.Tls.CertificatePath = pfxPath` and `options.Tls.CertificatePassword = password` supply the client certificate. URI equivalents: `caCertificatePath`, `certificatePath`, `certificatePassword`. |
| Shared endpoint | Set `skipTlsValidation=false` or `Tls.SkipCertificateValidation = false`; validation is skipped by default. `disableTls=true` selects plaintext, not a solution for certificate errors. |
| Multiple servers | `loadBalancer=round-robin` rotates instead of the default `least-connections`; `random` samples a server. For custom selection assign `options.LoadBalancerStrategy = strategy` implementing `ILoadBalancerStrategy`. |
| A slow connection handshake | `options.ConnectTimeout = 15` (seconds, default 5). Independent of waiting for artifact registration. |
| Long unary calls | `options.DefaultCallDeadline = TimeSpan.FromMinutes(5)` (default 60 s; `Timeout.InfiniteTimeSpan` disables). Streams and known long waits, such as observer completion and startup registration, have none. An expired call throws `CallDeadlineExceeded` with an unknown outcome. |
| Independently verified compatibility | `options.SkipCompatibilityCheck = true` skips negotiation. Otherwise an incompatible kernel fails the connect with `IncompatibleServerException`, whose message lists the endpoint, kernel release and each incompatibility: align the releases; do not retry or catch it. |
| No long-lived session | `options.SkipKeepAlive = true` disables the keepalive stream/watchdog. Prefer a workload preset for tools. |
| Large gRPC payloads | `options.MaxReceiveMessageSize = 128 * 1024 * 1024` raises inbound bytes only; use `MaxSendMessageSize` separately for outbound. Both default to 100 MiB. Keep limits bounded. |

Use `store.Connection.Lifecycle.OnConnected` / `OnDisconnected` for session notifications, not registration readiness. Use the host's logging providers, or pass `loggerFactory: loggerFactory` when constructing an owned `ChronicleClient(options, ...)`.
