# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Breaking

- Targets `net11.0` only. `net10.0` applications stay on 1.x. See [MIGRATION-v2.md](MIGRATION-v2.md).
- Implements the `Cirreum.Storage` 2.0 contract. Leases left the contract: they are extension members of this
  package on `CloudStorageContext`. `RequestBlobConditions` is now `AzureBlobConditions`.
- Conditions of a type this package does not know throw `NotSupportedException`, before any request.
- A download with `AutoValidateChecksum = false` throws `NotSupportedException`. Azure checks the checksum of a
  download to a file or a stream itself, so the setting was ignored.
- `AzureBlobStorageHealthCheck` takes the instance's service key first.

### Added

- `AcquireLeaseAsync` returns a context that makes every change to the blob under the lease. `WithLease`,
  `RenewLeaseAsync`, `ReleaseLeaseAsync`, `BreakLeaseAsync` and `LeaseId` go with it.
- `AzureBlobConditions`, with `LeaseId` and `TagConditions`.
- `ListBlobsAsync`, `DownloadStreamAsync`, `UploadBlobOptions.ContentType`, conditions on `DeleteBlobAsync`, and a
  `CancellationToken` on `CreateIfNotExistsAsync` and `DeleteContainerAsync`.

### Fixed

- `LeaseId` and `TagConditions` are sent. They were dropped, so a write meant only for matching tags happened always,
  and a write to a leased blob was refused.
- Renewing and releasing a lease use its id. They used a new random id, which the service refused.
- `InitialTransferSize` above 2 GB is accepted. It threw `OverflowException`.
- An upload with metadata and `overwrite: false` is one request, so a failure cannot leave a blob without its metadata.
- `DeleteContainerAsync` succeeds for a container that does not exist.
- Each instance has its own health result. Two instances on one account shared one, so a failing container could show
  as healthy. A cancelled health check no longer releases a lock it never took.

## [1.1.8] - 2026-12-15

### Fixed

- A blob service URL is now accepted as the connection value. Registration previously failed with
  "The 'ConnectionString' is missing" when the URL came from a secrets provider or the
  `ConnectionStrings` section, so identity-based authentication could not be used. A URL set on the
  instance itself was treated as a key-based connection string, which failed when the client was
  created, or at startup when a `Credential` block was configured.

## [1.1.7] - 2026-12-14

### Fixed

- The package no longer requires the ASP.NET Core shared framework. It declared a reference to
  `Microsoft.AspNetCore.App` and used nothing from it, which made every application that
  referenced it depend on the ASP.NET Core runtime.

### Updated

- Updated NuGet packages (.NET 10.0.16 security servicing wave).

## [1.1.6] - 2026-11-29

### Updated

- Updated NuGet packages (.NET 10.0.15 servicing wave).

## [1.1.5] - 2026-10-25

### Updated

- Updated NuGet packages.

## [1.1.4] - 2026-08-25

### Updated

- Updated NuGet packages.

## [1.1.3] - 2026-08-24

### Updated

- Updated NuGet packages.

## [1.1.2] - 2026-08-17

### Updated

- Updated NuGet packages.

## [1.1.1] - 2026-08-04

### Updated

- Updated NuGet packages (Cirreum spine 4.2.0 wave: `Cirreum.Contracts` 4.2.0 / `Cirreum.Domain` 4.2.0 and current patch releases).

## [1.1.0] - 2026-07-29

### Added

- **Configurable credentials for identity-based authentication** via the nested `Credential` block
  from `Cirreum.ServiceProvider` 1.1.0 (`Mode`: `Default` / `ManagedIdentity` / `Developer`, plus
  optional `IdentityId` selecting a user-assigned managed identity). The service-URI path
  previously hardcoded `new DefaultAzureCredential()` with no options — no tenant pinning, no
  identity selection.
- `Identifier` on the instance settings resolves as the Entra tenant, forwarded to every
  tenant-aware credential.
- A `Credential` block alongside a key-based connection string fails at startup with
  `InvalidOperationException` — identity configuration cannot apply to key authentication.
- An unrecognized `CredentialMode` value fails at startup instead of silently degrading to the
  default chain.

### Updated

- Updated NuGet packages.

## [1.0.23] - 2026-07-20

### Updated

- Updated NuGet packages.

## [1.0.22] - 2026-07-19

### Updated

- Updated NuGet packages.

## [1.0.21] - 2026-07-04

### Updated

- Updated NuGet packages.

## [1.0.20] - 2026-07-04

### Updated

- Updated NuGet packages.

## [1.0.19] - 2026-05-07

### Updated

- Updated NuGet packages.

## [1.0.18] - 2026-05-01

### Updated

- Updated NuGet packages.
