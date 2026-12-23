using GestureSign.Foundation.Localization;

namespace GestureSign.WinUI;

public sealed partial class MainWindow
{
    // The Chinese text documents the source wording; lookups use the English key.
    private string SharedText(string zh, string en) => SharedFormat(en);
    private string SharedFormat(string english, params object[] args) =>
        SharedLocalization.Format(ResolveUiCultureName(_uiCultureName), english, args);
}
