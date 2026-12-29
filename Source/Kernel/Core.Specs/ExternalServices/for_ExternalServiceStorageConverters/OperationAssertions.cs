// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ExternalServices;

namespace Cratis.Chronicle.ExternalServices.for_ExternalServiceStorageConverters;

static class OperationAssertions
{
    public static void ShouldEqualOperation(this ExternalServiceOperation operation, string method, string route)
    {
        operation.Method.ShouldEqual(method);
        operation.Route.ShouldEqual(route);
    }
}
