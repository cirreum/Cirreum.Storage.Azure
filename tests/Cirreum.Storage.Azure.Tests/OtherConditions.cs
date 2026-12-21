namespace Cirreum.Storage.Azure.Tests;

using Cirreum.Storage;

/// <summary>
/// Conditions of another provider, which Azure Blob Storage does not know.
/// </summary>
public sealed record OtherConditions : BlobConditions {

	public string? Generation { get; set; }

}
