#!/usr/bin/env python3
# Copyright (c) Cratis. All rights reserved.
# Licensed under the MIT license. See LICENSE file in the project root for full license information.

import re
import shutil
import subprocess
import sys
import textwrap
from pathlib import Path


REPO_ROOT = Path(__file__).resolve().parents[1]
SNIPPET_ROOT = REPO_ROOT / "Documentation" / "client-snippets"
GENERATED_DIR = REPO_ROOT / "Documentation" / ".client-snippet-validation"
GENERATED_PROJECT = GENERATED_DIR / "ClientSnippetValidation.csproj"
GENERATED_SOURCE = GENERATED_DIR / "Snippets.cs"
FENCE_RE = re.compile(r"```([^\s`]+)[^\n]*\n(.*?)\n```", re.DOTALL)
USING_DIRECTIVE_RE = re.compile(r"^using\s+(?:static\s+)?[A-Za-z_][A-Za-z0-9_.]*(?:\s*=\s*[A-Za-z_][A-Za-z0-9_.]*)?\s*;$")
VALIDATION_EXCLUDED_PREFIXES = ("legacy/",)

# Aliases, not whole-namespace imports: a global Microsoft.AspNetCore.Http import makes Chronicle's [Tags] ambiguous.
SNIPPET_USING_ALIASES = {
    "webhooks/signature-verification/verify": [
        "using HttpRequest = Microsoft.AspNetCore.Http.HttpRequest;",
        "using Results = Microsoft.AspNetCore.Http.Results;",
    ],
}

BODY_SNIPPETS = {
    "external-services/write-operations/register-http": """
        IEventStore eventStore = default!;
        var token = "token";
    """,
    "external-services/write-operations/register-http-idempotency": """
        IEventStore eventStore = default!;
    """,
    "external-services/managed-identity": """
        IEventStore eventStore = default!;
    """,
    "external-services/write-operations/register-http-secrets": """
        IEventStore eventStore = default!;
        var apiKey = "key";
        var clientSecret = "secret";
        var customerId = "acme";
        var customerToken = "token";
    """,
    "secrets/set-and-remove": """
        IEventStore eventStore = default!;
        var apiKey = "key";
        var tenantApiKey = "tenant-key";
        var token = "token";
    """,
    "code-analysis/chr0086/violation": """
        IEventStore eventStore = default!;
    """,
    "code-analysis/chr0086/fix": """
        IEventStore eventStore = default!;
    """,
    "external-services/write-operations/register-grpc": """
        IEventStore eventStore = default!;
    """,
    "webhooks/signature-verification/verify": """
        Microsoft.AspNetCore.Builder.WebApplication app = default!;
    """,
    "get-started/client-flow": "",
    "hosting/client-tracing/identifier-tracing": """
        string[] args = [];
    """,
    "projections/declarative/set-properties/template": """
        IProjectionBuilderFor<Person> builder = default!;
    """,
    "projections/projection-declaration-language/adhoc-querying/inferred-vs-explicit": """
        IProjections projections = default!;
    """,
    "projections/projection-declaration-language/adhoc-querying/type-mismatch": """
        IProjections projections = default!;
    """,
    "projections/projection-declaration-language/adhoc-querying/error-handling": """
        IProjections projections = default!;
    """,
    "projections/projection-declaration-language/adhoc-querying/custom-sequence": """
        IProjections projections = default!;
    """,
    "events/appending/schema-validation": """
        IEventLog eventLog = default!;
        EventSourceId eventSourceId = new("order-123");
        var customerId = "customer-42";
        var total = 42m;
    """,
    "events/appending/occurred": """
        IEventLog eventLog = default!;
        EventSourceId eventSourceId = new("order-123");
        var customerId = "customer-42";
        var total = 42m;
    """,
    "concepts/observers/remove": """
        IEventStore eventStore = default!;
    """,
    "read-models/getting-single-instance/basic": """
        IEventStore eventStore = default!;
        ReadModelKey accountId = new("account-42");
    """,
    "read-models/getting-collection-instances/basic": """
        IEventStore eventStore = default!;
    """,
    "read-models/getting-collection-instances/filtering": """
        IEventStore eventStore = default!;
        var threshold = 1_000m;
    """,
    "read-models/getting-collection-instances/event-count": """
        IEventStore eventStore = default!;
    """,
    "read-models/getting-snapshots/basic": """
        IEventStore eventStore = default!;
        ReadModelKey orderId = new("order-123");
    """,
    "read-models/getting-snapshots/analyze": """
        IEventStore eventStore = default!;
        ReadModelKey orderId = new("order-123");
    """,
    "read-models/watching-read-models/basic": """
        IEventStore eventStore = default!;
    """,
    "read-models/watching-read-models/filtering": """
        IEventStore eventStore = default!;
        var threshold = 1_000m;
    """,
    # OrderSummary is declared globally by concepts/designing-read-models/constructor-may-not-run.
    "testing/read-models/scenario/strict-event-subscription": "",
    "testing/read-models/scenario/substitutions": "",
    "testing/read-models/scenario/strict-fidelity": "",
    "testing/read-models/scenario/borrowed-store": """
        Cratis.Chronicle.Testing.Events.EventStoreForTesting store = default!;
        IEnumerable<AppendedEvent> selectedEvents = default!;
    """,
    "read-models/decision-reads/detached-read": """
        IEventStore eventStore = default!;
        ReadModelKey orderId = new("order-123");
    """,
    "testing/read-models/scenario/per-run-projection": """
        IClientArtifactsProvider artifacts = default!;
        EventSourceId id = new("source-123");
    """,
    "troubleshooting/retry-reactor-partition": """
        IEventStore eventStore = default!;
    """,
    "troubleshooting/clear-reactor-partition-quarantine": """
        IEventStore eventStore = default!;
    """,
    "site-concepts/projections-and-read-models/get-instance": """
        IEventStore eventStore = default!;
        ReadModelKey bookId = new("book-42");
    """,
}

