namespace Cirreum.Storage;

using Azure.Storage.Blobs.Specialized;
using Cirreum.Storage.Extensions;
using System.Runtime.CompilerServices;

/// <summary>
/// The <see cref="ICloudStorageClient"/> of Azure Blob Storage.
/// </summary>
/// <param name="client">The BLOB service client.</param>
internal sealed class AzureBlobStorageClient(
	BlobServiceClient client)
	: ICloudStorageClient {

	internal BlobServiceClient Client => client;

	/// <inheritdoc/>
	public string AccountName { get; } = client.AccountName;

	/// <inheritdoc/>
	public Task UsingClientAsync<TClient>(Func<TClient, Task> callback) where TClient : class {
		if (client is not TClient tclient) {
			throw new InvalidOperationException($"The client type '{typeof(TClient).Name}' is unsupported.");
		}
		return callback(tclient);
	}

	/// <inheritdoc/>
	public Task<TResult> UsingClientAsync<TClient, TResult>(Func<TClient, Task<TResult>> callback) where TClient : class {
		if (client is not TClient tclient) {
			throw new InvalidOperationException($"The client type '{typeof(TClient).Name}' is unsupported.");
		}
		return callback(tclient);
	}

	/// <inheritdoc/>
	public async Task CreateIfNotExistsAsync(string containerId, CancellationToken token = default) {
		await client.GetBlobContainerClient(containerId).CreateIfNotExistsAsync(cancellationToken: token);
	}

	/// <inheritdoc/>
	public async Task DeleteContainerAsync(string containerId, CancellationToken token = default) {
		await client.GetBlobContainerClient(containerId).DeleteIfExistsAsync(cancellationToken: token);
	}

	/// <inheritdoc/>
	public async IAsyncEnumerable<StoredBlob> ListBlobsAsync(
		string containerId,
		string? prefix = null,
		[EnumeratorCancellation] CancellationToken token = default) {
		var containerClient = client.GetBlobContainerClient(containerId);
		await foreach (var item in containerClient.GetBlobsAsync(new() { Prefix = prefix }, token)) {
			yield return new() {
				BlobId = item.Name,
				Size = item.Properties.ContentLength ?? 0,
				ContentType = item.Properties.ContentType,
				LastModified = item.Properties.LastModified,
				Etag = item.Properties.ETag?.ToString()
			};
		}
	}

	/// <inheritdoc/>
	public async Task DeleteBlobsAsync(
		string containerId,
		string prefix,
		CancellationToken token = default) {
		ArgumentException.ThrowIfNullOrWhiteSpace(prefix);
		var containerClient = client.GetBlobContainerClient(containerId);
		await foreach (var blobItem in containerClient.GetBlobsAsync(new() { Prefix = prefix }, token)) {
			await containerClient.DeleteBlobIfExistsAsync(blobItem.Name, DeleteSnapshotsOption.IncludeSnapshots, cancellationToken: token);
		}
	}

	/// <inheritdoc/>
	public async Task DeleteBlobAsync(
		string containerId,
		string blobId,
		BlobConditions? conditions = null,
		CancellationToken token = default) {
		await this.Blob(containerId, blobId).DeleteIfExistsAsync(
			DeleteSnapshotsOption.IncludeSnapshots,
			conditions.AsAzureBlobRequestConditions(),
			token);
	}

	/// <inheritdoc/>
	public async Task<string?> UploadFileAsync(
		string containerId,
		string blobId,
		string sourceFilePath,
		UploadBlobOptions options,
		CancellationToken token = default) {
		var response = await this.Blob(containerId, blobId).UploadAsync(sourceFilePath, AsAzure(options), token);
		return response.Value.VersionId;
	}

	/// <inheritdoc/>
	public async Task<string?> UploadContentAsync(
		string containerId,
		string blobId,
		string content,
		UploadBlobOptions options,
		CancellationToken token = default) {
		var response = await this.Blob(containerId, blobId).UploadAsync(new BinaryData(content), AsAzure(options), token);
		return response.Value.VersionId;
	}

	/// <inheritdoc/>
	public async Task<string?> UploadStreamAsync(
		string containerId,
		string blobId,
		Stream stream,
		UploadBlobOptions options,
		CancellationToken token = default) {
		var response = await this.Blob(containerId, blobId).UploadAsync(stream, AsAzure(options), token);
		return response.Value.VersionId;
	}

	/// <inheritdoc/>
	public async Task DownloadFileAsync(
		string containerId,
		string blobId,
		string destinationFilePath,
		DownloadBlobOptions? options = null,
		CancellationToken token = default) {
		await this.Blob(containerId, blobId).DownloadToAsync(destinationFilePath, AsAzure(options), token);
	}

	/// <inheritdoc/>
	public async Task DownloadStreamAsync(
		string containerId,
		string blobId,
		Stream destination,
		DownloadBlobOptions? options = null,
		CancellationToken token = default) {
		await this.Blob(containerId, blobId).DownloadToAsync(destination, AsAzure(options), token);
	}

	/// <inheritdoc/>
	public async Task<IDictionary<string, string>> GetMetaDataAsync(
		string containerId,
		string blobId,
		CancellationToken token = default) {
		BlobProperties response = await this.Blob(containerId, blobId).GetPropertiesAsync(cancellationToken: token);
		return response.Metadata ?? new Dictionary<string, string>();
	}

	/// <inheritdoc/>
	public async Task<string?> SetMetaDataAsync(
		string containerId,
		string blobId,
		IDictionary<string, string> metadata,
		BlobConditions? conditions = null,
		CancellationToken token = default) {
		BlobInfo response = await this.Blob(containerId, blobId).SetMetadataAsync(
			metadata,
			conditions.AsAzureBlobRequestConditions(),
			token);
		return response.VersionId;
	}

	/// <inheritdoc/>
	public async Task SetTagsAsync(
		string containerId,
		string blobId,
		IDictionary<string, string> tags,
		BlobConditions? conditions = null,
		CancellationToken token = default) {
		await this.Blob(containerId, blobId).SetTagsAsync(tags, conditions.AsAzureBlobRequestConditions(), token);
	}

	/// <inheritdoc/>
	public async Task<bool> ExistsAsync(
		string containerId,
		string blobId,
		CancellationToken token = default) {
		return await this.Blob(containerId, blobId).ExistsAsync(token);
	}

	internal BlobClient Blob(string containerId, string blobId)
		=> client.GetBlobContainerClient(containerId).GetBlobClient(blobId);

	internal BlobLeaseClient Lease(string containerId, string blobId, string? leaseId = null)
		=> this.Blob(containerId, blobId).GetBlobLeaseClient(leaseId);

	private static BlobUploadOptions AsAzure(UploadBlobOptions options) {
		ArgumentNullException.ThrowIfNull(options);
		return new() {
			Conditions = options.RequestConditions.AsAzureBlobRequestConditions(),
			HttpHeaders = string.IsNullOrWhiteSpace(options.ContentType) ? null : new() { ContentType = options.ContentType },
			Metadata = options.Metadata,
			Tags = options.Tags,
			ProgressHandler = options.ProgressHandler,
			TransferOptions = options.TransferOptions.AsAzureTransferOptions(),
			TransferValidation = options.TransferValidation.AsAzureUploadTransferValidation()
		};
	}

	private static BlobDownloadToOptions AsAzure(DownloadBlobOptions? options) {
		if (options is null) {
			return new();
		}
		return new() {
			Conditions = options.RequestConditions.AsAzureBlobRequestConditions(),
			ProgressHandler = options.ProgressHandler,
			TransferOptions = options.TransferOptions.AsAzureTransferOptions(),
			TransferValidation = options.TransferValidation.AsAzureDownloadTransferValidation()
		};
	}

}
