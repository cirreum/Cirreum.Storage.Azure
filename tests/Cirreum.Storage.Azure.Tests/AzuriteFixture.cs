namespace Cirreum.Storage.Azure.Tests;

using Cirreum.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;

/// <summary>
/// Starts the Azurite blob service on a free port, in memory, for the tests that need a real service.
/// Install it with <c>npm install -g azurite</c>.
/// </summary>
public sealed class AzuriteFixture : IAsyncLifetime {

	// The well-known development account of the storage emulators.
	private const string AccountKey =
		"Eby8vdM02xNOcqFlqUwJPLlmEtlCDXJ1OUzFT50uSRZ6IFsuFq2UVErCz4I6tq/K1SZFPTOtr/KBHBeksoGMGw==";

	private Process? _azurite;
	private ServiceProvider? _provider;

	public ICloudStorageClient Client { get; private set; } = null!;

	public async Task InitializeAsync() {
		var port = FreePort();
		var start = new ProcessStartInfo {
			FileName = OperatingSystem.IsWindows() ? "cmd.exe" : "azurite-blob",
			Arguments = (OperatingSystem.IsWindows() ? "/c azurite-blob " : "")
				+ $"--blobHost 127.0.0.1 --blobPort {port} --inMemoryPersistence --silent --skipApiVersionCheck",
			UseShellExecute = false,
			RedirectStandardOutput = true,
			RedirectStandardError = true,
			CreateNoWindow = true
		};
		this._azurite = Process.Start(start)
			?? throw new InvalidOperationException("Azurite could not be started. Install it with: npm install -g azurite");

		var deadline = DateTime.UtcNow.AddSeconds(30);
		while (!await Listening(port)) {
			if (this._azurite.HasExited || DateTime.UtcNow > deadline) {
				throw new InvalidOperationException(
					"Azurite did not start. Install it with: npm install -g azurite. " + await this._azurite.StandardError.ReadToEndAsync());
			}
			await Task.Delay(200);
		}

		var builder = Host.CreateEmptyApplicationBuilder(null);
		builder.AddAzureBlobStorageClient("azurite",
			$"DefaultEndpointsProtocol=http;AccountName=devstoreaccount1;AccountKey={AccountKey};" +
			$"BlobEndpoint=http://127.0.0.1:{port}/devstoreaccount1;");
		this._provider = builder.Services.BuildServiceProvider();
		this.Client = this._provider.GetRequiredKeyedService<ICloudStorageClient>("azurite");
	}

	public async Task DisposeAsync() {
		if (this._provider is not null) {
			await this._provider.DisposeAsync();
		}
		if (this._azurite is { HasExited: false }) {
			this._azurite.Kill(entireProcessTree: true);
			await this._azurite.WaitForExitAsync();
		}
		this._azurite?.Dispose();
	}

	private static int FreePort() {
		using var listener = new TcpListener(IPAddress.Loopback, 0);
		listener.Start();
		return ((IPEndPoint)listener.LocalEndpoint).Port;
	}

	private static async Task<bool> Listening(int port) {
		try {
			using var client = new TcpClient();
			await client.ConnectAsync(IPAddress.Loopback, port);
			return true;
		} catch (SocketException) {
			return false;
		}
	}

}
