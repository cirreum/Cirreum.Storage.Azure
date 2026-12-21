namespace Cirreum.Storage;

using Cirreum.Storage.Extensions;

/// <summary>
/// The client of a context returned by <see cref="AzureBlobLeaseExtensions.AcquireLeaseAsync"/>: it makes every
/// change to the leased blob under the lease, and passes reads and other blobs through as they are.
/// </summary>
internal sealed class LeasedBlobStorageClient(
	AzureBlobStorageClient inner,
	string containerId,
	string blobId,
	string leaseId)
	: ICloudStorageClient {

	private volatile bool _released;

	public AzureBlobStorageClient Inner => inner;

	public string LeaseId => leaseId;

	public bool Leases(string? containerId2, string? blobId2)
		=> string.Equals(containerId, containerId2, StringComparison.Ordinal)
		&& string.Equals(blobId, blobId2, StringComparison.Ordinal);

	public void EnsureNotReleased() {
		if (this._released) {
			throw new InvalidOperationException($"The lease on the blob '{blobId}' was released.");
		}
	}

	public void OnReleased() => this._released = true;

	public string AccountName => inner.AccountName;

	public Task UsingClientAsync<TClient>(Func<TClient, Task> callback) where TClient : class
		=> inner.UsingClientAsync(callback);

	public Task<TResult> UsingClientAsync<TClient, TResult>(Func<TClient, Task<TResult>> callback) where TClient : class
		=> inner.UsingClientAsync(callback);

	public Task CreateIfNotExistsAsync(string containerId2, CancellationToken token = default)
		=> inner.CreateIfNotExistsAsync(containerId2, token);

	public Task DeleteContainerAsync(string containerId2, CancellationToken token = default)
		=> inner.DeleteContainerAsync(containerId2, token);

	public IAsyncEnumerable<StoredBlob> ListBlobsAsync(string containerId2, string? prefix = null, CancellationToken token = default)
		=> inner.ListBlobsAsync(containerId2, prefix, token);

	public Task DeleteBlobsAsync(string containerId2, string prefix, CancellationToken token = default)
		=> inner.DeleteBlobsAsync(containerId2, prefix, token);

	public Task<string?> UploadFileAsync(string containerId2, string blobId2, string sourceFilePath, UploadBlobOptions options, CancellationToken token = default)
		=> inner.UploadFileAsync(containerId2, blobId2, sourceFilePath, this.Leased(containerId2, blobId2, options), token);

	public Task<string?> UploadContentAsync(string containerId2, string blobId2, string content, UploadBlobOptions options, CancellationToken token = default)
		=> inner.UploadContentAsync(containerId2, blobId2, content, this.Leased(containerId2, blobId2, options), token);

	public Task<string?> UploadStreamAsync(string containerId2, string blobId2, Stream stream, UploadBlobOptions options, CancellationToken token = default)
		=> inner.UploadStreamAsync(containerId2, blobId2, stream, this.Leased(containerId2, blobId2, options), token);

	public Task DownloadFileAsync(string containerId2, string blobId2, string destinationFilePath, DownloadBlobOptions? options = null, CancellationToken token = default)
		=> inner.DownloadFileAsync(containerId2, blobId2, destinationFilePath, options, token);

	public Task DownloadStreamAsync(string containerId2, string blobId2, Stream destination, DownloadBlobOptions? options = null, CancellationToken token = default)
		=> inner.DownloadStreamAsync(containerId2, blobId2, destination, options, token);

	public Task<IDictionary<string, string>> GetMetaDataAsync(string containerId2, string blobId2, CancellationToken token = default)
		=> inner.GetMetaDataAsync(containerId2, blobId2, token);

	public Task<string?> SetMetaDataAsync(string containerId2, string blobId2, IDictionary<string, string> metadata, BlobConditions? conditions = null, CancellationToken token = default)
		=> inner.SetMetaDataAsync(containerId2, blobId2, metadata, this.Leased(containerId2, blobId2, conditions), token);

	public Task SetTagsAsync(string containerId2, string blobId2, IDictionary<string, string> tags, BlobConditions? conditions = null, CancellationToken token = default)
		=> inner.SetTagsAsync(containerId2, blobId2, tags, this.Leased(containerId2, blobId2, conditions), token);

	public Task<bool> ExistsAsync(string containerId2, string blobId2, CancellationToken token = default)
		=> inner.ExistsAsync(containerId2, blobId2, token);

	public Task DeleteBlobAsync(string containerId2, string blobId2, BlobConditions? conditions = null, CancellationToken token = default)
		=> inner.DeleteBlobAsync(containerId2, blobId2, this.Leased(containerId2, blobId2, conditions), token);

	private UploadBlobOptions Leased(string containerId2, string blobId2, UploadBlobOptions options) {
		ArgumentNullException.ThrowIfNull(options);
		if (!this.Leases(containerId2, blobId2)) {
			return options;
		}
		return options with { RequestConditions = this.Leased(containerId2, blobId2, options.RequestConditions) };
	}

	private BlobConditions? Leased(string containerId2, string blobId2, BlobConditions? conditions) {
		if (!this.Leases(containerId2, blobId2)) {
			return conditions;
		}
		this.EnsureNotReleased();
		if (conditions is null) {
			return new AzureBlobConditions { LeaseId = leaseId };
		}
		AzureStorageExtensions.EnsureKnown(conditions);
		if (conditions is AzureBlobConditions azure) {
			// An id the caller sets wins.
			return string.IsNullOrWhiteSpace(azure.LeaseId) ? azure with { LeaseId = leaseId } : azure;
		}
		return new AzureBlobConditions(conditions) { LeaseId = leaseId };
	}

}
