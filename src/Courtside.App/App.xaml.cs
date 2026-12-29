using SeniorDesign.VideoCollection;

namespace SeniorDesign;

public partial class App : Application
{
    public App(VideoStorage videoStorage)
    {
        InitializeComponent();

        MainPage = new MainPage(videoStorage);
    }
}
