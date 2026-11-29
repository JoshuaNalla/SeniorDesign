namespace Tests;
using System.Net;
using SeniorDesign.src.VideoCollection;

// A fake "network". The real HttpClient sends requests through a handler.
// We replace it with one that never touches the network. It records what was
// requested and returns a canned reply.
public sealed class StubHandler : HttpMessageHandler
{
    // A function (Func) that decides what reply to give for a request.
    private readonly Func<HttpRequestMessage, HttpResponseMessage> _respond;

    // Every request that came through, so tests can check what was sent.
    public List<HttpRequestMessage> Requests { get; } = new();

    // If no reply function is given, default to "200 OK with an empty JSON body".
    public StubHandler(Func<HttpRequestMessage, HttpResponseMessage>? respond = null)
        => _respond = respond ?? (_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{}") });

    // HttpClient calls this instead of using the network.
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();          // behave like a real handler when cancelled
        Requests.Add(request);                      // remember the request
        return Task.FromResult(_respond(request));  // hand back the canned reply
    }
}

public static class CameraTestHelpers
{
    // Builds a controller wired to a stub, so each test stays short.
    // Returns two things at once (a "tuple"): the controller and the stub.
    public static (GoProCameraController cam, StubHandler stub) Make(
        TransportType t = TransportType.WifiAp,
        Func<HttpRequestMessage, HttpResponseMessage>? respond = null)
    {
        var stub = new StubHandler(respond);
        var http = new HttpClient(stub) { BaseAddress = new Uri("http://10.5.5.9:8080") };
        return (new GoProCameraController(new CameraConnectionOptions("10.5.5.9", t), http), stub);
    }

    // A reply function that answers every request with the given status code.
    public static Func<HttpRequestMessage, HttpResponseMessage> Always(HttpStatusCode code)
        => _ => new HttpResponseMessage(code);

    public static string Path(HttpRequestMessage r) => r.RequestUri!.PathAndQuery;
}