# The cratis.io Concepts guides (site-concepts/<page>/...) reuse type names such as
# BookBorrowed and DepositMade across pages with different shapes, and the snippets of one
# page reference each other. Each page therefore compiles in a generator-only namespace of
# its own, so the rendered snippets keep the exact type names the page's prose uses.
SITE_CONCEPTS_PREFIX = "site-concepts/"
SITE_CONCEPTS_NAMESPACE_ROOT = "Cratis.Chronicle.Docs.SiteConcepts"

# The Dynamic Consistency Boundary guides compile the same way: one generator-only namespace per
# page, so each page's snippets share the domain types they introduce (events, read models) without
# colliding with the global names used elsewhere. Unlike the Concepts guides, these snippets keep
# their using directives inside the namespace, so an ASP.NET Core import used by one snippet cannot
# make Chronicle's attributes ambiguous for the others.
DCB_PREFIX = "dynamic-consistency-boundary/"
DCB_NAMESPACE_ROOT = "Cratis.Chronicle.Docs.DynamicConsistencyBoundary"


# The event source and stream guides compile the same way: one generator-only namespace per page, with
# the using directives kept inside it, so each page's snippets share the definitions and events they
# introduce without colliding with the names used on the other pages.
EVENT_SOURCES_PREFIX = "event-sources/"
EVENT_SOURCES_NAMESPACE_ROOT = "Cratis.Chronicle.Docs.EventSourceGuides"


