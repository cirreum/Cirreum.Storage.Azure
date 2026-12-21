# Cirreum.Storage.Azure

[![NuGet Version](https://img.shields.io/nuget/v/Cirreum.Storage.Azure.svg?style=flat-square&labelColor=1F1F1F&color=003D8F)](https://www.nuget.org/packages/Cirreum.Storage.Azure/)
[![NuGet Downloads](https://img.shields.io/nuget/dt/Cirreum.Storage.Azure.svg?style=flat-square&labelColor=1F1F1F&color=003D8F)](https://www.nuget.org/packages/Cirreum.Storage.Azure/)
[![GitHub Release](https://img.shields.io/github/v/release/cirreum/Cirreum.Storage.Azure?style=flat-square&labelColor=1F1F1F&color=FF3B2E)](https://github.com/cirreum/Cirreum.Storage.Azure/releases)
[![License](https://img.shields.io/badge/license-MIT-F2F2F2?style=flat-square&labelColor=1F1F1F)](https://github.com/cirreum/Cirreum.Storage.Azure/blob/main/LICENSE)
[![.NET](https://img.shields.io/badge/.NET-10.0-003D8F?style=flat-square&labelColor=1F1F1F)](https://dotnet.microsoft.com/)

**Azure Blob Storage implementation for the Cirreum Storage abstraction**

## Overview

**Cirreum.Storage.Azure** provides a robust Azure Blob Storage implementation of the Cirreum Storage abstraction, enabling seamless cloud storage operations with automatic service registration, health monitoring, and flexible configuration options.

## Features

- **Unified Storage Interface**: Implements `ICloudStorageClient` for consistent storage operations across cloud providers
- **Automatic Registration**: Service provider pattern with configuration-driven auto-registration
- **Flexible Authentication**: Supports both connection strings and URI-based configuration with DefaultAzureCredential
- **Health Monitoring**: Built-in health checks with configurable options and memory caching
- **Multi-tenant Support**: Keyed service registration for multiple storage accounts
- **Comprehensive Operations**: Full blob lifecycle management including upload, download, listing, metadata and tags
- **Blob Leases and Tag Conditions**: What only Azure has, offered on top of the storage contract

## Installation

```bash
dotnet add package Cirreum.Storage.Azure
```

## Quick Start

### Configuration

Add Azure Blob Storage configuration to your `appsettings.json`:

```json
{
  "ServiceProviders": {
    "Storage": {
      "Azure": {
        "Default": {
          "ConnectionString": "your-connection-string-or-uri"
        }
      }
    }
  }
}
```

### Registration

```csharp
var builder = WebApplication.CreateBuilder(args);

// Register all configured service providers
builder.Services.AddServiceProviders(builder.Configuration);

var app = builder.Build();
```

### Usage

```csharp
public class FileService(ICloudStorageClient storage) {

    public async Task<string?> UploadFileAsync(string containerId, string fileName, string filePath) {
        var container = storage.UseContainer(containerId);
        await container.CreateIfNotExistsAsync();
        return await container.WithBlob(fileName).UploadFileAsync(filePath, overwrite: true);
    }

    public Task<bool> FileExistsAsync(string containerId, string fileName)
        => storage.UseContainer(containerId).WithBlob(fileName).ExistsAsync();

}
```

### Leases

A lease keeps other writers off a blob. `AcquireLeaseAsync` returns a new context that makes every change to that
blob under the lease; the context it is called on does not change.

```csharp
var blob = storage.UseContainer("reports").WithBlob("daily.csv");

var leased = await blob.AcquireLeaseAsync(TimeSpan.FromSeconds(30));
await leased.UploadFileAsync(path, overwrite: true);   // sent with the lease id
await leased.RenewLeaseAsync();
await leased.ReleaseLeaseAsync();                      // changes through `leased` now throw
```

- `leased.LeaseId` is the id; `blob.WithLease(id)` uses a lease acquired before, such as in another process.
- `BreakLeaseAsync` ends a lease whoever holds it.
- `Timeout.InfiniteTimeSpan` acquires a lease that lasts until it is released or broken.
- Leases need a client of this package: another provider's client throws `NotSupportedException`.

### Azure Conditions

`AzureBlobConditions` adds `LeaseId` and `TagConditions` to `BlobConditions`, and can be passed wherever conditions
are taken:

```csharp
await blob.SetMetaDataAsync(metadata, new AzureBlobConditions { TagConditions = "\"status\" = 'ready'" });
```

Another type derived from `BlobConditions` throws `NotSupportedException`, before any request is sent.

## Advanced Configuration

### Multiple Storage Accounts

```json
{
  "ServiceProviders": {
    "Storage": {
      "Azure": {
        "Primary": {
          "ConnectionString": "primary-storage-connection-string"
        },
        "Backup": {
          "ConnectionString": "backup-storage-connection-string"
        }
      }
    }
  }
}
```

```csharp
// Inject specific storage client
public class FileService
{
    private readonly ICloudStorageClient _primaryStorage;
    private readonly ICloudStorageClient _backupStorage;

    public FileService(
        [FromKeyedServices("Primary")] ICloudStorageClient primaryStorage,
        [FromKeyedServices("Backup")] ICloudStorageClient backupStorage)
    {
        _primaryStorage = primaryStorage;
        _backupStorage = backupStorage;
    }
}
```

### URI-based Configuration with Managed Identity

```json
{
  "ServiceProviders": {
    "Storage": {
      "Azure": {
        "Default": {
          "ConnectionString": "https://yourstorageaccount.blob.core.windows.net"
        }
      }
    }
  }
}
```

### Health Check Configuration

```json
{
  "ServiceProviders": {
    "Storage": {
      "Azure": {
        "Default": {
          "ConnectionString": "your-connection-string",
          "HealthOptions": {
            "ContainerName": "health-check-container",
            "BlobName": "health-check.txt",
            "Content": "health check content"
          }
        }
      }
    }
  }
}
```

## Identity-Based Authentication

Set the connection value to the blob service URI (for example `https://{account}.blob.core.windows.net`) instead of a connection string and the provider authenticates with Entra. The nested `Credential` block (shared across Cirreum providers) selects how:

```json
"Credential": { "Mode": "ManagedIdentity", "IdentityId": "<user-assigned-client-id>" }
```

- **Default** — `DefaultAzureCredential`; `IdentityId` pins the chain's managed-identity leg
- **ManagedIdentity** — deterministic `ManagedIdentityCredential`; omit `IdentityId` for system-assigned
- **Developer** — Visual Studio → Azure CLI → Azure PowerShell, as the signed-in developer

`Identifier` sets the Entra tenant for the tenant-aware credentials. Omitting the block entirely
means `Default`. A `Credential` block alongside a key-based connection string fails at startup —
identity configuration cannot apply to key authentication. The identity needs the service's
data-plane RBAC role (for example *Storage Blob Data Contributor*).

## Contribution Guidelines

1. **Be conservative with new abstractions**  
   The API surface must remain stable and meaningful.

2. **Limit dependency expansion**  
   Only add foundational, version-stable dependencies.

3. **Favor additive, non-breaking changes**  
   Breaking changes ripple through the entire ecosystem.

4. **Include thorough unit tests**  
   All primitives and patterns should be independently testable.

5. **Document architectural decisions**  
   Context and reasoning should be clear for future maintainers.

6. **Follow .NET conventions**  
   Use established patterns from Microsoft.Extensions.* libraries.

## Versioning

{REPO-NAME} follows [Semantic Versioning](https://semver.org/):

- **Major** - Breaking API changes
- **Minor** - New features, backward compatible
- **Patch** - Bug fixes, backward compatible

## License

This project is licensed under the MIT License - see the [LICENSE](LICENSE) file for details.

---

**Cirreum Foundation Framework**  
*Layered simplicity for modern .NET*