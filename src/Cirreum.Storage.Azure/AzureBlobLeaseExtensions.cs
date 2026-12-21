namespace Cirreum.Storage;

using Azure.Storage.Blobs.Specialized;
using Cirreum.Storage.Extensions;

/// <summary>
/// Leases on Azure blobs.
/// </summary>
public static class AzureBlobLeaseExtensions {

	extension(CloudStorageContext context) {

		/// <summary>
		/// The id of the lease this context makes its changes to the blob under, or <see langword="null"/> when it has none.
		/// </summary>
		public string? LeaseId
			=> context.Storage is LeasedBlobStorageClient leased && leased.Leases(context.ContainerId, context.BlobId)
				? leased.LeaseId
				: null;

		/// <summary>
		/// Acquires a lease on the blob.
		/// </summary>
		/// <param name="duration">
		/// How long the lease lasts: 15 to 60 seconds, or <see cref="Timeout.InfiniteTimeSpan"/> for a lease that lasts
		/// until it is released or broken.
		/// </param>
		/// <param name="conditions">The conditions for acquiring the lease.</param>
		/// <param name="token">The token to cancel the operation with.</param>
		/// <returns>
		/// A context that makes every change to the blob under the lease. The context it is called on does not change.
		/// </returns>
		public async Task<CloudStorageContext> AcquireLeaseAsync(
			TimeSpan duration,
			BlobConditions? conditions = null,
			CancellationToken token = default) {
			var (azure, blobId) = Resolve(context);
			if (duration == Timeout.InfiniteTimeSpan) {
				duration = BlobLeaseClient.InfiniteLeaseDuration;
			}
			var response = await azure.Lease(context.ContainerId, blobId)
				.AcquireAsync(duration, conditions.AsAzureLeaseRequestConditions(), token);
			return new(new LeasedBlobStorageClient(azure, context.ContainerId, blobId, response.Value.LeaseId), context.ContainerId, blobId);
		}

		/// <summary>
		/// Returns a context that makes every change to the blob under a lease acquired before.
		/// </summary>
		/// <param name="leaseId">The id of the lease.</param>
		public CloudStorageContext WithLease(string leaseId) {
			ArgumentException.ThrowIfNullOrWhiteSpace(leaseId);
			var (azure, blobId) = Resolve(context);
			return new(new LeasedBlobStorageClient(azure, context.ContainerId, blobId, leaseId), context.ContainerId, blobId);
		}

		/// <summary>
		/// Renews the lease of this context.
		/// </summary>
		/// <param name="conditions">The conditions for renewing the lease.</param>
		/// <param name="token">The token to cancel the operation with.</param>
		public async Task RenewLeaseAsync(BlobConditions? conditions = null, CancellationToken token = default) {
			var leased = Leased(context);
			await leased.Inner.Lease(context.ContainerId, context.BlobId!, leased.LeaseId)
				.RenewAsync(conditions.AsAzureLeaseRequestConditions(), token);
		}

		/// <summary>
		/// Releases the lease of this context. Changes through this context then throw an
		/// <see cref="InvalidOperationException"/>.
		/// </summary>
		/// <param name="conditions">The conditions for releasing the lease.</param>
		/// <param name="token">The token to cancel the operation with.</param>
		public async Task ReleaseLeaseAsync(BlobConditions? conditions = null, CancellationToken token = default) {
			var leased = Leased(context);
			await leased.Inner.Lease(context.ContainerId, context.BlobId!, leased.LeaseId)
				.ReleaseAsync(conditions.AsAzureLeaseRequestConditions(), token);
			leased.OnReleased();
		}

		/// <summary>
		/// Breaks the lease on the blob, whoever holds it. No lease id is needed.
		/// </summary>
		/// <param name="breakPeriod">
		/// How long the lease lasts before it is broken. When not given, a fixed lease ends now and an infinite lease
		/// ends now.
		/// </param>
		/// <param name="conditions">The conditions for breaking the lease.</param>
		/// <param name="token">The token to cancel the operation with.</param>
		/// <returns>How long the lease lasts before it is broken.</returns>
		public async Task<TimeSpan> BreakLeaseAsync(
			TimeSpan? breakPeriod = null,
			BlobConditions? conditions = null,
			CancellationToken token = default) {
			var (azure, blobId) = Resolve(context);
			var response = await azure.Lease(context.ContainerId, blobId)
				.BreakAsync(breakPeriod, conditions.AsAzureLeaseRequestConditions(), token);
			return TimeSpan.FromSeconds(response.Value.LeaseTime ?? 0);
		}

	}

	private static (AzureBlobStorageClient Azure, string BlobId) Resolve(CloudStorageContext context) {
		ArgumentNullException.ThrowIfNull(context);
		var azure = context.Storage switch {
			AzureBlobStorageClient client => client,
			LeasedBlobStorageClient leased => leased.Inner,
			_ => throw new NotSupportedException(
				$"The container '{context.ContainerId}' is stored by {context.Storage.GetType().Name}, " +
				"which is not Azure Blob Storage, so its blobs cannot be leased.")
		};
		if (context.BlobId is null) {
			throw new InvalidOperationException(
				$"No blob was chosen in the container '{context.ContainerId}'. Call {nameof(CloudStorageContext.WithBlob)} first.");
		}
		return (azure, context.BlobId);
	}

	private static LeasedBlobStorageClient Leased(CloudStorageContext context) {
		Resolve(context);
		if (context.Storage is not LeasedBlobStorageClient leased || !leased.Leases(context.ContainerId, context.BlobId)) {
			throw new InvalidOperationException(
				$"The blob '{context.BlobId}' is not leased through this context. Call AcquireLeaseAsync or WithLease first.");
		}
		leased.EnsureNotReleased();
		return leased;
	}

}
