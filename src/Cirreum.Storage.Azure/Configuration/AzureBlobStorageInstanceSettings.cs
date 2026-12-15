namespace Cirreum.Storage.Configuration;

using Cirreum.ServiceProvider.Configuration;
using Cirreum.Storage.Health;

public class AzureBlobStorageInstanceSettings
	: ServiceProviderInstanceSettings<AzureBlobStorageHealthCheckOptions> {

	/// <summary>
	/// Overrides the base health check options with Azure-specific settings.
	/// </summary>
	public override AzureBlobStorageHealthCheckOptions? HealthOptions { get; set; }
		= new AzureBlobStorageHealthCheckOptions();

	/// <summary>
	/// Optional <see cref="BlobClientOptions"/>.
	/// </summary>
	public BlobClientOptions? ClientOptions { get; set; }

	/// <summary>
	/// A <see cref="Uri"/> referencing the blob service.
	/// This is likely to be similar to "https://{account_name}.blob.core.windows.net".
	/// </summary>
	/// <remarks>
	/// Must not contain shared access signature.
	/// </remarks>
	internal Uri? ServiceUri { get; private set; }

	/// <summary>
	/// Sets the <see cref="ServiceProviderInstanceSettings.ConnectionString"/> to the specified
	/// <paramref name="rawValue"/>, and the <see cref="ServiceUri"/> when the value is an absolute URI.
	/// </summary>
	/// <param name="rawValue">The blob service URI or a key-based connection string.</param>
	public override void ParseConnectionString(string rawValue) {
		this.ConnectionString = rawValue;
		this.ServiceUri = Uri.TryCreate(rawValue, UriKind.Absolute, out var uri) ? uri : null;
	}

}