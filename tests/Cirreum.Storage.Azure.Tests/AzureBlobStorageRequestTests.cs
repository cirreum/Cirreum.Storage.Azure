namespace Cirreum.Storage.Azure.Tests;

using Cirreum.Storage;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Cirreum.Storage.Health;
using System.Net;
using System.Text;

/// <summary>
/// Covers what reaches Azure Blob Storage, by recording the requests of the real client.
/// </summary>
public class AzureBlobStorageRequestTests {

	private const string TagCondition = "\"status\" = 'ready'";

	[Fact]
	public async Task Lease_id_and_tag_conditions_are_sent() {
		using var storage = new RecordingStorage();

		await storage.Client.UseContainer("docs").WithBlob("a.txt").UploadContentAsync("x", new UploadBlobOptions {
			RequestConditions = new AzureBlobConditions { LeaseId = "lease-1", TagConditions = TagCondition }
		});

		var request = storage.Requests.Should().ContainSingle().Subject;
		request.Header("x-ms-lease-id").Should().Be("lease-1");
		request.Header("x-ms-if-tags").Should().Be(TagCondition);
	}

	[Fact]
	public async Task Metadata_with_overwrite_false_is_one_request_that_refuses_an_existing_blob() {
		using var storage = new RecordingStorage();
		var file = Path.GetTempFileName();
		await File.WriteAllTextAsync(file, "x");

		try {
			await storage.Client.UseContainer("docs").WithBlob("a.txt")
				.UploadFileAsync(file, overwrite: false, new Dictionary<string, string> { ["owner"] = "me" });
		} finally {
			File.Delete(file);
		}

		var request = storage.Requests.Should().ContainSingle().Subject;
		request.Header("If-None-Match").Should().Be("*");
		request.Header("x-ms-meta-owner").Should().Be("me");
	}

	[Fact]
	public async Task Content_type_is_sent() {
		using var storage = new RecordingStorage();

		await storage.Client.UseContainer("docs").WithBlob("a.json")
			.UploadContentAsync("{}", new UploadBlobOptions { ContentType = "application/json" });

		storage.Requests.Should().ContainSingle().Which.Header("x-ms-blob-content-type").Should().Be("application/json");
	}

	[Fact]
	public async Task An_initial_transfer_size_above_two_gigabytes_is_accepted() {
		using var storage = new RecordingStorage();

		await storage.Client.UseContainer("docs").WithBlob("a.txt").UploadContentAsync("x", new UploadBlobOptions {
			TransferOptions = new() { InitialTransferSize = 3L * 1024 * 1024 * 1024 }
		});

		storage.Requests.Should().ContainSingle();
	}

	[Fact]
	public async Task Deleting_a_container_that_does_not_exist_succeeds() {
		using var storage = new RecordingStorage();
		storage.Handler.Respond = _ => RecordingHandler.Error(HttpStatusCode.NotFound, "ContainerNotFound");

		var act = () => storage.Client.UseContainer("missing").DeleteContainerAsync();

		await act.Should().NotThrowAsync();
	}

	[Fact]
	public async Task Conditions_of_another_provider_are_refused_before_any_request() {
		using var storage = new RecordingStorage();

		var act = () => storage.Client.UseContainer("docs").WithBlob("a.txt")
			.SetMetaDataAsync(new Dictionary<string, string>(), new OtherConditions { Generation = "7" });

		await act.Should().ThrowAsync<NotSupportedException>().WithMessage("*OtherConditions*");
		storage.Requests.Should().BeEmpty();
	}

	[Fact]
	public async Task A_download_checks_the_checksum_it_asks_for() {
		using var storage = new RecordingStorage();
		storage.Handler.Respond = _ => WrongChecksumDownload("hello");

		var act = () => storage.Client.UseContainer("docs").WithBlob("a.txt").DownloadStreamAsync(new MemoryStream(), new DownloadBlobOptions {
			TransferOptions = new() { InitialTransferSize = 1024, MaximumTransferSize = 1024 },
			TransferValidation = new() { ChecksumAlgorithm = StorageChecksumAlgorithm.MD5 }
		});

		await act.Should().ThrowAsync<Exception>();
		storage.Requests.Should().ContainSingle().Which.Header("x-ms-range-get-content-md5").Should().Be("true");
	}

