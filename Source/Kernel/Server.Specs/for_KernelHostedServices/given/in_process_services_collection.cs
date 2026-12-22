// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Server.for_KernelHostedServices.given;

/// <summary>
/// Runs the specs that replace the process-wide in-process services on their own.
/// </summary>
[CollectionDefinition("InProcessServices", DisableParallelization = true)]
public class in_process_services_collection;
