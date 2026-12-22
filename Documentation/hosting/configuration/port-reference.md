---
title: Port reference for Cratis Chronicle Server
description: Cratis Chronicle Server exposes ports for gRPC, HTTP, Orleans clustering and optional health probes, with TLS defaults and firewall guidance.
---
Chronicle Server exposes the following ports:

## Example configuration

```json
{
  "port": 35000
}
```

| Port | Service | Description |
| --- | --- | --- |
| 11111 | Orleans Silo | Internal Orleans clustering |
| 30000 | Orleans Gateway | Client connections to Orleans cluster; enabled by default, disabled with `clustering.gatewayEnabled=false` |
| 35000 | Chronicle | By default, gRPC (HTTP/2) and Workbench, REST API, OAuth and health (HTTP/1.1) over TLS; HTTP/2-only h2c if `tls.enabled=false` |

The Orleans ports, 11111 and 30000, do not use Chronicle's HTTP authentication, so they must not be publicly reachable; see [Clustering network boundaries](clustering.md#listener-and-network-boundaries).

TLS is enabled by default. In development, when no certificate is configured, Chronicle generates a self-signed certificate automatically. Explicitly set `tls.enabled=false` only behind an HTTPS proxy forwarding all backend requests using h2c; restrict direct access to the cleartext port. See [TLS](tls.md).

Keep the Orleans silo and gateway ports private to trusted cluster peers and Orleans clients. They are not HTTP/gRPC endpoints and do not use Chronicle's HTTP authentication. HTTP/gRPC-only deployments can set `clustering.gatewayEnabled` to `false`; the silo port is still required for peer nodes. See [Clustering](clustering.md#listener-and-network-boundaries) for explicit interface binding and a NetworkPolicy example.

## Optional dedicated health port

The health endpoint can additionally be published on a dedicated HTTP/1.1 port with TLS optionally disabled — useful for orchestrator and load-balancer probes that cannot validate a self-signed certificate. It is off by default. See [Health Endpoint](health-endpoint.md).

