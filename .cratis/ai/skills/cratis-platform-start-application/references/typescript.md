<!-- cratis-ai-managed: skills/cratis-platform-start-application/references/typescript.md -->
# Start an Arc application in TypeScript

## Contents

- Prerequisites
- Create and run
- Follow the sample slice
- Without the template

## Prerequisites

Node.js `^22.19.0` or `>=24`, Corepack (`corepack enable`) and Docker with the Compose plugin.

## Create and run

`cratis new --language typescript -n MyApp` creates a full-stack application: Arc on Node with Chronicle and MongoDB, a React and Vite frontend and the Authors sample slice.

Run `./run.sh` in `MyApp`, or `corepack enable && yarn install && docker compose up -d && yarn dev`. `yarn dev` generates the proxies and starts the backend (port 8080) and Vite together. Open `http://127.0.0.1:9000/demo`, register an author and watch the listing update. Commit `yarn.lock` after the first install. Done when the registered author appears in the listing.

Vite proxies `/.cratis` and `/api` to Arc. To use another backend port, set `PORT` before `yarn dev`.

## Follow the sample slice

- `Features/Authors/Registration/Registration.ts` handles `RegisterAuthor` and appends `AuthorRegistered`.
- `Features/Authors/Listing/Listing.ts` projects the registered names into the `Author` read model and exposes an observable query.
- `Authors/` holds the React dialog and listing, which import generated proxies. `yarn generate-proxies` writes them; never edit them.

The sample commands run without authentication on loopback. Configure authentication and authorization before others can reach it (`cratis-arc-authorize-request`, profile `cratis/application`).

## Without the template

For an existing Node server, configure and verify the Arc HTTP host with `cratis-arc-host-application` (where installed). If that skill is not installed, run this from the new project root (replace `pi` with your harness):

```sh
cratis ai install --profiles cratis/arc/server-typescript --harnesses pi --languages typescript
```
