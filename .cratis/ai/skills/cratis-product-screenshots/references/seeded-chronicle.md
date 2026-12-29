<!-- cratis-ai-managed: skills/cratis-product-screenshots/references/seeded-chronicle.md -->
# Build a Chronicle store to photograph

An empty store shows nothing and a real one is not publishable. Start a throwaway Chronicle from the development image, seed it with a tiny invented domain, and read the state back before any capture.

## Start a container the script owns

The development image bundles MongoDB and the browser Workbench, and serves both client connections and the Workbench over HTTPS on container port 35000. Let Docker choose a free loopback port, and address the container only by the ID that `docker run` returned: a name or a fixed port can belong to someone else's container.

```bash
set -euo pipefail
[ -z "${DOCKER_HOST:-}" ] || { echo "DOCKER_HOST is set: not the local daemon" >&2; exit 1; }
case "$(docker context inspect --format '{{.Endpoints.docker.Host}}')" in
  unix://*) ;;
  *) echo "the Docker context is not a local socket" >&2; exit 1 ;;
esac
cid="$(docker run --pull=always -d --ulimit nofile=65536:65536 \
  -p 127.0.0.1::35000 cratis/chronicle:latest-development)"
trap 'docker rm -f "$cid" >/dev/null' EXIT
endpoint="$(docker port "$cid" 35000/tcp)"
case "$endpoint" in
  127.0.0.1:*) ;;
  *) echo "unexpected binding: $endpoint" >&2; exit 1 ;;
esac
docker inspect --format '{{.Image}}' "$cid"
for attempt in $(seq 1 60); do
  [ "$(docker inspect --format '{{.State.Running}}' "$cid")" = true ] || { docker logs "$cid" >&2; exit 1; }
  [ "$(curl -sk --noproxy '*' -o /dev/null -w '%{http_code}' "https://$endpoint/health")" = 200 ] && break
  [ "$attempt" -lt 60 ] || { docker logs "$cid" >&2; exit 1; }
  sleep 2
done
```

- **Fail closed.** `set -e` stops the script when `docker run` fails, so nothing later probes a port or seeds a server the script did not start. Seed and capture in this same script, or pass `cid` and `endpoint` on explicitly; never rediscover the container by name or image.
- **Local daemon only.** Use a trusted Docker daemon on this machine. The two checks at the top refuse a redirected daemon or a context that is not a local socket, where "loopback" would be another machine.
- **The endpoint is the container's.** `-p 127.0.0.1::35000` has Docker pick a free host port on IPv4 loopback, and `docker port "$cid"` reads back the exact `127.0.0.1:<port>` bound to this container. Use that address for every probe, client, CLI call and browser URL. Never write `localhost`: it can resolve to the IPv6 loopback address, where a different server may be listening on the same port.
- **No proxy.** `--noproxy '*'` makes `curl` connect directly, so a configured proxy cannot answer for the container. Keep checking that this container is still running while waiting for health.
- **Clean up by ID.** The `trap` removes this container when the script exits, including on failure. Never remove a container by name or pattern.
- `docker inspect` prints the image ID the floating tag resolved to. Keep it with the shot definition; the tag alone does not identify what was photographed.
- `--ulimit nofile` raises the open-file limit to the minimum the bundled MongoDB needs (64000). Below it the entrypoint only prints a warning to `docker logs` and starts anyway, so a later MongoDB failure does not point back here.
- The image generates a self-signed certificate, which is why `curl` needs `-k` here. Skip certificate checks only for this endpoint.

## Seed a tiny domain

Write the seed as a small client program kept with the publishing project. Follow `cratis-chronicle-connect-application` and `cratis-chronicle-record-event` (both in `cratis/chronicle`) for the client code; this page covers only what makes a seed photogenic and repeatable.

- **Invented and recognizable.** A handful of event types and a few dozen events from an obviously fictional domain. Use reserved example domains for any email or web address, and no real person or organization.
- **Stable identifiers.** Use domain keys the seed chooses, such as a catalog number or a handle, as event source identifiers, so the same rows appear on every run. Generated identifiers and timestamps still change; never promise a byte-identical frame.
- **One store, one namespace** created for the shot, with names that read well in the frame.
- **A connected client when the shot shows observers.** Observers of a client that has exited can be reported as disconnected. Keep the seed program running while capturing when the frame should show active observers.
- **A real fault when the shot shows a failure.** Have one observer in the seed throw for one chosen event source, and enable that fault before the client connects, because Chronicle retries a failed partition by itself and the failure can clear before the capture. `cratis-chronicle-inspect-observer` (in `cratis/chronicle/client-dotnet`) describes the retry behavior.

## Read the state back from a clean shell

The CLI resolves its server from `--server`, then the `CHRONICLE_CONNECTION_STRING` environment variable, then the active context in the home directory, then a default local address. A capture shell that inherits a context or that variable can therefore read, or show, a real server. Run every read and every recording in an environment that has only what the shot needs. This wrapper is for a macOS or Linux shell; see the Windows note in [terminal clips](terminal-clips.md).

```bash
shot() {
  env -i PATH="$PATH" TERM="${TERM:-xterm-256color}" HOME="${scratch:?}/home" \
    CRATIS_NO_UPDATE_CHECK=1 CHRONICLE_CONNECTION_STRING="${demo_server:?}" "$@"
}
mkdir -p "$scratch/home"
shot cratis chronicle event-stores list -o plain
shot cratis chronicle observers list -e "${demo_store:?}" -n "${demo_namespace:?}" -o plain
shot cratis chronicle failed-partitions list -e "$demo_store" -n "$demo_namespace" -o plain
shot cratis chronicle events tail -e "$demo_store" -n "$demo_namespace" -o plain
```

- `demo_server` is a `chronicle://` connection string whose host and port are exactly `$endpoint`. With an empty home there is no saved context, so the connection string has to carry the client credentials itself; a string without them is refused with an authentication error. On the development image, use the development client that Chronicle's connection-string documentation gives for local work. Keep the string in the environment, as above, so it never appears in a typed command or a frame.
- `env -i` also removes the variables by which the CLI detects a coding agent and switches to compact JSON.
- **Check the store name first.** A read against a store name that does not exist succeeds with an empty list, and can leave an empty store of that name on the server, which then appears in the Workbench store picker. Confirm the name with `event-stores list` before trusting an empty result; an empty list is not a healthy store.
- **Healthy take:** every seeded observer is listed in its expected state and the failed-partitions list is empty.
- **Faulted take:** the failed-partitions row names the expected observer and partition.
- Record the tail sequence number and the failed-partition rows before and after capturing. Equal values are the evidence that capturing changed nothing.

## Rejected append versus failed partition

A constraint violation is returned to the appender, and the rejected event is not stored. A failed partition is recorded when an observer fails while handling a stored event. Neither implies the other. Show a rejection only after the seed program observed one on this store, and keep it a separate shot. `cratis-chronicle-constrain-append` (in `cratis/chronicle`) owns how a constraint is declared.
