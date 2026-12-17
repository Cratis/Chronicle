---
title: REST API internals in Cratis Chronicle
description: The Chronicle REST API client is exposed by the kernel container behind a feature flag, mainly for the Workbench; this covers its internals.
---
The REST API is exposed in the Kernel when packaged as a Docker container, hidden behind a feature flag (`Features.Api`)
that is default set to true. Its main use case is for the Workbench to work.

In addition to this, the Workbench can also be embedded into a client project, it will also then embed the API.

## Arc artifacts

The REST endpoints are not a separate API project: the commands and read models the Workbench calls are the Kernel's own Arc artifacts,
so there is no client-side API project and no custom controller activation to maintain. The Workbench project
(`Cratis.Chronicle.Workbench`) provides `AddChronicleWorkbenchApi()` and `UseChronicleWorkbenchApi()` for hosting this HTTP surface,
and `UseCratisChronicleWorkbench()` for embedding the Workbench in a client application.