	[Fact]
	public async Task A_download_without_checksum_validation_is_refused_before_any_request() {
		using var storage = new RecordingStorage();

		var act = () => storage.Client.UseContainer("docs").WithBlob("a.txt").DownloadStreamAsync(new MemoryStream(), new DownloadBlobOptions {
			TransferValidation = new() { ChecksumAlgorithm = StorageChecksumAlgorithm.MD5, AutoValidateChecksum = false }
		});

		await act.Should().ThrowAsync<NotSupportedException>().WithMessage("*AutoValidateChecksum*");
		storage.Requests.Should().BeEmpty();
	}

	[Fact]
	public async Task A_leased_context_makes_its_changes_under_the_lease() {
		using var storage = new RecordingStorage();
		var blob = storage.Client.UseContainer("docs").WithBlob("a.txt");

		var leased = await blob.AcquireLeaseAsync(TimeSpan.FromSeconds(15));
		storage.Requests.Clear();
		await leased.UploadContentAsync("x", overwrite: true);
		await leased.SetMetaDataAsync(new Dictionary<string, string> { ["k"] = "v" });
		await leased.SetTagsAsync(new Dictionary<string, string> { ["k"] = "v" });
		await leased.DeleteBlobAsync();

		leased.LeaseId.Should().Be("service-lease");
		blob.LeaseId.Should().BeNull();
		storage.Requests.Should().HaveCount(4).And.OnlyContain(r => r.Header("x-ms-lease-id") == "service-lease");
	}

	[Fact]
	public async Task A_leased_context_leaves_reads_other_blobs_and_the_callers_options_alone() {
		using var storage = new RecordingStorage();
		var leased = storage.Client.UseContainer("docs").WithBlob("a.txt").WithLease("lease-1");
		var options = new UploadBlobOptions { RequestConditions = new BlobConditions { IfMatch = "\"e1\"" } };

		await leased.UploadContentAsync("x", options);
		await leased.WithBlob("b.txt").UploadContentAsync("x", overwrite: true);
		await leased.ExistsAsync();

		storage.Requests[0].Header("x-ms-lease-id").Should().Be("lease-1");
		storage.Requests[0].Header("If-Match").Should().Be("\"e1\"");
		storage.Requests[1].Header("x-ms-lease-id").Should().BeNull();
		storage.Requests[2].Header("x-ms-lease-id").Should().BeNull();
		options.RequestConditions.Should().BeOfType<BlobConditions>();
	}

	[Fact]
	public async Task A_lease_id_the_caller_sets_wins() {
		using var storage = new RecordingStorage();
		var leased = storage.Client.UseContainer("docs").WithBlob("a.txt").WithLease("lease-1");

		await leased.SetMetaDataAsync(new Dictionary<string, string>(), new AzureBlobConditions { LeaseId = "lease-2" });

		storage.Requests.Should().ContainSingle().Which.Header("x-ms-lease-id").Should().Be("lease-2");
	}

	[Fact]
	public async Task Renewing_and_releasing_use_the_lease_id_of_the_context() {
		using var storage = new RecordingStorage();
		var leased = storage.Client.UseContainer("docs").WithBlob("a.txt").WithLease("lease-1");

		await leased.RenewLeaseAsync();
		await leased.ReleaseLeaseAsync();

		storage.Requests.Select(r => (r.Header("x-ms-lease-action"), r.Header("x-ms-lease-id")))
			.Should().Equal(("renew", "lease-1"), ("release", "lease-1"));
	}

	[Fact]
	public async Task Changes_after_a_release_are_refused() {
		using var storage = new RecordingStorage();
		var leased = storage.Client.UseContainer("docs").WithBlob("a.txt").WithLease("lease-1");
		await leased.ReleaseLeaseAsync();
		storage.Requests.Clear();

		var upload = () => leased.UploadContentAsync("x", overwrite: true);
		var renew = () => leased.RenewLeaseAsync();

		await upload.Should().ThrowAsync<InvalidOperationException>().WithMessage("*released*");
		await renew.Should().ThrowAsync<InvalidOperationException>().WithMessage("*released*");
		storage.Requests.Should().BeEmpty();
	}