# The graph projection snippets declare the same node and edge types with different shapes
# (Group appears with and without a counter), so each one compiles in a generator-only namespace
# of its own. The namespace supplies the using directives and the stand-in events and types the
# snippet refers to but does not declare; a statement snippet is wrapped in a method.
GRAPH_PREFIX = "projections/graph/"
GRAPH_NAMESPACE_ROOT = "Cratis.Chronicle.Docs.GraphProjections"
GRAPH_USINGS = """
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Graphs;
using Cratis.Chronicle.Keys;
using Cratis.Chronicle.Projections.Graphs;
using Cratis.Chronicle.Projections.ModelBound;
using Cratis.Chronicle.Sinks;
using Cratis.Chronicle.Testing.Graphs;
using Microsoft.Extensions.DependencyInjection;
""".strip()
GRAPH_EVENTS = """
[EventType] public record PersonRegistered(Guid PersonId, string Name);
[EventType] public record PersonRemoved(Guid PersonId);
[EventType] public record GroupCreated(Guid GroupId, string Name);
[EventType] public record MemberAdded(Guid PersonId, Guid GroupId);
[EventType] public record MemberRemoved(Guid PersonId, Guid GroupId);
[EventType] public record PlaceVisited(Guid PersonId, Guid PlaceId, Guid VisitId);
""".strip()
GRAPH_MODEL = """
[Graph("Organization")] [Node] [FromEvent<PersonRegistered>] public record Person([Key] Guid PersonId, string Name);
[Graph("Organization")] [Node] [FromEvent<GroupCreated>] public record Group([Key] Guid GroupId, string Name);
[Graph("Organization")] [Edge("MEMBER_OF")] [EdgeFrom<MemberAdded>(sourceKey: nameof(MemberAdded.PersonId), targetKey: nameof(MemberAdded.GroupId))]
public record MemberOf([Source<Person>] Guid PersonId, [Target<Group>] Guid GroupId, DateTimeOffset Since);
""".strip()
GRAPH_VIEWS = """
[ViewOf<Person>] public record PersonWithGroups([Key] Guid Id, string Name, [Follows<MemberOf>] IReadOnlyList<GroupMembership> Groups);
[ViewOf<Group>] public record GroupMembership(Guid Id, string Name, [FromEdge] DateTimeOffset Since);
""".strip()
GRAPH_STAND_INS = {
    "projections/graph/model-bound": "",
    "projections/graph/counters": "",
    "projections/graph/fluent": GRAPH_MODEL,
    "projections/graph/identified-edge": """
[Graph("Organization")] [Node] [FromEvent<PersonRegistered>] public record Person([Key] Guid PersonId, string Name);
[Graph("Organization")] [Node] public record Place([Key] Guid PlaceId);
""".strip(),
    "projections/graph/sink": "",
    "projections/graph/testing": GRAPH_MODEL,
    "projections/graph/views": GRAPH_MODEL,
    "projections/graph/views-query": GRAPH_MODEL + "\n" + GRAPH_VIEWS,
    "projections/graph/views-testing": GRAPH_MODEL + "\n" + GRAPH_VIEWS,
}
GRAPH_BODY_SNIPPETS = {
    "projections/graph/sink": """
        IServiceCollection services = new ServiceCollection();
    """,
    "projections/graph/testing": """
        var personId = Guid.NewGuid();
        var groupId = Guid.NewGuid();
    """,
    "projections/graph/views-query": """
        IGraph graph = default!;
    """,
    "projections/graph/views-testing": """
        var personId = Guid.NewGuid();
        var groupId = Guid.NewGuid();
    """,
}


def graph_namespace(relative_path: str) -> str | None:
    if not relative_path.startswith(GRAPH_PREFIX):
        return None

    snippet = relative_path[len(GRAPH_PREFIX):]
    return f"{GRAPH_NAMESPACE_ROOT}.{''.join(part.capitalize() for part in snippet.split('-'))}"


def graph_declaration(relative_path: str, snippet_usings: list[str], body: str) -> str:
    namespace = graph_namespace(relative_path)
    usings = "\n".join(sorted(set(GRAPH_USINGS.splitlines()) | set(snippet_usings)))
    if relative_path in GRAPH_BODY_SNIPPETS:
        body = "public static class Example\n{\n" + method(relative_path, GRAPH_BODY_SNIPPETS[relative_path], body) + "\n}"
    parts = [usings, GRAPH_EVENTS, GRAPH_STAND_INS.get(relative_path, ""), body]
    content = "\n\n".join(part for part in parts if part)
    return f"namespace {namespace}\n{{\n{textwrap.indent(content, '    ')}\n}}"


def page_namespace(relative_path: str, prefix: str, root: str) -> str | None:
    if not relative_path.startswith(prefix):
        return None

    page = relative_path[len(prefix):].split("/", 1)[0]
    return f"{root}.{''.join(part.capitalize() for part in page.split('-'))}"


