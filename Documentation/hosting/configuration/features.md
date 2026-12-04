---
title: Configure feature toggles in Cratis Chronicle Server
description: Configure Cratis Chronicle Server feature toggles for the HTTP API, Workbench, changeset storage and built-in OAuth authority.
---
Feature toggles enable or disable specific Chronicle Server capabilities.

## Example configuration

```json
{
  "features": {
    "api": true,
    "workbench": true,
    "changesetStorage": false,
    "oAuthAuthority": true
  }
}
```

| Property | Type | Default | Description |
| --- | --- | --- | --- |
| api | boolean | true | Enable REST API endpoint |
| workbench | boolean | true | Enable web-based management interface |
| changesetStorage | boolean | false | Enable changeset storage functionality |
| oAuthAuthority | boolean | true | Enable internal OpenIdDict-based OAuth authority |
| projectionGenerations | boolean | false | Experimental and reserved: rebuilds still use legacy replay. Enabling it fences MongoDB sink writes with transactions and requires a replica set or mongos, not standalone MongoDB. See [Read models](read-models.md) |
| isolatedPartitionReplay | boolean | false | Reserved for rebuilding a replayed partition in isolation. It has no effect yet; leave it off |
| skipUnchangedProjectionDefinitionWrites | boolean | false | Skip the provenance inventory and the replacement when a registered projection definition equals the stored one in content, version, last-updated time and legacy storage flag |

With `skipUnchangedProjectionDefinitionWrites` on, one read of the stored definition per provider attempt decides each registration. A missing definition, any difference or a failed read takes the normal path, and the refusal of unsupported event sequences and the definition history still run. A projection that is removed between that read and the skipped write is not restored, which matches the order "save, then remove". The comparison covers every member of the definition, including event type tombstones. On MongoDB the read goes to the primary with a bounded linearizable read concern, so a deployment that cannot serve it (a standalone server, for example) always takes the normal write. After a failed attempt the next attempt for that projection takes the normal write as well. Because a registration refreshes the last-updated time for projections that stamp it on every start, the skip only applies to registrations that keep it stable.

If the API is disabled, the Workbench is also disabled because it depends on the API. The OAuth authority is automatically disabled when an external authority is configured via `authentication.authority`.

Disabling the OAuth authority — either explicitly or by configuring an external authority — also removes the **encryption certificate** startup requirement, because it is the internal authority that needs the certificate to protect its signing and encryption keys. A production deployment that uses an external authority therefore starts without one. See [Data Protection Key Encryption](../encryption-certificate.md).

