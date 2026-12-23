using Microsoft.UI.Xaml;

namespace GestureSign.WinUI;

public sealed partial class MainWindow
{
    // Settings-page entry points are isolated from navigation. Their legacy
    // bodies remain in the shell temporarily while controls are migrated.
    private UIElement BuildOptionsPageFromService() => BuildOptionsPageCore();
    private UIElement BuildTouchPadPageFromService() => BuildTouchPadPageCore();
}
