namespace Cirreum.Storage.Azure.Tests;

using Cirreum.Providers.Configuration;
using Cirreum.Storage;
using Cirreum.Storage.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

/// <summary>
/// Covers how the connection value selects identity-based or key-based authentication,
/// through the same registration path an application uses.
/// </summary>
public class AzureBlobStorageConnectionTests {

	private const string ServiceKey = "default";
	private const string ServiceUrl = "https://acct.blob.core.windows.net";
	private const string OtherServiceUrl = "https://other.blob.core.windows.net";
	private const string KeyConnectionString =
		"DefaultEndpointsProtocol=https;AccountName=acct;AccountKey=AAAA;EndpointSuffix=core.windows.net";

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public void ServiceUrl_FromConnectionStrings_CreatesClient(bool withCredential) {
		var builder = CreateBuilder(("Blobs", ServiceUrl));

		builder.AddAzureBlobStorageClient(ServiceKey, CreateSettings("Blobs", null, withCredential));

		ResolveAccountName(builder, ServiceKey).Should().Be("acct");
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public void ServiceUrl_FromInstanceSettings_CreatesClient(bool withCredential) {
		var builder = CreateBuilder();

		builder.AddAzureBlobStorageClient(ServiceKey, CreateSettings("Blobs", ServiceUrl, withCredential));

		ResolveAccountName(builder, ServiceKey).Should().Be("acct");
	}

	[Fact]
	public void ServiceUrl_WithEmptyInstanceConnectionString_CreatesClientForEachInstance() {
		var builder = CreateBuilder(("Blobs", ServiceUrl), ("Other", OtherServiceUrl));

		builder.AddAzureBlobStorageClient(ServiceKey, CreateSettings("Blobs", ""));
		builder.AddAzureBlobStorageClient("other", CreateSettings("Other", ""));

		ResolveAccountName(builder, ServiceKey).Should().Be("acct");
		ResolveAccountName(builder, "other").Should().Be("other");
	}

	[Fact]
	public void SameServiceUrl_ForTwoInstances_Throws() {
		var builder = CreateBuilder(("Blobs", ServiceUrl), ("Other", ServiceUrl));
		builder.AddAzureBlobStorageClient(ServiceKey, CreateSettings("Blobs"));

		var act = () => builder.AddAzureBlobStorageClient("other", CreateSettings("Other"));

		act.Should().Throw<InvalidOperationException>().WithMessage("*already been configured*");
	}

	[Fact]
	public void KeyConnectionString_CreatesClient() {
		var builder = CreateBuilder(("Blobs", KeyConnectionString));

		builder.AddAzureBlobStorageClient(ServiceKey, CreateSettings("Blobs"));

		ResolveAccountName(builder, ServiceKey).Should().Be("acct");
	}

	[Fact]
	public void KeyConnectionString_WithCredential_Throws() {
		var builder = CreateBuilder(("Blobs", KeyConnectionString));

		var act = () => builder.AddAzureBlobStorageClient(
			ServiceKey, CreateSettings("Blobs", null, withCredential: true));

		act.Should().Throw<InvalidOperationException>().WithMessage("*key-based connection string*");
	}

	[Fact]
	public void KeyConnectionString_ParsedAfterServiceUrl_SelectsKeyAuthentication() {
		var builder = CreateBuilder(("Blobs", KeyConnectionString));
		var settings = CreateSettings("Blobs", null, withCredential: true);
		settings.ParseConnectionString(ServiceUrl);

		var act = () => builder.AddAzureBlobStorageClient(ServiceKey, settings);

		act.Should().Throw<InvalidOperationException>().WithMessage("*key-based connection string*");
	}

	private static HostApplicationBuilder CreateBuilder(params (string Name, string Value)[] connectionStrings) {
		var builder = Host.CreateEmptyApplicationBuilder(null);
		builder.Configuration.AddInMemoryCollection(
			connectionStrings.Select(c => KeyValuePair.Create($"ConnectionStrings:{c.Name}", (string?)c.Value)));
		return builder;
	}

	private static AzureBlobStorageInstanceSettings CreateSettings(
		string name,
		string? connectionString = null,
		bool withCredential = false) => new() {
			Name = name,
			ConnectionString = connectionString,
			Credential = withCredential
				? new CredentialSettings { Mode = CredentialMode.ManagedIdentity }
				: null
		};

	private static string ResolveAccountName(HostApplicationBuilder builder, string serviceKey) {
		using var provider = builder.Services.BuildServiceProvider();
		return provider.GetRequiredKeyedService<ICloudStorageClient>(serviceKey).AccountName;
	}

}