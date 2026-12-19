<!-- cratis-ai-managed: skills/cratis-rtk/references/rtk-filters.md -->
# RTK built-in declarative filters

These match the native command line when run through `rtk` or a supported hook. A dedicated route can take precedence. Use the filters for skims, not to prove an exact result. A wrapped operation can still change state; run guarded or effectful work natively under the applicable policy.

- `ansible-playbook` — skim automation task results.
- `basedpyright` — skim type-checker diagnostics without blank lines.
- `biome` — skim lint or format diagnostics without progress lines.
- `brew install|upgrade` — skim package changes without download noise.
- `bundle install|update` — skim Bundler installs and errors without `Using` lines.
- `composer install|update|require` — skim dependency changes without download noise.
- `df` — skim disk usage with bounded rows and column widths.
- `dotnet build` — declarative fallback for build output; the dedicated .NET route takes precedence normally.
- `du` — skim directory or file sizes.
- `fail2ban-client` — skim client output for service inspection.
- `gcc` / `g++` — skim compiler errors and warnings.
- `gcloud` — skim cloud CLI output; use native structured output for parsing.
- `hadolint` — skim Dockerfile lint findings.
- `helm` — skim release information without blank or warning-noise lines.
- `iptables` — skim firewall command output; use native inspection for evidence.
- `jira` — skim issue CLI output without verbose metadata.
- `jj log` — skim Jujutsu history in a limited view.
- `jq` — skim large query results; run natively for data pipelines.
- `just` — skim command results without recipe headers.
- `liquibase` — skim migration output without generic headers.
- `make` — skim build output.
- `markdownlint` — skim a bounded list of lint findings.
- `mise run|exec|install|upgrade` — skim task or tool results without status noise.
- `mix compile` — skim Elixir compilation.
- `mix format` — skim formatter results, not evidence that an exact check passed.
- `nx` / `pnpm nx` — skim monorepo task results without task-graph noise.
- `ollama run` — skim final text without terminal spinner codes; run natively for interaction.
- `oxlint` — skim lint diagnostics.
- `ping` — skim the aggregate network summary without per-packet lines.
- `pio run` — skim PlatformIO build output.
- `poetry install|lock|update` — skim dependency operations without download noise.
- `pre-commit` — skim hook output, not as gate evidence.
- `ps` — skim a bounded process listing.
- `pulumi destroy` — compact infrastructure teardown output; run authorized teardown natively.
- `pulumi preview` — skim proposed infrastructure changes.
- `pulumi refresh` — compact state reconciliation output.
- `pulumi stack` — compact stack listings, output, history and supported management results; use native for parsing and mutations.
- `pulumi up` — compact apply output; run authorized changes natively.
- `quarto render` — skim document render output.
- `rsync` — skim synchronization without progress noise.
- `shellcheck` — skim shell diagnostics with error-position indicators.
- `shopify theme push|pull` — compact theme synchronization results.
- `skopeo` — skim large container manifests.
- `sops` — compact command output; do not display sensitive values through the wrapper.
- `gradle … bootRun` / `java -jar …spring….jar` — skim Spring Boot startup without banner noise; the JAR path must not contain spaces and its filename must contain `spring`. Maven's dedicated route handles `mvn spring-boot:run`.
- `ssh` — strip connection banners for a skim; use native SSH for interaction and exact output.
- `stat` — skim metadata without device, inode and birth-time noise.
- `swift build` — skim Swift compile results without phase noise.
- `systemctl status` — skim a bounded service-status snapshot.
- `task` — skim task results without runner headers.
- `terraform plan` — skim a proposed plan; review the exact plan before any change.
- `tofu fmt` — skim OpenTofu formatter results.
- `tofu init` — skim OpenTofu initialization.
- `tofu plan` — skim an OpenTofu plan; review the exact plan before any change.
- `tofu validate` — skim configuration diagnostics.
- `trunk build` — skim Trunk build results.
- `turbo` — skim task results without cache-status noise.
- `ty` — skim type-checker errors.
- `uv sync` / `uv pip install` — skim dependency changes without download noise.
- `xcodebuild` — skim compiler diagnostics and summary without build phases.
- `yadm` — skim the Git-style dotfile manager output.
- `yamllint` — skim bounded YAML lint findings.

`RTK_NO_TOML=1` disables declarative filters for an invocation; it does not make dedicated RTK routes native. `RTK_TOML_DEBUG=1` helps diagnose which declarative filter matched.
