<!-- cratis-ai-managed: skills/cratis-chronicle-deploy-kernel/references/container-and-kubernetes.md -->
# Container sizing, Kubernetes and crash dumps

## Contents

- Size the container
- Garbage collection settings
- Kubernetes workload
- Probes and stopping
- Disruptions, placement and network
- Replace kernels in Kubernetes
- Crash dumps

Setting names are written as they appear in `chronicle.json`. The environment
form is `Cratis__Chronicle__` plus the path with `__` between segments.

## Size the container

Size from the peak of your own workload, not from a table.

1. Run the real workload with a generous memory limit and no heap setting.
2. Read the container's peak memory, including a cold start against the full
   backlog. Memory follows the number of resident observers, reactors and
   reducers, not the event rate; the `cratis.chronicle.observer.resident`
   gauge reports that number per kernel.
3. Set the memory limit above that peak, with headroom for the next cold
   start. A limit below what the kernel needs gets the container killed.
4. Measure again after a kernel upgrade or when the application adds
   namespaces or observers.

| Kernel | CPU | Memory limit |
| --- | --- | --- |
| Development, test, a kernel per tenant, low event rates | One CPU works, at a clearly lower append rate and slower catch-up | Above the observed peak. As an order of magnitude from a synthetic workload, 512 MiB ran out of memory and 1 GiB left moderate headroom |
| Shared by many namespaces and observers | Two or more. The step from one CPU to two gives the largest gain in append rate and catch-up time | Above the observed peak, with cold-start headroom |

CPU is a cold-start concern. A starting kernel reactivates observers and
catches up, and needs far more CPU than it does at steady state.

- Size the CPU request from the cold-start peak, not from the average.
- Prefer no CPU limit, so a starting kernel can use idle CPU on its node.
- When the platform enforces a CPU limit, set it from the cold-start peak. A
  lower limit starves the thread pool; a kernel that cannot complete a startup
  step stops itself and is restarted, and no probe budget fixes that.

## Garbage collection settings

The production image runs Server GC with dynamic adaptation and a
conserve-memory setting. Keep those defaults; they suit both a small and a
large container. With a container memory limit and no heap setting, the
runtime caps the heap at 75 % of the limit, or at 20 MB when that is larger.

Change a setting only for a measured reason, as an environment variable on the
container. `DOTNET_GC*` values that take a number are **hexadecimal**:
`DOTNET_GCHeapHardLimitPercent=0x4B` is 75 %.

| Variable | Change it when |
| --- | --- |
| `DOTNET_GCHeapHardLimitPercent` | Other processes share the container, so the heap must stay below the default 75 % |
| `DOTNET_gcServer=0` (Workstation GC) | Memory, not CPU, limits a kernel with several CPUs. It lowers peak memory and costs a large share of the append throughput |

Anti-patterns:

- Do not turn dynamic adaptation off (`DOTNET_GCDynamicAdaptationMode=0`): it
  raises memory without raising throughput.
- Do not switch the GC mode on a one-CPU container; in the measured workload
  the mode made no measurable difference with one CPU.
- Do not write a decimal number into a `DOTNET_GC*` variable; `75` is read as
  hexadecimal, not as 75.

## Kubernetes workload

Run the kernel as a **StatefulSet**, although it keeps all state in the
storage backend and needs no persistent volume. A StatefulSet stops a pod
before it creates the replacement, replaces one pod at a time and waits for
readiness, and gives each kernel a stable name in logs and cluster membership.
A single `Localhost` kernel depends on stop-before-start: the replacement
waits for the single-writer lease, which the old kernel releases when it
stops.