def site_concepts_namespace(relative_path: str) -> str | None:
    return page_namespace(relative_path, SITE_CONCEPTS_PREFIX, SITE_CONCEPTS_NAMESPACE_ROOT)


def dcb_namespace(relative_path: str) -> str | None:
    return page_namespace(relative_path, DCB_PREFIX, DCB_NAMESPACE_ROOT)


def event_sources_namespace(relative_path: str) -> str | None:
    return page_namespace(relative_path, EVENT_SOURCES_PREFIX, EVENT_SOURCES_NAMESPACE_ROOT)

# This excerpt is from an ASP.NET Core action. Supply only the action context
# and a final response in the compiler harness; keep the public snippet intact.
ACTION_SNIPPET = "read-models/decision-reads/early-commit"

# Declaration-style snippets that need a namespace wrapper with aliases for Kernel-only
# types whose bare name collides with a client type already imported globally (e.g.
# EventStoreName, IEventTypes). The wrapper is generator-only — invisible in the rendered
# .md snippet — so the alias plumbing never leaks into the public docs; the snippet body
# itself stays exactly what a real Kernel contributor would write in their own file.
DECLARATION_NAMESPACE_ALIASES = {
    "Cratis.Chronicle.Contributing.GrainInterfaces": [
        "using Grain = global::Orleans.Grain;",
        "using IGrainWithStringKey = global::Orleans.IGrainWithStringKey;",
        "using VersionAttribute = global::Orleans.CodeGeneration.VersionAttribute;",
    ],
    "Cratis.Chronicle.Patches": [
        "using EventStoreName = KernelStorageSql::Cratis.Chronicle.Concepts.EventStoreName;",
        "using IEventTypes = KernelStorageSql::Cratis.Chronicle.EventTypes.IEventTypes;",
    ],
}

DECLARATION_NAMESPACES = {
    "sinks/external-service/declare-sink": "Cratis.Chronicle.Documentation.ExternalServiceSinkDeclare",
    "sinks/external-service/disallow-replay": "Cratis.Chronicle.Documentation.ExternalServiceSinkDisallowReplay",
    "sinks/external-service/allow-replay": "Cratis.Chronicle.Documentation.ExternalServiceSinkAllowReplay",
    "contributing/kernel/grain-interfaces/add-a-method": "Cratis.Chronicle.Contributing.GrainInterfaces",
    "contributing/kernel/grain-interfaces/forward-the-old-method": "Cratis.Chronicle.Contributing.GrainInterfaces",
    "contributing/kernel/patches/index/basic-structure": "Cratis.Chronicle.Patches",
    "contributing/kernel/patches/index/dependencies": "Cratis.Chronicle.Patches",
    "contributing/kernel/patches/index/semantic-logging": "Cratis.Chronicle.Patches",
    "contributing/kernel/patches/index/implement-down": "Cratis.Chronicle.Patches",
    "contributing/kernel/patches/index/idempotency": "Cratis.Chronicle.Patches",
    "contributing/kernel/patches/index/spec": "Cratis.Chronicle.Patches",
    "contributing/kernel/patches/index/rename-reactors-example": "Cratis.Chronicle.Patches",
}


# Usings in a declaration snippet that its wrapper's aliases replace, so they are not hoisted to the file.
DECLARATION_ALIASED_USINGS = {
    "contributing/kernel/grain-interfaces/add-a-method": ("using Orleans.CodeGeneration;",),
}


def wrap_in_namespace(relative_path: str, body: str) -> str:
    namespace = DECLARATION_NAMESPACES.get(relative_path)
    if namespace is None:
        return body

    aliases = "\n".join(DECLARATION_NAMESPACE_ALIASES.get(namespace, []))
    indented_body = textwrap.indent(body, "    ")
    indented_aliases = textwrap.indent(aliases, "    ")
    return f"namespace {namespace}\n{{\n{indented_aliases}\n\n{indented_body}\n}}"


