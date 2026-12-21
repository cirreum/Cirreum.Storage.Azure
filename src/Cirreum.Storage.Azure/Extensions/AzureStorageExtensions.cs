namespace Cirreum.Storage.Extensions;

using Azure;
using Cirreum.Storage;

internal static class AzureStorageExtensions {

	public static void EnsureKnown(BlobConditions conditions) {
		if (conditions.GetType() != typeof(BlobConditions) && conditions is not AzureBlobConditions) {
			throw new NotSupportedException(
				$"The conditions type {conditions.GetType().Name} is not supported by Azure Blob Storage. " +
				$"Use {nameof(BlobConditions)} or {nameof(AzureBlobConditions)}.");
		}
	}

	public static BlobRequestConditions? AsAzureBlobRequestConditions(this BlobConditions? conditions) {
		if (conditions is null) {
			return null;
		}
		EnsureKnown(conditions);
		BlobRequestConditions result = new() {
			IfMatch = AsETag(conditions.IfMatch),
			IfNoneMatch = AsETag(conditions.IfNoneMatch),
			IfModifiedSince = conditions.IfModifiedSince,
			IfUnmodifiedSince = conditions.IfUnmodifiedSince,
		};
		if (conditions is AzureBlobConditions azure) {
			result.LeaseId = NullIfBlank(azure.LeaseId);
			result.TagConditions = NullIfBlank(azure.TagConditions);
		}
		return result;
	}

	public static BlobLeaseRequestConditions? AsAzureLeaseRequestConditions(this BlobConditions? conditions) {
		if (conditions is null) {
			return null;
		}
		EnsureKnown(conditions);
		var azure = conditions as AzureBlobConditions;
		if (!string.IsNullOrWhiteSpace(azure?.LeaseId)) {
			throw new NotSupportedException("A lease id is not a condition of a lease operation.");
		}
		return new() {
			IfMatch = AsETag(conditions.IfMatch),
			IfNoneMatch = AsETag(conditions.IfNoneMatch),
			IfModifiedSince = conditions.IfModifiedSince,
			IfUnmodifiedSince = conditions.IfUnmodifiedSince,
			TagConditions = NullIfBlank(azure?.TagConditions),
		};
	}

	public static Azure.Storage.StorageTransferOptions AsAzureTransferOptions(this TransferOptions options) {
		return new() {
			InitialTransferSize = options.InitialTransferSize,
			MaximumTransferSize = options.MaximumTransferSize,
			MaximumConcurrency = options.MaximumConcurrency,
		};
	}

	public static Azure.Storage.UploadTransferValidationOptions? AsAzureUploadTransferValidation(
		this TransferValidationOptions? options) {
		if (options is null) {
			return null;
		}
		return new() {
			ChecksumAlgorithm = AsAzureChecksum(options.ChecksumAlgorithm)
		};
	}

	public static Azure.Storage.DownloadTransferValidationOptions? AsAzureDownloadTransferValidation(
		this TransferValidationOptions? options) {
		if (options is null) {
			return null;
		}
		// A download to a file or a stream never hands the checksum to the caller, so Azure must check it.
		if (!options.AutoValidateChecksum && options.ChecksumAlgorithm is not StorageChecksumAlgorithm.None) {
			throw new NotSupportedException(
				"Azure Blob Storage validates the checksum of a download to a file or a stream itself, so " +
				$"{nameof(TransferValidationOptions.AutoValidateChecksum)} cannot be false.");
		}
		return new() {
			ChecksumAlgorithm = AsAzureChecksum(options.ChecksumAlgorithm)
		};
	}

	private static Azure.Storage.StorageChecksumAlgorithm AsAzureChecksum(StorageChecksumAlgorithm algorithm) {
		return algorithm switch {
			StorageChecksumAlgorithm.Auto => Azure.Storage.StorageChecksumAlgorithm.Auto,
			StorageChecksumAlgorithm.None => Azure.Storage.StorageChecksumAlgorithm.None,
			StorageChecksumAlgorithm.MD5 => Azure.Storage.StorageChecksumAlgorithm.MD5,
			_ => throw new ArgumentOutOfRangeException(nameof(algorithm), algorithm, null)
		};
	}

	private static ETag? AsETag(string? value) {
		if (string.IsNullOrWhiteSpace(value)) {
			return null;
		}
		return value == "*" ? ETag.All : new ETag(value);
	}

	private static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;

}
