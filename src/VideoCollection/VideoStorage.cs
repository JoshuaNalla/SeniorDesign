namespace SeniorDesign.src.VideoCollection;

/// <summary>
/// Where downloaded clips are saved, and the URL the UI uses to play them.
/// On Windows, MainPage maps <see cref="HostName"/> to <see cref="Folder"/> inside the WebView,
/// so <c>https://courtside-videos.local/clip.mp4</c> plays the file from disk.
/// </summary>
public sealed class VideoStorage
{
    public const string HostName = "courtside-videos.local";

    public VideoStorage(string folder, string? urlBase = null)
    {
        Folder = folder;
        UrlBase = urlBase ?? $"https://{HostName}/";
    }

    public string Folder { get; }
    public string UrlBase { get; }

    public string PathFor(string fileName) => Path.Combine(Folder, fileName);

    public string UrlFor(string fileName) => UrlBase + Uri.EscapeDataString(fileName);
}
