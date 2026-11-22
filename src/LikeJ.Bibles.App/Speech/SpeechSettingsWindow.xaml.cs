using System.Windows;

namespace LikeJ.Bibles.App.Speech;

/// <summary>朗讀設定：語音、語速、音量與三個朗讀方式；改動即時生效，關閉後由主視窗存檔。</summary>
public partial class SpeechSettingsWindow : Window
{
    private readonly SpeechViewModel _speech;

    public SpeechSettingsWindow(SpeechViewModel speech)
    {
        InitializeComponent();
        _speech = speech;
        DataContext = speech;
    }

    private void OnPreviewChineseClick(object sender, RoutedEventArgs e) => _speech.PreviewChinese();

    private void OnPreviewEnglishClick(object sender, RoutedEventArgs e) => _speech.PreviewEnglish();

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();
}