	[Fact]
	public async Task A_lease_id_is_not_a_condition_of_a_lease_operation() {
		using var storage = new RecordingStorage();

		var act = () => storage.Client.UseContainer("docs").WithBlob("a.txt")
			.AcquireLeaseAsync(TimeSpan.FromSeconds(15), new AzureBlobConditions { LeaseId = "lease-1" });

		await act.Should().ThrowAsync<NotSupportedException>();
		storage.Requests.Should().BeEmpty();
	}

	[Fact]
	public async Task Another_providers_client_cannot_lease() {
		var other = Substitute.For<ICloudStorageClient>();

		var act = () => other.UseContainer("docs").WithBlob("a.txt").AcquireLeaseAsync(TimeSpan.FromSeconds(15));

		await act.Should().ThrowAsync<NotSupportedException>().WithMessage("*'docs'*");
		other.ReceivedCalls().Should().BeEmpty();
	}

	[Fact]
	public async Task Each_instance_has_its_own_health_result() {
		using var healthy = new RecordingStorage("one");
		using var failing = new RecordingStorage("two");
		healthy.Handler.Respond = _ => EmptyContainerList();
		failing.Handler.Respond = _ => RecordingHandler.Error(HttpStatusCode.Forbidden, "AuthorizationFailure");
		using var cache = new MemoryCache(new MemoryCacheOptions());
		var options = new AzureBlobStorageHealthCheckOptions { CachedResultTimeout = TimeSpan.FromMinutes(1) };

		var first = await Check(new AzureBlobStorageHealthCheck("one", healthy.Client, false, cache, options));
		var second = await Check(new AzureBlobStorageHealthCheck("two", failing.Client, false, cache, options));

		first.Status.Should().Be(HealthStatus.Healthy);
		second.Status.Should().Be(HealthStatus.Unhealthy);
	}

	[Fact]
	public async Task A_cancelled_health_check_reports_the_cancellation() {
		using var storage = new RecordingStorage();
		using var cache = new MemoryCache(new MemoryCacheOptions());
		using var check = new AzureBlobStorageHealthCheck(
			"default", storage.Client, false, cache, new() { CachedResultTimeout = TimeSpan.FromMinutes(1) });

		var act = () => check.CheckHealthAsync(Context(check), new CancellationToken(canceled: true));

		await act.Should().ThrowAsync<OperationCanceledException>();
	}

	private static Task<HealthCheckResult> Check(AzureBlobStorageHealthCheck check)
		=> check.CheckHealthAsync(Context(check));

	private static HealthCheckContext Context(IHealthCheck check)
		=> new() { Registration = new("storage", check, HealthStatus.Unhealthy, null) };

	private static HttpResponseMessage EmptyContainerList() {
		var response = new HttpResponseMessage(HttpStatusCode.OK) {
			Content = new StringContent(
				"""<?xml version="1.0" encoding="utf-8"?><EnumerationResults ServiceEndpoint="https://acct.blob.core.windows.net/"><Containers /><NextMarker /></EnumerationResults>""",
				Encoding.UTF8,
				"application/xml")
		};
		return response;
	}

	private static HttpResponseMessage WrongChecksumDownload(string body) {
		var bytes = Encoding.UTF8.GetBytes(body);
		var response = new HttpResponseMessage(HttpStatusCode.PartialContent) { Content = new ByteArrayContent(bytes) };
		response.Headers.ETag = new("\"0x8D0000000000001\"");
		response.Headers.Add("x-ms-blob-type", "BlockBlob");
		response.Content.Headers.ContentRange = new(0, bytes.Length - 1, bytes.Length);
		response.Content.Headers.ContentMD5 = new byte[16];
		response.Content.Headers.LastModified = DateTimeOffset.UtcNow;
		return response;
	}

}
