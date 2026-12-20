<!-- cratis-ai-managed: skills/cratis-multi-service-local-orchestration/references/docker-compose.md -->
# Docker Compose for several Cratis services

## Contents

- Kernel-only file
- Full file
- What each part is for
- Per-service settings
- Checks

## Kernel-only file

One development-image kernel for services started from the IDE or shell. This is the
shape Stage renders as the root `docker-compose.yml`, except that Stage pins the image tag
to the Chronicle package version (`<version>-development`) and this example binds the
ports to the local machine:

```yaml
services:
  chronicle:
    image: cratis/chronicle:latest-development
    ports:
      - "127.0.0.1:27017:27017"
      - "127.0.0.1:35000:35000"
    volumes:
      - chronicle-data:/data/db
      - chronicle-config:/data/configdb
    healthcheck:
      test: ["CMD", "curl", "--fail", "--silent", "--show-error", "--insecure", "--http2", "https://localhost:35000/health"]
      interval: 5s
      timeout: 5s
      retries: 30
      start_period: 10s

volumes:
  chronicle-data:
  chronicle-config:
```

- Named volumes keep the bundled database across `docker compose down` and `up`; only
  `docker compose down --volumes` empties it.
- The health check uses `--insecure` because the certificate is self-signed and
  `--http2` because the port multiplexes gRPC and HTTP.
- If the kernel logs that the embedded MongoDB's open-file limit is below the minimum,
  add `ulimits: { nofile: { soft: 65536, hard: 65536 } }` to the service.
- Services use `chronicle://chronicle-dev-client:chronicle-dev-secret@localhost:35000`
  and `mongodb://localhost:27017/?directConnection=true`.

Done when `docker compose ps` shows `chronicle` healthy.

## Full file

Two services, `ordering` and `billing`, each built from its own Dockerfile, on one
Chronicle kernel backed by a single-node MongoDB replica set. The Chronicle image is
the development image without bundled MongoDB, so it uses the replica set below and
accepts the well-known development client.

Start from the repository root. Supply `Source/Ordering/Dockerfile` and
`Source/Billing/Dockerfile`: Stage does not render them. Each Dockerfile builds its
service from the repository-root context so that restore and build can see the shared
build files. Keep required files in the context, including any local contracts projects.
Each image must start its service listening on the container network (for these mappings,
`0.0.0.0:8080`, not loopback; for a Stage ASP.NET Core host set
`ASPNETCORE_URLS=http://0.0.0.0:8080` unless the host configures its listener explicitly).

Services reach the kernel by its service name, `chronicle`, on port 35000, with the
development client's credentials. The kernel's generated certificate names `chronicle`
but is self-signed and new on every start, so validation is turned off explicitly for
this local kernel only.