def snippet_files() -> list[Path]:
    files = [
        path
        for path in sorted([*SNIPPET_ROOT.rglob("*.md"), *SNIPPET_ROOT.rglob("*.mdx")])
        if not snippet_key(path).startswith(VALIDATION_EXCLUDED_PREFIXES)
    ]
    snippets = {}
    for path in files:
        key = snippet_key(path)
        if key in snippets:
            raise ValueError(f"Duplicate client snippet {key}: {snippets[key]} and {path.relative_to(REPO_ROOT)}")
        snippets[key] = path.relative_to(REPO_ROOT)
    return [path for path in files if not is_unsupported_snippet(path)]


def is_unsupported_snippet(path: Path) -> bool:
    """Whether a snippet only states that this client does not support the workflow.

    Documentation/contributing/clients/index.mdx defines that form: one text fence and no code to compile.
    """
    matches = FENCE_RE.findall(path.read_text(encoding="utf-8"))
    return len(matches) == 1 and matches[0][0] == "text" and "does not support this workflow yet." in matches[0][1]


def snippet_key(path: Path) -> str:
    return path.relative_to(SNIPPET_ROOT).with_suffix("").as_posix()


def extract_snippet(path: Path) -> str:
    raw = path.read_text(encoding="utf-8")
    matches = FENCE_RE.findall(raw)
    if len(matches) != 1:
        raise ValueError(f"{path.relative_to(REPO_ROOT)} must contain exactly one fenced C# snippet")

    language, code = matches[0]
    if language != "csharp":
        raise ValueError(f"{path.relative_to(REPO_ROOT)} must use a csharp code fence, got {language!r}")

    return code.strip()


def split_usings(code: str) -> tuple[list[str], str]:
    usings: list[str] = []
    body: list[str] = []
    for line in code.splitlines():
        if USING_DIRECTIVE_RE.match(line):
            usings.append(line)
        else:
            body.append(line)
    return usings, "\n".join(body).strip()


def method_name(relative_path: str) -> str:
    return "Snippet_" + re.sub(r"[^A-Za-z0-9_]", "_", relative_path)


def method(relative_path: str, prelude: str, body: str, *, action: bool = False) -> str:
    if action:
        prelude = """
            Microsoft.AspNetCore.Http.HttpContext HttpContext = default!;
            Microsoft.AspNetCore.Mvc.IActionResult Conflict() => new Microsoft.AspNetCore.Mvc.ConflictResult();
        """
        body += "\nreturn new Microsoft.AspNetCore.Mvc.OkResult();"
    lines = [line for line in [textwrap.dedent(prelude).strip(), body] if line]
    method_body = textwrap.indent("\n\n".join(lines), "        ")
    return_type = "Task<Microsoft.AspNetCore.Mvc.IActionResult>" if action else "Task"
    return f"    public static async {return_type} {method_name(relative_path)}()\n    {{\n{method_body}\n    }}"


