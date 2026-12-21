# Cirreum.Storage.Azure v1 → v2 Migration

## Why v2

v2 is the package's move to .NET 11 and to the `Cirreum.Storage` 2.0 contract. Leases left the contract, because not
every provider has them, so this package now offers them on its own, with the conditions only Azure has.

## Breaking Changes — Find/Replace Table

| Removed or changed | Replace with |
|---|---|
| `net10.0` | `net11.0`. A `net10.0` application stays on 1.x. |
| `context.AcquireLeaseAsync(…)` returning `LeaseInfo` | `var leased = await context.AcquireLeaseAsync(duration)`, then make changes through `leased` |
| `RenewLeaseAsync`, `ReleaseLeaseAsync` on any context | The same on the leased context, or on `context.WithLease(leaseId)` |
| `BreakLeaseAsync(…)` returning `LeaseInfo` | `BreakLeaseAsync(…)` returning the time left |
| `RequestBlobConditions` | `AzureBlobConditions` |
| `StorageChecksumAlgorithm.StorageCrc64` | `StorageChecksumAlgorithm.Auto` |
| `AutoValidateChecksum = false` on a download | Leave it `true`; Azure checks the checksum itself |
| `new AzureBlobStorageHealthCheck(client, …)` | `new AzureBlobStorageHealthCheck(serviceKey, client, …)` |

## New Capabilities

- A leased context makes every change to its blob under the lease: uploads, metadata, tags and deletes. Reads and
  other blobs go through as they are, and a lease id you set yourself wins.
- `AzureBlobConditions.TagConditions` makes a change only when the blob's tags match.

## Migration Walkthrough

1. **Target `net11.0`** and use the .NET 11 SDK.
2. **Follow the `Cirreum.Storage` v2 migration guide** for the contract.
3. **Replace lease calls.** Keep the context `AcquireLeaseAsync` returns and make changes through it, or keep its
   `LeaseId` and call `WithLease(leaseId)` later. In v1, renewing and releasing a lease failed, and changes to a leased
   blob were refused, because the lease id was not sent.
4. **Rename `RequestBlobConditions` to `AzureBlobConditions`.** Tag conditions now take effect, so a write that
   should only happen for matching tags may now be refused.
5. **Remove `AutoValidateChecksum = false`** from download options.

## What Didn't Change

- Configuration, the connection value, and identity-based authentication.
- Registration: `AddAzureBlobStorageClient` and the registrar.

## Downstream Package Impact

A package built on this one moves to `net11.0` with a major of its own.
