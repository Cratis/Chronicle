<!-- cratis-ai-managed: skills/cratis-engineering-work-in-direct/references/connect-client.md -->
# Connect a client to Cratis Direct

Read this when the `direct` server's tools are not listed in an interactive or registered session. A worker never needs it: Direct supplies its tools.

Connecting is opt-in for each person and each client. The person must be an active member of the organization in Direct and must sign in from a browser; Direct issues no static key, so a script or CI job cannot connect. Add the server to the person's own client configuration, not to an MCP configuration file committed to the repository, so that connecting stays each person's choice. The server being connected is not what makes a repository governed.

## Address

```text
https://app.cratis.direct/mcp
```

Every client uses this address, over streamable HTTP with OAuth sign-in. Name the server `direct`.

## Add the server

Choose the entry for the client in use.

- **Claude Code.** Run `claude mcp add --transport http direct https://app.cratis.direct/mcp`, then run `/mcp`, choose `direct` and select **Authenticate**.
- **Codex.** Add the server to `~/.codex/config.toml`, then run `codex mcp login direct`:

  ```toml
  [mcp_servers.direct]
  url = "https://app.cratis.direct/mcp"
  ```

- **pi.** Add the server to `~/.pi/agent/mcp-adapter.json` (not `mcp.json`, which ignores the `oauth` settings), run `/reload`, then call the adapter's `mcp` tool with `{ action: "auth-start", server: "direct" }`. Use `/mcp-auth direct` when pi runs on a remote machine. A plain address without the `oauth` block fails with `Incompatible auth server: does not support dynamic client registration`.

  ```json
  {
    "mcpServers": {
      "direct": {
        "url": "https://app.cratis.direct/mcp",
        "oauth": {
          "clientMetadataUrl": "https://docs.cratis.direct/mcp/clients/pi.json",
          "redirectUri": "http://127.0.0.1:{port}/callback"
        }
      }
    }
  }
  ```

- **Another client.** Any client that supports a remote MCP server with OAuth and identifies itself with a client metadata document needs only the address. A client that can only send a fixed header cannot connect.

## Approve access

At sign-in the person approves what the client may do. Ask for only what the task needs; a client that asks for nothing gets read access.

| Approve | Needed for |
|---|---|
| `direct:mcp:read` | Reading work, issues, journeys, gates, evidence and product knowledge |
| `direct:mcp:content.write` | Filing issues, asking and answering questions, supplying gate explanations, asking Direct to start governed work |
| `direct:mcp:work` | Commenting on and labeling issues; the claim tools of a registered session |
| `direct:mcp:story.read` | Reading stories and their issues |
| `direct:mcp:story.write` | Creating or updating stories and filing their issues |
| `direct:mcp:decisions.read` | Reading decision records |
| `direct:mcp:decisions.propose` | Proposing decision records; a person decides whether to accept them |

To change the access, the person signs in again and approves different access. One sign-in covers every organization the person belongs to. A call uses the default organization unless the client pins it with an `X-Organization` header.

## Check the connection

List the client's MCP tools. Done when names starting with `direct_` appear and `direct_my_work` returns a result.

| Observed | Do this |
|---|---|
| `401` and no browser opens | The client does not support OAuth for remote servers. Update it or use one that does. |
| `401` after it worked | The sign-in expired and could not be renewed. The person authenticates again. |
| `403` with `insufficient_scope` | The response names the missing access. The person authenticates again and approves it. |
| `403` saying the person is not an active member | An administrator invites the person, who accepts in Direct and connects again. |
| `organization_required` or results from another organization | Send `X-Organization` with the intended organization, or ask the person whether to set the default with `direct_switch_organization`. |
| `404` from the address | Check that the address is exactly `https://app.cratis.direct/mcp`. |
