using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace LikeJ.Bibles.App;

public partial class App : Application
{
    /// <summary>一次只留一個視窗；第二次啟動就把已經開著的那個叫到前面。</summary>
    private const string InstanceMutexName = @"Local\LikeJ.Bibles.SingleInstance";

    private const string ActivateEventName = @"Local\LikeJ.Bibles.Activate";

    private Mutex? _instanceMutex;

    private EventWaitHandle? _activateSignal;

    /// <summary>
    /// 設計審核用的自動截圖。設定 LIKEJ_BIBLES_SCREENSHOT=&lt;檔案路徑&gt; 啟動，
    /// 視窗完成版面後把畫面輸出成 PNG 並結束；平常啟動完全不受影響。
    /// 由 tests\tools\screenshot.ps1 呼叫。
    /// </summary>
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var path = Environment.GetEnvironmentVariable("LIKEJ_BIBLES_SCREENSHOT");

        // 一次只開一個視窗：已經有人開著就把那個帶到前面，這個行程直接收掉。
        // 截圖模式例外——測試要在背景有實例時照樣截得到圖。
        if (string.IsNullOrWhiteSpace(path) && !TryBecomePrimaryInstance())
        {
            Shutdown();
            return;
        }

        if (string.IsNullOrWhiteSpace(path)) return;

        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1500) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            try
            {
                Capture(path);
            }
            finally
            {
                Shutdown();
            }
        };
        timer.Start();
    }

    /// <summary>
    /// 取得「唯一實例」的擁有權；回傳 false 代表已經有一個在跑（已通知它把視窗帶到前面）。
    /// </summary>
    private bool TryBecomePrimaryInstance()
    {
        _instanceMutex = new Mutex(initiallyOwned: true, InstanceMutexName, out var createdNew);

        if (createdNew)
        {
            StartActivationListener();
            return true;
        }

        // 已經開著：叫它把視窗帶到前面，這個行程就結束。
        if (EventWaitHandle.TryOpenExisting(ActivateEventName, out var signal))
        {
            using (signal) signal.Set();
        }

        return false;
    }

    /// <summary>第一個實例在背景等「再開一次」的通知，收到就把視窗叫回前景。</summary>
    private void StartActivationListener()
    {
        _activateSignal = new EventWaitHandle(false, EventResetMode.AutoReset, ActivateEventName);

        var listener = new Thread(() =>
        {
            while (_activateSignal.WaitOne())
                Dispatcher.BeginInvoke(new Action(BringToFront));
        })
        {
            IsBackground = true,
            Name = "LikeJ.Bibles.Activate",
        };
        listener.Start();
    }

    private void BringToFront()
    {
        if (MainWindow is not { } window) return;

        if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;

        window.Show();
        window.Activate();

        // 從別的行程被叫起來時，Windows 不見得給前景權；短暫 Topmost 是最穩的替代做法。
        var wasTopmost = window.Topmost;
        window.Topmost = true;
        window.Topmost = wasTopmost;
        window.Focus();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _activateSignal?.Dispose();
        _instanceMutex?.Dispose();
        base.OnExit(e);
    }

    private static void Capture(string path)
    {
        if (Current.MainWindow is not { } window) return;

        // 先整張視窗畫進記憶體（RenderTargetBitmap 是 WPF 自己的繪圖路徑，別的影像庫拿不到視覺樹），
        // 再裁掉原生邊框與標題列，只留客戶區；否則 PNG 右緣會多出黑色像素，審核量測會誤判。
        var dpi = VisualTreeHelper.GetDpi(window);
        var fullWidth = Math.Max(1, (int)Math.Round(window.ActualWidth * dpi.DpiScaleX));
        var fullHeight = Math.Max(1, (int)Math.Round(window.ActualHeight * dpi.DpiScaleY));

        var bitmap = new RenderTargetBitmap(fullWidth, fullHeight, 96 * dpi.DpiScaleX, 96 * dpi.DpiScaleY, PixelFormats.Pbgra32);
        bitmap.Render(window);

        BitmapSource output = bitmap;
        if (window.Content is FrameworkElement root)
        {
            var origin = root.TransformToAncestor(window).Transform(new Point(0, 0));
            var margin = root.Margin;
            var left = (int)Math.Round((origin.X - margin.Left) * dpi.DpiScaleX);
            var top = (int)Math.Round((origin.Y - margin.Top) * dpi.DpiScaleY);
            var width = (int)Math.Round((root.ActualWidth + margin.Left + margin.Right) * dpi.DpiScaleX);
            var height = (int)Math.Round((root.ActualHeight + margin.Top + margin.Bottom) * dpi.DpiScaleY);

            left = Math.Clamp(left, 0, fullWidth - 1);
            top = Math.Clamp(top, 0, fullHeight - 1);
            width = Math.Clamp(width, 1, fullWidth - left);
            height = Math.Clamp(height, 1, fullHeight - top);
            output = new CroppedBitmap(bitmap, new Int32Rect(left, top, width, height));
        }

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(output));

        var full = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        using var stream = File.Create(full);
        encoder.Save(stream);
    }
}
