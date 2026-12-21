namespace Cirreum.Storage;

/// <summary>
/// Conditions for an operation on an Azure blob: the conditions of <see cref="BlobConditions"/>, and the lease and tag
/// conditions that only Azure has.
/// </summary>
public sealed record AzureBlobConditions : BlobConditions {

	/// <summary>
	/// Initializes a new instance of the <see cref="AzureBlobConditions"/> class.
	/// </summary>
	public AzureBlobConditions() {
	}

	internal AzureBlobConditions(BlobConditions conditions) : base(conditions) {
	}

	/// <summary>
	/// The id of the lease the blob must be under. A context returned by
	/// <see cref="AzureBlobLeaseExtensions.AcquireLeaseAsync"/> sets it for you.
	/// </summary>
	public string? LeaseId { get; set; }

	/// <summary>
	/// A SQL-like expression over the blob's tags that must be true, such as <c>"status" = 'ready'</c>.
	/// </summary>
	public string? TagConditions { get; set; }

}