def generate_source() -> str:
    files = snippet_files()
    if not files:
        raise ValueError(f"No client snippets found in {SNIPPET_ROOT}")

    usings = {
        "using Cratis.Chronicle;",
        "using Cratis.Chronicle.Events;",
        "using Cratis.Chronicle.EventSequences;",
        "using Cratis.Chronicle.Projections.ModelBound;",
        "using Cratis.Chronicle.ReadModels;",
        "using Cratis.Chronicle.Reactors;",
        "using System.Reactive.Linq;",
        "using KernelStorageSql::Orleans.Hosting;",
        "using KernelStorageSql::Cratis.Chronicle.Setup;",
        "using Cratis.Choreography.Patching;",
        # The patches snippets' unqualified SemanticVersion is the one above; Cratis.Chronicle.Concepts.System
        # has its own SemanticVersion concept, so the bare name is otherwise ambiguous.
        "using SemanticVersion = Cratis.Choreography.Patching.SemanticVersion;",
        "using KernelStorageSql::Cratis.Chronicle.Storage;",
        "using KernelStorageSql::Cratis.Chronicle.Concepts.System;",
        "using Microsoft.Extensions.Logging;",
        "using Microsoft.Extensions.DependencyInjection;",
        "using Cratis.Chronicle.XUnit.Integration;",
    }
    declarations: list[str] = [
        """
        public readonly record struct OrderId(string Value)
        {
            public static implicit operator EventSourceId(OrderId id) => new(id.Value);
        }
        """.strip(),
        """
        public record AccountInfo(string Name, decimal Balance);
        """.strip(),
        """
        public record Account(string Id, string Name, decimal Balance, DateTimeOffset CreatedDate);
        """.strip(),
        # Stand-ins for the Kernel types the grain interface example passes. Orleans generates a proxy for every grain
        # interface it compiles, and that generated code cannot name a type only reachable through the extern alias.
        "namespace Cratis.Chronicle.Contributing.GrainInterfaces\n{\n    public record ProjectionDefinition;\n    public record ProjectionOwner;\n}",
        "public record MyEvent(string Name);",
        # The declarative and model-bound text template excerpts share this event.
        "public record PersonRegistered(string FirstName, string LastName);",
        "public class MyReadModel { public string Name { get; set; } = string.Empty; }",
        "public class InvitationMailReactor : Cratis.Chronicle.Reactors.IReactor;",
        """
        public enum OrderStatus
        {
            New,
            Confirmed,
            Shipped,
            Completed
        }
        """.strip(),
        """
        public record Order(string Id, OrderStatus Status, decimal TotalAmount);
        """.strip(),
    ]
    methods: list[str] = []

    for path in files:
        relative_path = snippet_key(path)
        snippet_usings, body = split_usings(extract_snippet(path))
        if graph_namespace(relative_path) is not None:
            declarations.append(graph_declaration(relative_path, snippet_usings, body))
            continue

        dcb_ns = dcb_namespace(relative_path) or event_sources_namespace(relative_path)
        if dcb_ns is not None:
            scoped_usings = "\n".join(sorted(set(snippet_usings)))
            declarations.append(f"namespace {dcb_ns}\n{{\n{textwrap.indent(scoped_usings, '    ')}\n\n{textwrap.indent(body, '    ')}\n}}")
            continue

        # The action snippet qualifies HttpContext in its compiler-only wrapper.
        # A global ASP.NET Core import would make Chronicle's [Tags] ambiguous.
        # A Kernel declaration snippet imports Kernel namespaces the way a contributor's file does; its
        # generator-only wrapper supplies those types through aliases instead (see DECLARATION_NAMESPACE_ALIASES).
        usings.update(
            using for using in snippet_usings
            if (relative_path != ACTION_SNIPPET or using != "using Microsoft.AspNetCore.Http;")
            and using not in DECLARATION_ALIASED_USINGS.get(relative_path, ())
        )

        usings.update(SNIPPET_USING_ALIASES.get(relative_path, []))

        site_namespace = site_concepts_namespace(relative_path)
        if site_namespace is not None:
            if relative_path in BODY_SNIPPETS:
                body = (
                    "public static class Example_" + re.sub(r"[^A-Za-z0-9_]", "_", relative_path) + "\n{\n"
                    + method(relative_path, BODY_SNIPPETS[relative_path], body)
                    + "\n}"
                )
            declarations.append(f"namespace {site_namespace}\n{{\n{textwrap.indent(body, '    ')}\n}}")
        elif relative_path == "read-models/decision-reads/detached-read":
            declarations.append(
                "namespace DecisionReadExample\n{\n"
                "    public record OrderPlaced;\n"
                "    public class OrderEligibility;\n"
                "    public static class Example\n    {\n"
                + method(relative_path, BODY_SNIPPETS[relative_path], body)
                + "\n    }\n}"
            )
        elif relative_path in BODY_SNIPPETS:
            methods.append(method(relative_path, BODY_SNIPPETS[relative_path], body))
        elif relative_path == ACTION_SNIPPET:
            methods.append(method(relative_path, "", body, action=True))
        else:
            declarations.append(wrap_in_namespace(relative_path, body))

    return "\n\n".join([
        "// This file is generated by Documentation/validate-client-snippets.py.",
        "#pragma warning disable CA1812, CA1852, IDE0051",
        "extern alias KernelStorageSql;",
        *sorted(usings),
        "",
        *declarations,
        "",
        "public static class DocumentationSnippetBodies",
        "{",
        "\n\n".join(methods),
        "}",
        "",
    ])


