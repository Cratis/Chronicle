<!-- cratis-ai-managed: skills/cratis-discoverability/references/entities.md -->
# Entity names and definitions

## Contents

- Naming rules
- Shared identifiers
- Definition sentences
- Disambiguation

Only facts the Cratis products state are listed. If a product, URL or identifier is not here,
find it in the product's own README or docs before writing it; do not guess.

## Naming rules

- "Cratis" is the organization; "Cratis Platform" is the umbrella for its products. Never write
  "Cratis.io": `www.cratis.io` is the docs host.
- First mention on a page: "Cratis Chronicle". Later mentions may be "Chronicle". In package
  descriptions, README H1s and GitHub About text, always the prefixed form.
- Cratis Direct access opens in stages; never imply open registration. Identifiers in code spans
  and package IDs (`Cratis.Direct.*`) stay as they are.
- The company site presents four offers: Cratis Build (the open runtime and operating tools),
  Cratis Studio, Cratis Direct and Cratis Assurance. In technical copy and metadata, name the
  product (Chronicle, Arc), not the offer.
- Cratis Studio is paid, with open sign-up and a 14-day free trial. Never imply it is required to
  run or repair applications built with Cratis.
- MIT applies to the open-source products, not to every Cratis offering.

## Shared identifiers

| Item | Value |
| --- | --- |
| Organization `@id` | `https://cratis.no/#organization` |
| Company site and its `WebSite` `@id` | `https://cratis.no`, `https://cratis.no/#website` |
| Docs (canonical host) and its `WebSite` `@id` | `https://www.cratis.io`, `https://www.cratis.io/#website` |
| Blog | `https://blog.cratis.io` |
| Cratis Studio product site | `https://cratis.studio` |
| Cratis Direct product site | `https://cratis.direct` |
| GitHub organization | `https://github.com/Cratis` |
| NuGet profile | `https://www.nuget.org/profiles/Cratis` |
| npm organization | `https://www.npmjs.com/org/cratis` |
| LinkedIn | `https://www.linkedin.com/company/cratis-stack` |
| YouTube | `https://www.youtube.com/@CratisStack` |

Use these as the organization's `sameAs` values, listing only profiles the page or site links to.
Product docs follow `https://www.cratis.io/<product>/`.

## Definition sentences

Use these as the opening sentence of a definitional page, README or package description. Adjust only
to fit the page; keep the facts.

| Name | Sentence | Docs page (under `https://www.cratis.io`) |
| --- | --- | --- |
| Cratis Platform | Cratis Platform brings together tools for event-sourced and CQRS applications, collaborative design and agentic engineering. | `/` |
| Cratis Chronicle | Cratis Chronicle is an open-source (MIT) event-sourcing database and runtime for applications that need a history of meaningful changes. | `/chronicle/` |
| Cratis Arc | Cratis Arc is an open-source (MIT) CQRS application framework that exposes commands and queries over HTTP and can generate TypeScript clients for them. | `/arc/` |
| Cratis Components | Cratis Components is a React UI library for building forms, command dialogs and query-backed list screens with Cratis Arc. | `/components/` |
| Cratis Fundamentals | Cratis Fundamentals provides the shared building blocks beneath the Cratis stack, primitives for domain values and infrastructure, for C#, TypeScript, Kotlin and Java, and Go; package coverage differs by language. | `/fundamentals/` |
| Cratis Studio | Cratis Studio is an optional paid workspace for collaborative event modeling with Cratis Screenplay: design commands, events, read models, specifications and screens. | `/studio/` |
| Cratis Direct | Cratis Direct is a managed control plane for teams using the Cratis software factory that turns GitHub signals into governed AI work and reviewed pull requests. | none; link `https://cratis.direct` |
| Cratis Screenplay | Cratis Screenplay is a declarative modeling language that describes events, commands, read models, screens and specifications in one portable `.play` model. | `/screenplay/` |
| Cratis Stage | Cratis Stage runs supported Cratis Screenplay behavior in a disposable sandbox, with separate paths for planning application source and checking specifications. | `/stage/` |
| Cratis Prologue | Cratis Prologue captures selected HTTP, database and telemetry signals from an existing system and proposes a Cratis event model for review. | `/prologue/` |
| Cratis CLI | Cratis CLI gives you the `cratis` command to inspect and diagnose Cratis Chronicle, discover a running Cratis Arc application's commands and queries, and create projects from templates. | `/cli/` |
| Chronicle Workbench | Chronicle Workbench is the browser-based surface for inspecting a Cratis Chronicle deployment's events, observers and read models. | `/chronicle/workbench/` |
| Chronicle MCP | The Chronicle MCP server connects an AI agent to a running Cratis Chronicle database over the Model Context Protocol. | `/chronicle-mcp/` |
| Cratis Cast | Cratis Cast provides verified, event-sourced profile sites for people who build with Cratis, and a directory of them. | none; check `https://cast.cratis.io` resolves before linking |

Chronicle's .NET kernel runs on Microsoft Orleans; application clients connect to the kernel over
gRPC and do not run Orleans themselves. The kernel infers MongoDB, PostgreSQL, SQL Server or
SQLite from recognizable storage connection details when `Storage:Type` is unset. Set it explicitly
when the details do not identify a provider or to select in-memory storage.

Arc supports multiple backend hosts. Event sourcing is optional on hosts that support running
without Chronicle; check the host before promising that it can run independently.

## Disambiguation

- `@cratis/arc` is the TypeScript runtime that generated proxies use to call an Arc backend;
  `@cratis/arc.core` runs Arc command and query pipelines on Node.js. Each package description
  says which one it is.
- "Cast" alone is not the streaming protocol: write "Cratis Cast".
- Stage is a sandbox for supported behavior, not a production host.
- A docs slug not in the table is unconfirmed. Check the docs site before linking it.
