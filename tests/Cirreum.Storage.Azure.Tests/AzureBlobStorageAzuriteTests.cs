namespace Cirreum.Storage.Azure.Tests;

using Cirreum.Storage;
using global::Azure;

/// <summary>
/// Covers what Azure Blob Storage does with the requests, against Azurite.
/// </summary>
public class AzureBlobStorageAzuriteTests(AzuriteFixture azurite) : IClassFixture<AzuriteFixture> {

	private async Task<CloudStorageContext> NewContainer() {
		var container = azurite.Client.UseContainer($"c{Guid.NewGuid():N}");
		await container.CreateIfNotExistsAsync();
		return container;
	}

	[Fact]
	public async Task A_lease_guards_the_blob_until_it_is_released() {
		var blob = (await this.NewContainer()).WithBlob("a.txt");
		await blob.UploadContentAsync("one", overwrite: true);

		var leased = await blob.AcquireLeaseAsync(TimeSpan.FromSeconds(15));
		var unleased = () => blob.UploadContentAsync("two", overwrite: true);
		await unleased.Should().ThrowAsync<RequestFailedException>().Where(e => e.Status == 412);

		await leased.UploadContentAsync("three", overwrite: true);
		await leased.SetMetaDataAsync(new Dictionary<string, string> { ["k"] = "v" });
		await leased.RenewLeaseAsync();
		await leased.ReleaseLeaseAsync();

		await blob.UploadContentAsync("four", overwrite: true);
		var afterRelease = () => leased.UploadContentAsync("five", overwrite: true);
		await afterRelease.Should().ThrowAsync<InvalidOperationException>();
	}

	[Fact]
	public async Task A_lease_acquired_before_can_be_used_again_by_its_id() {
		var blob = (await this.NewContainer()).WithBlob("a.txt");
		await blob.UploadContentAsync("one", overwrite: true);
		var leaseId = (await blob.AcquireLeaseAsync(Timeout.InfiniteTimeSpan)).LeaseId!;

		var again = blob.WithLease(leaseId);
		await again.UploadContentAsync("two", overwrite: true);
		await again.DeleteBlobAsync();

		(await blob.ExistsAsync()).Should().BeFalse();
	}

	[Fact]
	public async Task A_broken_lease_lets_another_lease_be_acquired() {
		var blob = (await this.NewContainer()).WithBlob("a.txt");
		await blob.UploadContentAsync("one", overwrite: true);
		await blob.AcquireLeaseAsync(Timeout.InfiniteTimeSpan);

		var remaining = await blob.BreakLeaseAsync(TimeSpan.Zero);
		var next = await blob.AcquireLeaseAsync(TimeSpan.FromSeconds(15));

		remaining.Should().Be(TimeSpan.Zero);
		next.LeaseId.Should().NotBeNullOrWhiteSpace();
	}

	[Fact]
	public async Task Overwrite_false_with_metadata_keeps_the_metadata_and_refuses_a_second_upload() {
		var blob = (await this.NewContainer()).WithBlob("a.txt");
		var file = Path.GetTempFileName();
		await File.WriteAllTextAsync(file, "x");

		try {
			await blob.UploadFileAsync(file, overwrite: false, new Dictionary<string, string> { ["owner"] = "me" });
			var second = () => blob.UploadFileAsync(file, overwrite: false, new Dictionary<string, string> { ["owner"] = "you" });
			await second.Should().ThrowAsync<RequestFailedException>().Where(e => e.Status == 409);
		} finally {
			File.Delete(file);
		}

		(await blob.GetMetaDataAsync()).Should().Contain("owner", "me");
	}

	[Fact]
	public async Task Blobs_are_listed_with_their_size_type_and_etag() {
		var container = await this.NewContainer();
		await container.WithBlob("in/a.json").UploadContentAsync("{}", new UploadBlobOptions { ContentType = "application/json" });
		await container.WithBlob("out/b.txt").UploadContentAsync("x", overwrite: true);

		var listed = await container.ListBlobsAsync("in/").ToListAsync();

		var blob = listed.Should().ContainSingle().Subject;
		blob.BlobId.Should().Be("in/a.json");
		blob.Size.Should().Be(2);
		blob.ContentType.Should().Be("application/json");
		blob.Etag.Should().NotBeNullOrWhiteSpace();
	}

	[Fact]
	public async Task A_download_to_a_stream_returns_the_content() {
		var blob = (await this.NewContainer()).WithBlob("a.txt");
		await blob.UploadContentAsync("hello", overwrite: true);
		using var destination = new MemoryStream();

		await blob.DownloadStreamAsync(destination);

		System.Text.Encoding.UTF8.GetString(destination.ToArray()).Should().Be("hello");
	}

	[Fact]
	public async Task Deleting_a_container_twice_succeeds() {
		var container = await this.NewContainer();
		await container.DeleteContainerAsync();

		var again = () => azurite.Client.UseContainer(container.ContainerId).DeleteContainerAsync();

		await again.Should().NotThrowAsync();
	}

	[Fact]
	public async Task An_etag_condition_is_applied() {
		var blob = (await this.NewContainer()).WithBlob("a.txt");
		await blob.UploadContentAsync("one", overwrite: true);

		var act = () => blob.SetMetaDataAsync(
			new Dictionary<string, string> { ["k"] = "v" },
			new BlobConditions { IfMatch = "\"0x8D0000000000000\"" });

		await act.Should().ThrowAsync<RequestFailedException>().Where(e => e.Status == 412);
	}

}
