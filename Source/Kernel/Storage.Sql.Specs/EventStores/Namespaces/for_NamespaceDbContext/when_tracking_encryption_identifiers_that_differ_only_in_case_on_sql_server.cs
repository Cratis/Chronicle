// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.EntityFrameworkCore.Concepts;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Encryption;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.for_NamespaceDbContext;

public class when_tracking_encryption_identifiers_that_differ_only_in_case_on_sql_server : Specification
{
    NamespaceDbContext _context;
    int _keys;
    int _erasures;
    int _fences;

    void Establish()
    {
        var options = new DbContextOptionsBuilder<NamespaceDbContext>()
            .UseSqlServer("Server=localhost;Database=model-only;TrustServerCertificate=true")
            .AddConceptAsSupport().WithoutServiceProviderCaching()
            .Options;
        _context = new NamespaceDbContext(options);
    }

    void Because()
    {
        foreach (var identifier in new[] { "key-a", "KEY-A" })
        {
            _context.Attach(new EncryptionKey { Identifier = identifier });
            _context.Attach(new EncryptionKeyErasure { Identifier = identifier });
            _context.Attach(new EncryptionKeyExternalFence { Identifier = identifier });
        }

        _keys = _context.ChangeTracker.Entries<EncryptionKey>().Count();
        _erasures = _context.ChangeTracker.Entries<EncryptionKeyErasure>().Count();
        _fences = _context.ChangeTracker.Entries<EncryptionKeyExternalFence>().Count();
    }

    void Destroy() => _context.Dispose();

    [Fact] void should_track_both_keys() => _keys.ShouldEqual(2);
    [Fact] void should_track_both_erasures() => _erasures.ShouldEqual(2);
    [Fact] void should_track_both_fences() => _fences.ShouldEqual(2);
}
