namespace Cirreum.Storage.Azure.Tests;

using global::Azure.Core.Pipeline;
using global::Azure.Storage.Blobs;
using Cirreum.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

/// <summary>
/// An <see cref="ICloudStorageClient"/> registered as an application registers it, whose requests are recorded rather
/// than sent.
/// </summary>
public sealed class RecordingStorage : IDisposable {

	private const string ConnectionString =
		"DefaultEndpointsProtocol=https;AccountName=acct;AccountKey=AAAA;EndpointSuffix=core.windows.net";

	private readonly ServiceProvider _provider;

	public RecordingStorage(string serviceKey = "default") {
		var builder = Host.CreateEmptyApplicationBuilder(null);
		builder.AddAzureBlobStorageClient(serviceKey, ConnectionString, options => {
			options.Transport = new HttpClientTransport(new HttpClient(this.Handler));
			options.Retry.MaxRetries = 0;
		});
		this._provider = builder.Services.BuildServiceProvider();
		this.Client = this._provider.GetRequiredKeyedService<ICloudStorageClient>(serviceKey);
	}

	public RecordingHandler Handler { get; } = new();

	public ICloudStorageClient Client { get; }

	public List<RecordedRequest> Requests => this.Handler.Requests;

	public void Dispose() => this._provider.Dispose();

}
