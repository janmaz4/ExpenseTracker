using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace ExpenseTracker.Api.Tests;

// Replaces the AI service: returns the queued answers in order and records the requests.
public class FakeAi : HttpMessageHandler
{
    private readonly ConcurrentQueue<string> _answers = new();

    public ConcurrentQueue<JsonElement> Requests { get; } = new();
    public HttpStatusCode Status { get; set; }

    public void Reset(params string[] categories)
    {
        Status = HttpStatusCode.OK;
        Requests.Clear();
        _answers.Clear();
        foreach (var category in categories)
        {
            _answers.Enqueue(JsonSerializer.Serialize(new { category }));
        }
    }

    public void EnqueueRaw(string content) => _answers.Enqueue(content);

    // The factory disposes handlers, but this one is shared by all tests.
    protected override void Dispose(bool disposing) { }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Enqueue(await request.Content!.ReadFromJsonAsync<JsonElement>(cancellationToken));
        if (Status != HttpStatusCode.OK)
        {
            return new HttpResponseMessage(Status);
        }
        Assert.True(_answers.TryDequeue(out var content), "Unexpected AI request.");
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(new { choices = new[] { new { message = new { content } } } })
        };
    }
}
