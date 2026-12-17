---
title: Client types in Cratis Chronicle
description: The kinds of Chronicle clients, where they live in the repository, and the project dependencies and building blocks they share.
---

Chronicle provides several types of clients, each designed for specific scenarios and use cases.
All client implementations are found in `./Source/Clients` at the root of the Chronicle repository.
Client types include standard clients, test clients, and the Workbench.

## Project Dependencies

The various client projects have the following dependency hierarchy:

```mermaid
%%{ init: { "flowchart": { "curve": "basis" } } }%%
flowchart TD
    XUnit.Integration --> AspNetCore
    ClientIntegration --> AspNetCore
    AspNetCore --> DotNET
    Testing --> DotNET
    DotNET --> Connections
    DotNET --> Infrastructure
    DotNET --> Contracts
    Workbench --> Contracts
```

## Common Building Blocks

All clients share a set of foundational building blocks, used either directly or indirectly:

### Connections

The `Connections` project provides abstractions for managing connections to the Chronicle **Kernel** and maintaining their lifecycle. It also defines the `ChronicleConnectionString` type.

### Contracts

All **gRPC** protobuf data and service definitions are created in a code-first manner using the [protobuf-net.Grpc](https://github.com/protobuf-net/protobuf-net.Grpc) package.
These definitions are referred to as [contracts](../kernel/contracts.mdx).

### Infrastructure

The `Infrastructure` project, located at `./Source/Infrastructure`, contains shared infrastructure components used by both the **Kernel** and the clients. It is not part of the `Clients` folder.

## .NET

Most clients are built on top of the common .NET client, which serves as the idiomatic C# entry point to the **Kernel** API surface.
It relies on the [gRPC contracts](../kernel/contracts.mdx) for communication.
The goal is to provide a C#-friendly API that is intuitive and easy to use. For more details, see [the .NET client documentation](dotnet.md).

## Client Integration

The `Integration/Client` project hosts the shared .NET integration specifications and can run them against either an
in-process kernel or an out-of-process Chronicle container.

## ASP.NET Core

The ASP.NET Core client enables seamless integration with Chronicle in ASP.NET Core applications.
It provides extension methods for `WebApplicationBuilder` to simplify configuration and setup.

## Testing

For unit-level testing, the `Testing` project (the `Cratis.Chronicle.Testing` package) provides an in-process kernel with in-memory storage that allows you to write tests without depending on infrastructure.

## XUnit.Integration

The `XUnit.Integration` project focuses on full-stack testing with all infrastructure in place.
It provides test setup for both in-process and out-of-process scenarios.

## Workbench

The `Workbench` project hosts the Workbench web UI. In the Kernel the Workbench's REST endpoints are the Kernel's own Arc artifacts;
the Workbench can also be embedded into a client application. For more information, see the [API documentation](./api.md).
