using System;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using System.Windows.Media.Imaging;
using System.Runtime.Versioning;

[assembly:TargetFramework(".NETFramework,Version=v4.8")]
[assembly:AssemblyTitle("MathSnap · 公式快截")]
[assembly:AssemblyDescription("MathSnap 公式识别工具")]
[assembly:AssemblyVersion("1.0.0.0")]
[assembly:AssemblyProduct("MathSnap")]

namespace MathSnap
{
    internal static class Program
    {
        internal static readonly string Root = AppDomain.CurrentDomain.BaseDirectory;
#if TESTS
        internal static readonly string Data=Root;
#else
        internal static readonly string Data=Path.Combine(Root,"Data");
#endif
        internal static Stream Resource(string name) { return typeof(Program).Assembly.GetManifestResourceStream(name); }
        internal static BitmapSource Picture(string key)
        {
            using (var s = Resource(key))
            {
                var decoder = BitmapDecoder.Create(s,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
                var im = decoder.Frames[decoder.Frames.Count - 1];
                im.Freeze();
                return im;
            }
        }
        [STAThread]
        private static int Main()
        {
            try
            {
                bool first;
                using (var wake = new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\MathSnap.Show.309D12227.V10",out first))
                {
                    if(!first) { wake.Set();return 0; }
                    Vault.Start(Data);
                    var app = new Application { ShutdownMode=ShutdownMode.OnExplicitShutdown };
                    using(var ui = new Desktop())
                    {
                        app.MainWindow = ui.Window;
                        ui.Start();
                        var listener = ThreadPool.RegisterWaitForSingleObject(wake,delegate(object state,bool timedOut) {
                            if(!app.Dispatcher.HasShutdownStarted)
                                app.Dispatcher.BeginInvoke(new Action(ui.BringToFront));
                        },null,Timeout.Infinite,false);
                        try { return app.Run(); }
                        finally { listener.Unregister(null); }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("启动或运行时遇到问题。\n"+ex.GetBaseException().Message,"MathSnap",MessageBoxButton.OK,MessageBoxImage.Warning);
                return 1;
            }
        }
    }
}