```yaml
services:
  mongodb:
    image: mongo
    command: ["mongod", "--replSet", "rs0", "--bind_ip_all"]
    volumes:
      - mongodb-data:/data/db
    healthcheck:
      test: ["CMD", "mongosh", "--quiet", "--eval", "db.adminCommand('ping')"]
      interval: 5s
      timeout: 5s
      retries: 30

  mongodb-init:
    image: mongo
    depends_on:
      mongodb:
        condition: service_healthy
    restart: "no"
    command:
      - mongosh
      - --host
      - mongodb
      - --quiet
      - --eval
      - |
        try {
          const status = db.adminCommand({ replSetGetStatus: 1 });
          if (!status.ok) { throw new Error(JSON.stringify(status)); }
        } catch (error) {
          if (error.code !== 94) { throw error; }
          const result = rs.initiate({ _id: 'rs0', members: [{ _id: 0, host: 'mongodb:27017' }] });
          if (!result.ok) { throw new Error(JSON.stringify(result)); }
        }

  chronicle:
    image: cratis/chronicle:latest-development-slim
    depends_on:
      mongodb-init:
        condition: service_completed_successfully
    environment:
      Cratis__Chronicle__Storage__Type: MongoDB
      Cratis__Chronicle__Storage__ConnectionDetails: mongodb://mongodb:27017/?replicaSet=rs0&directConnection=true
      Cratis__Chronicle__Health__Port: "8080"
      Cratis__Chronicle__Health__Tls: "false"
      Cratis__Chronicle__Health__Exclusive: "true"
    healthcheck:
      test: ["CMD", "curl", "-fsS", "http://localhost:8080/health"]
      interval: 5s
      timeout: 5s
      retries: 60
    ports:
      - "127.0.0.1:35000:35000"

  ordering:
    build:
      context: .
      dockerfile: Source/Ordering/Dockerfile
    depends_on:
      chronicle:
        condition: service_healthy
    environment:
      Cratis__Chronicle__ConnectionString: chronicle://chronicle-dev-client:chronicle-dev-secret@chronicle:35000?skipTlsValidation=true
      Cratis__Chronicle__EventStore: Ordering
      Cratis__MongoDB__Server: mongodb://mongodb:27017/?replicaSet=rs0&directConnection=true
      Cratis__MongoDB__Database: Ordering
    ports:
      - "127.0.0.1:5101:8080"

  billing:
    build:
      context: .
      dockerfile: Source/Billing/Dockerfile
    depends_on:
      chronicle:
        condition: service_healthy
    environment:
      Cratis__Chronicle__ConnectionString: chronicle://chronicle-dev-client:chronicle-dev-secret@chronicle:35000?skipTlsValidation=true
      Cratis__Chronicle__EventStore: Billing
      Cratis__MongoDB__Server: mongodb://mongodb:27017/?replicaSet=rs0&directConnection=true
      Cratis__MongoDB__Database: Billing
    ports:
      - "127.0.0.1:5102:8080"

volumes:
  mongodb-data:
```

## What each part is for

- **Replica set first.** Chronicle needs MongoDB transactions and change streams,
  which a standalone `mongod` does not provide. `mongodb-init` initiates the set if
  its status reports `NotYetInitialized` (code 94), leaving an initialized set intact
  on later runs. `directConnection=true` keeps the driver on the address it was given.
- **Health-gated kernel.** The dedicated health port serves `/health` over plain
  HTTP/1.1; `Health__Exclusive` makes it answer nothing else, and it is not
  published. The image ships `curl` for the check. Services wait for
  `service_healthy`; the client would also reconnect on its own.
- **Ports.** Publish only the kernel's 35000 and the services' HTTP ports, bound
  to `127.0.0.1`, because the development image accepts well-known credentials.
  Leave every other port unpublished, including the kernel's silo and gateway ports;
  containers have separate network namespaces, so equal defaults do not collide.
- **Image choice.** The development image bundles MongoDB and suits a kernel alone;
  with external storage use the development-slim image. The production image has
  no development client. Plan for configured storage, a certificate for TLS listeners
  and an encryption certificate for internal authentication; see
  `cratis-chronicle-deploy-kernel` for exceptions.

## Per-service settings

| Setting | Value |
| --- | --- |
| `Cratis__Chronicle__ConnectionString` | The kernel's service name and port inside the network, with the development credentials and `skipTlsValidation=true` locally; a per-service client and validation against a trusted certificate elsewhere |
| `Cratis__Chronicle__EventStore` | The service's own store name, equal to the store its contracts are marked with |
| `Cratis__MongoDB__Server`, `Cratis__MongoDB__Database` | The replica set, and the service's event-store name as the database |
| Host port | A distinct port per service, bound to `127.0.0.1` |

See your SDK reference for which settings the host binds and which values it must pass
explicitly. Use the SDK's own development TLS settings if they differ from the example.

## Checks

- `docker compose ps` shows `mongodb-init` exited 0 and every other service healthy
  or running.
- Use the same explicit development connection string at `localhost:35000` for the
  CLI store and subscription checks in Verify the local system. Confirm `Ordering`
  and `Billing` are present, regardless of other initialized stores.
- `docker compose restart chronicle`: both services reconnect and forwarding resumes
  without restarting them.