def generate_project() -> str:
    return """
<Project Sdk="Microsoft.NET.Sdk">
    <PropertyGroup>
        <TargetFramework>net11.0</TargetFramework>
        <Nullable>enable</Nullable>
        <ImplicitUsings>enable</ImplicitUsings>
        <IsPackable>false</IsPackable>
        <RunAnalyzers>false</RunAnalyzers>
        <RunAnalyzersDuringBuild>false</RunAnalyzersDuringBuild>
        <EnableNETAnalyzers>false</EnableNETAnalyzers>
        <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
    </PropertyGroup>

    <ItemGroup>
        <ProjectReference Include="../../Source/Infrastructure/Infrastructure.csproj" />
        <ProjectReference Include="../../Source/Clients/DotNET/DotNET.csproj" />
        <ProjectReference Include="../../Source/Clients/Aspire/Aspire.csproj" />
        <ProjectReference Include="../../Source/Clients/AspNetCore/AspNetCore.csproj" />
        <ProjectReference Include="../../Source/Clients/Testing/Testing.csproj" />
        <ProjectReference Include="../../Source/Clients/Workbench/Workbench.csproj" />
        <ProjectReference Include="../../Source/Clients/XUnit.Integration.v3/XUnit.Integration.v3.csproj" />
        <ProjectReference Include="../../Source/Kernel/Contracts/Contracts.csproj" />
        <ProjectReference Include="../../Source/Kernel/Core/Core.csproj">
            <Aliases>KernelStorageSql</Aliases>
        </ProjectReference>
        <ProjectReference Include="../../Source/Kernel/Grpc/Grpc.csproj">
            <Aliases>KernelStorageSql</Aliases>
        </ProjectReference>
        <ProjectReference Include="../../Source/Kernel/Storage/Storage.csproj">
            <Aliases>KernelStorageSql</Aliases>
        </ProjectReference>
        <ProjectReference Include="../../Source/Kernel/Concepts/Concepts.csproj">
            <Aliases>KernelStorageSql</Aliases>
        </ProjectReference>
        <ProjectReference Include="../../Source/Kernel/Storage.Sql/Storage.Sql.csproj">
            <Aliases>KernelStorageSql</Aliases>
        </ProjectReference>
        <ProjectReference Include="../../Source/Kernel/Storage.InMemory/Storage.InMemory.csproj">
            <Aliases>KernelStorageSql</Aliases>
        </ProjectReference>
        <PackageReference Include="MongoDB.Driver" />
        <PackageReference Include="Cratis.Choreography" />
        <PackageReference Include="OpenTelemetry.Extensions.Hosting" />
        <PackageReference Include="OpenTelemetry.Exporter.OpenTelemetryProtocol" />
        <PackageReference Include="Cratis.Specifications" />
        <PackageReference Include="Cratis.Specifications.XUnit.v3" />
        <PackageReference Include="NSubstitute" />
    </ItemGroup>
</Project>
""".strip() + "\n"


def main() -> int:
    shutil.rmtree(GENERATED_DIR, ignore_errors=True)
    GENERATED_DIR.mkdir(parents=True, exist_ok=True)
    GENERATED_PROJECT.write_text(generate_project(), encoding="utf-8")
    GENERATED_SOURCE.write_text(generate_source(), encoding="utf-8")

    try:
        subprocess.run(
            [
                "dotnet",
                "build",
                str(GENERATED_PROJECT),
                "--configuration",
                "Release",
                "-p:DisableProxyGenerator=true",
                "-p:CratisProxiesOutputPath=",
                "-p:DisableDockerBuild=true",
            ],
            cwd=REPO_ROOT,
            check=True,
        )
    finally:
        shutil.rmtree(GENERATED_DIR, ignore_errors=True)

    print("C# Chronicle client snippets compiled successfully.")
    return 0


if __name__ == "__main__":
    try:
        raise SystemExit(main())
    except Exception as error:
        print(f"Client snippet validation failed: {error}", file=sys.stderr)
        raise SystemExit(1)
