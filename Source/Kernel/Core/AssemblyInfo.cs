// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc;
using Cratis.Arc.Authorization;

[assembly: ArtifactsRequireOptIn]

// An application sharing its host with the kernel may require authentication by default; that is about its own artifacts.
[assembly: ExemptFromAuthenticationByDefault]
