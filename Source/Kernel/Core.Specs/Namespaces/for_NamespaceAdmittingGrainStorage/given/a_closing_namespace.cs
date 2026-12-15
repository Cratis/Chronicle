// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;

namespace Cratis.Chronicle.Namespaces.for_NamespaceAdmittingGrainStorage.given;

public class a_closing_namespace : namespace_grain_storage
{
    void Establish()
    {
#pragma warning disable CA2012 // NSubstitute captures the configured call; each invocation returns a fresh value task.
        _admission.Require(_store, _name).Returns(_ => ValueTask.FromException<NamespaceIncarnationId?>(new NamespaceClosing(_name)));
#pragma warning restore CA2012
    }
}
