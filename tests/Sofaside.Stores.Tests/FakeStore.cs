using System.Net;

namespace Sofaside.Stores.Tests;

/// <summary>Answers requests by the start of their address and remembers what was asked.</summary>
internal sealed class FakeStore : HttpMessageHandler
{
    private readonly List<(string Start, HttpStatusCode Status, string Answer)> _answers = [];

    public List<(string Address, string? Token, string Body)> Asked { get; } = [];

    public FakeStore On(string start, string answer, HttpStatusCode status = HttpStatusCode.OK)
    {
        _answers.Add((start, status, answer));
        return this;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
    {
        var address = request.RequestUri!.AbsoluteUri;
        var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(token);
        lock (Asked)
        {
            Asked.Add((address, request.Headers.Authorization?.Parameter, body));
        }

        var match = _answers.FirstOrDefault(answer => address.StartsWith(answer.Start, StringComparison.Ordinal));
        return match.Start is null
            ? new HttpResponseMessage(HttpStatusCode.NotFound)
            : new HttpResponseMessage(match.Status) { Content = new StringContent(match.Answer) };
    }
}