| Alternative | When it works |
| --- | --- |
| Deployment, several kernels with `MongoDB` or `Sql` clustering | With the default rolling update |
| Deployment, one `Localhost` kernel | Only with `strategy: Recreate`, or `RollingUpdate` with `maxSurge: 0` and `maxUnavailable: 1`. The default rollout never completes: the new pod waits for the lease while Kubernetes waits for it to become ready. Prefer `Recreate`. Lease standby is the exception that makes the default start-before-stop rollout complete, but it gives up readiness as a rollout gate: validate the image first and keep the previous one ready to roll back to. See [Clustering](configuration.md#clustering) |

The parts of the pod that are specific to the kernel:

```yaml
spec:
  automountServiceAccountToken: false   # the kernel does not call the Kubernetes API
  terminationGracePeriodSeconds: 30
  securityContext:
    runAsNonRoot: true
    runAsUser: 1654                     # the image's user
    runAsGroup: 1654
    fsGroup: 1654
    seccompProfile:
      type: RuntimeDefault
  containers:
    - name: chronicle
      image: cratis/chronicle:<pinned release>
      ports:
        - { name: chronicle, containerPort: 35000 }
        - { name: silo, containerPort: 11111 }
        - { name: health, containerPort: 8080 }
      env:
        - name: POD_IP
          valueFrom: { fieldRef: { fieldPath: status.podIP } }
        - name: Cratis__Chronicle__Clustering__AdvertisedIP
          value: $(POD_IP)
        - name: Cratis__Chronicle__Clustering__GatewayEnabled
          value: "false"
        - name: Cratis__Chronicle__Health__Port
          value: "8080"
        - name: Cratis__Chronicle__Health__Tls
          value: "false"
        - name: Cratis__Chronicle__Health__Exclusive
          value: "true"
        # plus storage, clustering type, TLS and encryption certificate settings
      startupProbe:
        tcpSocket: { port: 35000 }
        periodSeconds: 10
        failureThreshold: 30
      livenessProbe:
        httpGet: { path: /health/live, port: health }
        periodSeconds: 10
        timeoutSeconds: 5
        failureThreshold: 6
      readinessProbe:
        httpGet: { path: /health, port: health }
        periodSeconds: 5
        timeoutSeconds: 5
        failureThreshold: 3
      lifecycle:
        preStop:
          sleep: { seconds: 5 }
      securityContext:
        allowPrivilegeEscalation: false
        readOnlyRootFilesystem: true
        capabilities: { drop: ["ALL"] }
      volumeMounts:
        - { name: tmp, mountPath: /tmp }
  volumes:
    - name: tmp
      emptyDir: { sizeLimit: 256Mi }
```

- **Health port.** Serve probes from a dedicated plaintext health port and
  make it exclusive, so it answers nothing but the health paths. Do not open
  it to other namespaces. See [Health probes](network-and-tls.md#health-probes).
- **Cluster gateway.** Turn it off. Applications connect to Chronicle on port
  35000 only; the gateway is outside Chronicle's authentication and is never
  an application entry point. Allow nothing to reach port 30000.
- **Advertised address.** Take it from the pod IP, so each kernel advertises
  an address its peers can reach.
- **Cluster identity.** `clustering.clusterId` and `clustering.serviceId` are
  identical on every kernel of one cluster, and different for every cluster
  that shares a database.
- **Read-only root filesystem.** Nothing under `/app` is writable. The
  `emptyDir` on `/tmp` holds the runtime's diagnostics socket and pipes; it is
  not a place for dumps.
- **Secrets.** Mount the certificates and the storage connection string from
  Secrets, without `subPath`, so a renewed TLS certificate reaches the kernel.
  See [Certificate renewal](network-and-tls.md#certificate-renewal).
- **Resources.** Set requests and limits as in Size the container above.

## Probes and stopping

The kernel binds its listeners before it starts, so each probe checks a
different thing.

| Probe | Target | Checks |
| --- | --- | --- |
| Startup | TCP on 35000 | The process is up and has bound its listeners |
| Liveness | `GET /health/live` on the health port | The process answers HTTP; it runs no health checks |
| Readiness | `GET /health` on the health port | Startup has completed, the readiness checks pass and shutdown has not begun |

- Never use the readiness path as the liveness probe: a kernel that is still
  starting or has storage trouble would be killed and start over.
- Never use a TCP check as the liveness probe: an open socket passes even when
  the kernel no longer answers HTTP. Use `/health/live`.
- Never use a TCP check as the readiness probe; the port is open long before
  the kernel is ready.
- Readiness keeps a starting kernel out of the Service for as long as it
  needs and never restarts it. Do not tighten the liveness budget: a restart
  throws away the cold-start work done so far.
- Raising the startup `failureThreshold` does not fix a kernel that restarts
  during a cold start. The startup probe passes within seconds; the cause is
  starved CPU or a failing startup step.
- The production image has no shell, so the `preStop` hook must be the
  kubelet's `sleep` action, which needs Kubernetes 1.30 or later. It keeps the
  kernel serving while load balancers stop sending traffic.
- `terminationGracePeriodSeconds` covers the `preStop` sleep plus the kernel's
  own shutdown: `shutdown.drainTimeout` plus `shutdown.hostShutdownReserve`,
  13 seconds by default. Keep it at 30 or more, and raise it when you raise
  either setting.

## Disruptions, placement and network

- Add a PodDisruptionBudget with `maxUnavailable: 1`, so a drain or a cluster
  upgrade evicts one kernel at a time. With one kernel keep `maxUnavailable:
  1` and accept a short outage; never use `minAvailable: 1` with one replica,
  because no drain could then evict the pod.
- Keep kernels on separate nodes with required pod anti-affinity on
  `kubernetes.io/hostname`. An evicted kernel then needs a free node: have one
  node more than kernels, or use the preferred form of anti-affinity.
- Restrict traffic with a NetworkPolicy that your network plugin enforces:

| Port | Allow from |
| --- | --- |
| 35000 | Application namespaces and the ingress |
| 11111 | Other kernel pods only |
| 30000 | Nothing |
| Health port | The node's probes only |

- Allow the kernel's outbound traffic to DNS, the other kernels and storage,
  plus whatever the configuration uses: an external authority, a telemetry
  collector, webhook and sink targets, federation peers, a compliance key
  store. A kernel that cannot resolve its storage host never becomes ready.
- With TLS and authentication both off behind an ingress, the NetworkPolicy
  is the only access control: every pod it lets in has full access. See
  [Run behind an HTTPS proxy](network-and-tls.md#run-behind-an-https-proxy).

## Replace kernels in Kubernetes

| Situation | How |
| --- | --- |
| One `Localhost` kernel | StatefulSet with one replica and `RollingUpdate`. For a Deployment prefer `Recreate`; `RollingUpdate` with `maxSurge: 0` and `maxUnavailable: 1` also stops the old pod first. Never the default rolling update without lease standby |
| Several kernels whose releases can share a cluster, or a configuration change | Rolling update, one kernel at a time |
| A stop-all upgrade | Scale the StatefulSet to zero, wait until the pods are gone, change the image, scale back up. Changing the image while kernels still run starts the rolling update you are avoiding |

[Upgrade, backup and recovery](upgrade-and-recovery.md) decides which row
applies. Reverting the image does not unstick a stalled StatefulSet rollout:
revert the template, then delete the pod that never became ready.

## Crash dumps

Dumps are off by default. Turn them on only to capture a crash, with the .NET
runtime's variables and a dedicated writable volume:

| Variable | Value | Effect |
| --- | --- | --- |
| `DOTNET_DbgEnableMiniDump` | `1` | Write a dump when the kernel crashes |
| `DOTNET_DbgMiniDumpType` | `2` | Include the managed heap, which heap analysis needs |
| `DOTNET_DbgMiniDumpName` | `/dumps/core.%h.%t` | Where to write it; host name and time keep a later crash from overwriting an earlier dump |

- Always set `DOTNET_DbgMiniDumpName` to a path on the dumps volume. Without
  it the runtime writes to `/tmp`.
- Never write dumps to the size-limited `/tmp` volume. A heap dump is about as
  large as the kernel's memory, and the kubelet evicts a pod whose `emptyDir`
  grows past its `sizeLimit`: the dump would kill the kernel you are
  diagnosing.
- Size the dumps volume for more than one dump of the memory limit. An
  `emptyDir` survives a container restart but not the pod being deleted,
  evicted or rescheduled; copy the dump out first, or use a
  PersistentVolumeClaim when dumps must survive the pod.
- In Docker, mount a host directory owned by user 1654 at `/dumps`.
- The production image has no `tar`, so `kubectl cp` does not work against the
  kernel container. Copy through an ephemeral debug container that mounts the
  dumps volume.
- Turn dumps off again once you have the one you need.

A kernel in a crash loop can write a dump on every crash. `crashDumps.retain`
(`Cratis__Chronicle__CrashDumps__Retain`) limits that on a best-effort basis:

| Value | Behaviour |
| --- | --- |
| `0` (default) | Nothing is deleted; dumps accumulate |
| `N` above zero | At every kernel start, the kernel tries to delete the oldest matching dumps and keep the newest `N` |

- Opt in only for a directory dedicated to dumps with one kernel writing to
  it, and copy out dumps you need before you enable it: the first start with
  retention on already deletes.
- Give the file name a fixed part, as in `/dumps/core.%h.%t`. Placeholders
  (`%h`, `%t`, `%p`, `%%`) belong in the file name only, never in the
  directory path.
- Leave room for `N + 1` dumps of the memory limit: the retained ones plus the
  next write before the kernel restarts. Retention does not cap bytes and does
  not prevent an eviction between starts.
- Pruning runs only when dumps are enabled and `DOTNET_DbgMiniDumpName` is
  set. A negative value is invalid.
- Pruning is not a guarantee. It considers only regular files whose names
  match the configured name, skips names ending in `.partial`, and does not
  check that a dump is complete. It gives up for that start after a few
  seconds or when the directory holds more than 1000 entries, and never fails
  startup; the kernel log says when it gave up. The directory can therefore
  hold more than `N` dumps: watch the volume's free space rather than rely on
  the count.

**A dump is a copy of the kernel's memory.** It contains storage connection
strings, certificate and signing keys, and event data, including personal data
that is encrypted at rest. Treat every dump as a secret that holds personal
data: restrict who can take and copy it, never attach it to an issue, and
delete every copy when the analysis is done. Erasing a person's data does not
remove it from an earlier dump.
