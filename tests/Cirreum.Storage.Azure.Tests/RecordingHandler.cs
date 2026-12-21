namespace Cirreum.Storage.Azure.Tests;

using System.Net;

/// <summary>
/// Records what the Azure SDK sends, and answers each request with <see cref="Respond"/>.
/// </summary>
public sealed class RecordingHandler : HttpMessageHandler {

	public List<RecordedRequest> Requests { get; } = [];

	public Func<HttpRequestMessage, HttpResponseMessage> Respond { get; set; } = Success;

	protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) {
		var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		foreach (var (name, values) in request.Headers) {
			headers[name] = string.Join(",", values);
		}
		if (request.Content is not null) {
			foreach (var (name, values) in request.Content.Headers) {
				headers[name] = string.Join(",", values);
			}
		}
		this.Requests.Add(new(request.Method, request.RequestUri!, headers));
		var response = this.Respond(request);
		response.RequestMessage = request;
		return Task.FromResult(response);
	}

	/// <summary>
	/// The status code Azure Blob Storage answers each operation with.
	/// </summary>
	public static HttpResponseMessage Success(HttpRequestMessage request) {
		var query = request.RequestUri!.Query;
		var leaseAction = request.Headers.TryGetValues("x-ms-lease-action", out var actions) ? actions.Single() : null;
		var status = (request.Method.Method, leaseAction) switch {
			("DELETE", _) => HttpStatusCode.Accepted,
			("PUT", "acquire") => HttpStatusCode.Created,
			("PUT", "break") => HttpStatusCode.Accepted,
			("PUT", not null) => HttpStatusCode.OK,
			("PUT", _) when query.Contains("comp=tags") => HttpStatusCode.NoContent,
			("PUT", _) when query.Contains("comp=metadata") => HttpStatusCode.OK,
			("PUT", _) => HttpStatusCode.Created,
			_ => HttpStatusCode.OK
		};
		var response = new HttpResponseMessage(status) { Content = new ByteArrayContent([]) };
		response.Headers.ETag = new("\"0x8D0000000000001\"");
		response.Headers.Add("x-ms-lease-id", "service-lease");
		response.Content.Headers.LastModified = DateTimeOffset.UtcNow;
		return response;
	}

	public static HttpResponseMessage Error(HttpStatusCode status, string errorCode) {
		var response = new HttpResponseMessage(status) { Content = new ByteArrayContent([]) };
		response.Headers.Add("x-ms-error-code", errorCode);
		return response;
	}

}
