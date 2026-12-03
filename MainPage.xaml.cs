using SeniorDesign.src.VideoCollection;

namespace SeniorDesign;

public partial class MainPage : ContentPage
{
    public MainPage(VideoStorage videoStorage)
    {
        InitializeComponent();

        // The WebView can't load file:// paths, so serve the saved-videos folder under a
        // virtual host name. RecordingPanel plays clips from https://courtside-videos.local/<file>.
        Directory.CreateDirectory(videoStorage.Folder);
        blazorWebView.BlazorWebViewInitialized += (_, e) =>
        {
#if WINDOWS
            e.WebView.CoreWebView2.SetVirtualHostNameToFolderMapping(
                VideoStorage.HostName,
                videoStorage.Folder,
                Microsoft.Web.WebView2.Core.CoreWebView2HostResourceAccessKind.Allow);
#endif
        };
    }
}
