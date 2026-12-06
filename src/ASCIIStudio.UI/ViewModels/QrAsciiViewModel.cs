using ASCIIStudio.Converters;
using ASCIIStudio.UI.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ASCIIStudio.UI.ViewModels;

public sealed partial class QrAsciiViewModel : ObservableObject, IHotkeyHandler
{
    private readonly QrAsciiGenerator _generator;
    private readonly ExportHelperService _exportHelper;
    private readonly IAsciiDialogService _dialogs;

    public LocalizationService Loc => LocalizationService.Instance;

    [ObservableProperty] private string _payloadText = "https://neonicflow.ru";
    [ObservableProperty] private QrEccLevel _eccLevel = QrEccLevel.M;
    [ObservableProperty] private int _scale = 1;
    [ObservableProperty] private bool _invert;
    [ObservableProperty] private string _renderedQr = string.Empty;

    public IEnumerable<QrEccLevel> EccLevels => Enum.GetValues<QrEccLevel>();

    public QrAsciiViewModel(
        QrAsciiGenerator generator,
        ExportHelperService exportHelper,
        IAsciiDialogService dialogs)
    {
        _generator = generator;
        _exportHelper = exportHelper;
        _dialogs = dialogs;
        Regenerate();
    }

    partial void OnPayloadTextChanged(string value) => Regenerate();
    partial void OnEccLevelChanged(QrEccLevel value) => Regenerate();
    partial void OnScaleChanged(int value) => Regenerate();
    partial void OnInvertChanged(bool value) => Regenerate();

    [RelayCommand]
    private void CopyQr() => _exportHelper.CopyToClipboard(RenderedQr);

    [RelayCommand]
    private void ExportTxt() => _exportHelper.ExportPlainText(RenderedQr, "qr-ascii");

    public void OnSave() => ExportTxt();
    public void OnCopy() => CopyQr();

    private void Regenerate()
    {
        try
        {
            RenderedQr = _generator.Generate(PayloadText, new QrAsciiOptions(
                RenderMode: QrRenderMode.FullBlocks,
                EccLevel: EccLevel,
                BorderStyle: QrBorderStyle.None,
                QuietZone: 1,
                Scale: Scale,
                Invert: Invert));
        }
        catch (Exception ex)
        {
            _dialogs.ShowError("QR Generation Error", ex.Message);
        }
    }
}
