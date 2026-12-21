namespace Cirreum.Storage.Azure.Tests;

public sealed record RecordedRequest(HttpMethod Method, Uri Uri, IReadOnlyDictionary<string, string> Headers) {

	public string? Header(string name) => this.Headers.TryGetValue(name, out var value) ? value : null;

}
