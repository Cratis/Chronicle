<!-- cratis-ai-managed: skills/cratis-screenplay-author-extension/references/elixir.md -->
# Elixir extension backend

Not supported in this SDK: there is no Elixir extension SDK.

- **Default:** implement the protocol in Elixir with a gRPC library; see [the protocol without an SDK](protocol.md). The backend runs in the Container tier from an image the deployment configures for the system. Verify webhook signatures by computing HMAC-SHA256 over the raw body with `:crypto.mac/4`, encoding it as lowercase hex, and comparing in constant time.
- **When the team accepts a second language for the backend:** `cratis extension new --backend csharp|typescript|kotlin|go` scaffolds a working, tested backend on an SDK; its generated source shows the API. Among the SDKs, only C# can pass a correlation key with a trigger, which an ability call needs to resume a waiting workflow run. No SDK's HTTP route handler can raise a trigger.

Frontend components are always TypeScript (see Frontend components in the skill).
