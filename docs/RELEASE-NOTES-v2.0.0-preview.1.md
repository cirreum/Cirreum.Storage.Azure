# Cirreum.Storage.Azure 2.0.0-preview.1 — Azure Blob Storage on .NET 11

The first preview of Cirreum.Storage.Azure 2.0.0: the package's move to .NET 11 and to the `Cirreum.Storage` 2.0
contract.

## What's in this preview

**Targets `net11.0`,** on `Cirreum.Storage` 2.0.0-preview.1 and `Cirreum.ServiceProvider` 2.0.0-preview.1. `net10.0`
applications stay on 1.x.

**Leases that work.** In 1.x the lease id was never sent: changes to a leased blob were refused, and renewing or
releasing a lease used a new random id. `AcquireLeaseAsync` now returns a context that makes every change to the blob
under the lease, and renews and releases that lease.

**Conditions that are applied.** `AzureBlobConditions` carries a lease id and tag conditions, and both are sent. A
conditions type this package does not know is refused before any request, rather than ignored.

**The new contract.** Listing blobs, downloading to a stream, a content type on uploads, and conditions on deletes.

**Smaller fixes.** An upload with metadata and `overwrite: false` is one request; a transfer size above 2 GB is
accepted; deleting a container that does not exist succeeds; and each instance has its own health result.

## Compatibility

Breaking: see [MIGRATION-v2.md](MIGRATION-v2.md). This is a prerelease; the 2.0.0 surface may still change before GA.

## See also

- [MIGRATION-v2.md](MIGRATION-v2.md)
- [CHANGELOG.md](CHANGELOG.md) — `[Unreleased]` collects every 2.0.0 change across the previews.
