// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;

namespace Cratis.Chronicle.Namespaces;

/// <summary>
/// Provides namespace incarnation routing that admits every namespace, for specs about work that only goes ahead for admitted namespaces.
/// </summary>
public static class AdmittedNamespaces
{
    /// <summary>Creates routing that admits every namespace.</summary>
    /// <returns>The <see cref="INamespaceIncarnations"/>.</returns>
    public static INamespaceIncarnations All()
    {
        var incarnations = Substitute.For<INamespaceIncarnations>();
        incarnations.IsAdmitted(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>()).Returns(true);
        return incarnations;
    }
}
