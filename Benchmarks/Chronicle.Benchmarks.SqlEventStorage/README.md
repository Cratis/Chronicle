# SQL event storage benchmarks

## Append executor profile

The end-to-end cases use the hosted event sequence's migrated table, indexes and EF column mappings. They append the same small event payload with fresh sequence numbers and run the same occupied-sequence query before the write. The native bulk path is binary `COPY` on PostgreSQL and `SqlBulkCopy` with a single internally transacted batch and constraint checking on SQL Server. Each native path checks its affected row count and reads the last appended row back through EF outside measurement. The workload has no named tags, subject, compensation or publication identity. It does not measure collision handling or concurrent writers.

### Results

Mean in ms and managed allocation in KiB **per append operation**, not per event. Both providers ran locally with .NET 11.0.1 and BenchmarkDotNet 0.16.0-preview.2 on an Apple M4 Pro, using `postgres:16-alpine` and `mcr.microsoft.com/mssql/server:2025-CU10-ubuntu-24.04`. SQL Server ran an amd64 container on the arm64 host. There were three warmups per case; PostgreSQL used 15 target iterations (the project default took precedence over `--job short`) and SQL Server used three. Compare paths within a provider, not across providers. All nine cases completed in 6:22 for PostgreSQL and 5:22 for SQL Server, including BenchmarkDotNet's build.

| Case | Events | PostgreSQL ms | PostgreSQL KiB | SQL Server ms | SQL Server KiB |
| --- | ---: | ---: | ---: | ---: | ---: |
| EF append | 1 | 0.642 | 128.34 | 1.796 | 142.52 |
| Native bulk | 1 | 1.362 | 96.38 | 7.872 | 166.47 |
| Native INSERT | 1 | 0.488 | 96.32 | 1.995 | 110.98 |
| EF append (baseline) | 100 | 6.546 | 3362.44 | 21.751 | 3190.84 |
| Native bulk | 100 | 1.539 | 362.46 | 21.859 | 683.58 |
| Native INSERT | 100 | 2.926 | 680.75 | 18.245 | 1091.58 |
| Build and track entities, no save | 100 | 0.221 | 441.35 | 0.209 | 445.57 |
| Occupied-sequence query | 100 | 1.441 | 92.17 | 1.455 | 246.87 |
| EF SaveChanges on pre-tracked entities | 100 | 10.308 | 2691.07 | 19.459 | 2353.20 |

The component measurements are not additive. In particular, `SaveChanges` runs once per iteration on a fresh pre-tracked batch; its short iterations are noisier than the end-to-end runs. It includes change detection, command construction and database execution, but excludes tracking and the occupancy query.

### Recommendation

For #6157, advance **PostgreSQL binary COPY for 100-event batches** to a production follow-up. Require at least 30% lower mean latency and 50% lower managed allocation than EF for the same batch size, plus storage semantics parity before adoption. COPY at 100 events reduced latency by 76% and allocation by 89%. Multi-row INSERT also cleared the threshold on PostgreSQL (55% and 80%), but COPY was faster and allocated less. No single-event path met both thresholds. Neither SQL Server path met the latency threshold: multi-row INSERT saved 16% in latency and 66% in allocations; bulk copy was slightly slower than EF. Keep EF for those cases. Treat the three-iteration SQL Server result under emulation as preliminary; confirm on native amd64 before closing off a SQL Server follow-up. No cutoff between one and 100 events was measured.

Before adopting COPY, verify that write-time unique violations still distinguish an occupied sequence number from other constraint failures, including a collision after the initial query. Persist named tags in the same transaction as their events, and prove whole-batch rollback on errors, cancellation and partial writes. These semantics are not established by the benchmark.

### Reproduce

From the repository root, confirm `df -h /` reports more than 25 GiB available and `docker info` succeeds. The installed `pi-phase` does not recognize the `benchmark` kind, so these runs used its `integration` kind with a 600-second cap per provider. The SQL Server retry skipped unchanged wire/proxy generation in the generated benchmark harness build and raised its separate two-minute build timeout; the initial SQL Server attempt timed out there without taking measurements.

```bash
export PATH="$HOME/.pi/agent/bin:$PATH"
project=Benchmarks/Chronicle.Benchmarks.SqlEventStorage
pi-phase run --kind build --label sqlappend-build --timeout 300 -- \
  dotnet build "$project/Chronicle.Benchmarks.SqlEventStorage.csproj" -c Release
pi-phase run --kind integration --label sqlappend --timeout 600 \
  --log .ai-work/sqlappend-postgresql.log --tail 80 -- \
  dotnet run -c Release --no-build --project "$project" -- \
  --filter '*Append*(Provider: PostgreSql, RevisedFraction: 0)' --job short \
  --artifacts .ai-work/sqlappend-postgresql
DisableGrpcContractGeneration=true DisableProtoGeneration=true DisableProxyGenerator=true \
  pi-phase run --kind integration --label sqlappend --timeout 600 \
  --log .ai-work/sqlappend-sqlserver-retry.log --tail 85 -- \
  dotnet run -c Release --no-build --project "$project" -- \
  --filter '*Append*(Provider: SqlServer, RevisedFraction: 0)' --job short \
  --iterationCount 3 --buildTimeout 180 --artifacts .ai-work/sqlappend-sqlserver
```
