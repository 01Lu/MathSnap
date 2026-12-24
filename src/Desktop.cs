using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Forms = System.Windows.Forms;

namespace MathSnap
{
    internal sealed partial class Desktop : IDisposable
    {
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int w,int h,uint flags);
        [DllImport("dwmapi.dll")] static extern int DwmFlush();
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h,int a,ref int value,int size);

        internal readonly Window Window;
        readonly StackPanel body;
        readonly List<Shot> recent = new List<Shot>();
        readonly DispatcherTimer toastTimer = new DispatcherTimer {Interval = TimeSpan.FromSeconds(3)};
        readonly string[] actions = {"截图识别","截图校对","识别剪贴板图片","上次结果"};
        readonly string[] tips = {"发送选区给当前模型，按通用设置处理识别结果","识别完成后打开校对页，手动复制","将剪贴板里的图片发送给当前模型识别","重新打开最近一次截图或导入的图片"};
        Forms.NotifyIcon tray;
        System.Drawing.Icon trayIcon;
        HwndSource hook;
        IntPtr handle;
        Hotkeys hotkeys;
        bool active, exiting, inCapture;
        int page, recording=-1;
        string[] draft;
        Shot current;
        int returnPage;

        T Find<T>(string name) where T:FrameworkElement { return (T)Window.FindName(name); }
        internal Desktop()
        {
#if TESTS
            // Isolate test controls and persistence from any portable app data.
            string testRoot=Path.Combine(Program.Root,"check-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(testRoot);
            preferencesPath=Path.Combine(testRoot,"preferences.json");
            history=new HistoryStore(Path.Combine(testRoot,"history"));
#endif
            settings=Preferences.Load(preferencesPath,out preferenceIssue);
            using (var s = Program.Resource("window")) Window = (Window)XamlReader.Load(s);
            var area = SystemParameters.WorkArea;
            Window.Width = Math.Min(Window.Width,area.Width-48);
            Window.Height = Math.Min(Window.Height,area.Height-45);
            Window.MinWidth=Math.Min(826,area.Width);
            Window.MinHeight=Math.Min(530,area.Height);
            Window.Width = Math.Max(Window.MinWidth,Window.Width);
            Window.Height = Math.Max(Window.MinHeight,Window.Height);
            Window.Icon=Find<Image>("Logo").Source=Program.Picture("icon");
            body=Find<StackPanel>("Body");
            Window.PreviewKeyDown+=OnKeys;
            Window.Deactivated+=delegate { if(recording>=0) { StopRecord(); Draw(); } };
            Window.Closing+=delegate(object sender,System.ComponentModel.CancelEventArgs e) {
                if(!exiting && active && tray!=null && tray.Visible && settings.Tray)
                {
                    e.Cancel=true;
                    MinimizeTray();
                }
            };
            Window.Closed+=delegate { exiting=true; FlushEdit(); CancelRecognition(); if(active) Application.Current.Shutdown(); };
            Find<Grid>("Titlebar").MouseLeftButtonDown+=Drag;
            Find<StackPanel>("Brand").MouseLeftButtonDown+=Drag;
            var buttons=Find<StackPanel>("WindowButtons");
            buttons.Children.Add(WinButton("\uE921","最小化",delegate{Window.WindowState=WindowState.Minimized;}));
            buttons.Children.Add(WinButton("\uE922","最大化 / 还原",Maximize));
            buttons.Children.Add(WinButton("\uE8BB","关闭窗口",delegate{ Window.Close(); }));
            editTimer.Tick+=delegate{FlushEdit();};
            toastTimer.Tick+=delegate{ClearNotice();};
        }

        void Drag(object sender, MouseButtonEventArgs e)
        {
            if(e.Handled||e.LeftButton!=MouseButtonState.Pressed)return;
            if(e.ClickCount==2) Maximize();
            else if(Window.WindowState!=WindowState.Maximized) Window.DragMove();
        }
        void Maximize() { Window.WindowState=Window.WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized; }

        internal void Start(bool trayVisible=true)
        {
            handle=new WindowInteropHelper(Window).EnsureHandle();
            hook=HwndSource.FromHwnd(handle);
            hook.AddHook(WndProc);
            int round=2;
            DwmSetWindowAttribute(handle,33,ref round,4);
            hotkeys=new Hotkeys(handle,Path.Combine(Program.Data,"hotkeys.ini"));
            hotkeys.Start();
            CreateTray(trayVisible);
            active=true;
            RestoreHistory();
            Draw();
            if(trayVisible && (settings.StartHidden || Environment.GetCommandLineArgs().Contains("--tray")) && tray!=null && tray.Visible &&
                string.IsNullOrEmpty(preferenceIssue) && string.IsNullOrEmpty(profiles.Warning) && string.IsNullOrEmpty(hotkeys.Warning) && string.IsNullOrEmpty(historyIssue))return;
            Window.Show();
#if !TESTS
            if(!File.Exists(Path.Combine(Program.Data,"welcome.done"))){
                if(Ask("欢迎使用 MathSnap 1.1.2 正式版","先试用离线公式粘贴，再配置图片识别模型。\n\n要打开「环境检测」向导吗？可随时从软件设置重新打开。")){
                    OpenCalibration();
                }
                try{using(File.Open(Path.Combine(Program.Data,"welcome.done"),FileMode.CreateNew,FileAccess.Write)){}}
                catch(IOException){}catch(UnauthorizedAccessException){}
            }
#endif
        }
#if TESTS
        // For offline layout checks. No tray icon, registrations, or capture.
        internal void Design(Hotkeys bindings, int index, Shot example)
        {
            hotkeys=bindings;
            if(example!=null && !recent.Contains(example)) recent.Add(example);
            current=example;
            page=index;
            draft=hotkeys.Keys;
            Draw();
        }
#endif
        IntPtr WndProc(IntPtr hwnd,int msg,IntPtr wParam,IntPtr lParam,ref bool handled)
        {
            if(msg==0x0312 && hotkeys!=null)
            {
                int a=hotkeys.Match(wParam);
                if(a>=0)
                {
                    handled=true;
                    if(!inCapture&&!exiting)Window.Dispatcher.BeginInvoke(new Action(delegate{RunAction(a);}));
                }
            }
            return IntPtr.Zero;
        }
        void CreateTray(bool visible)
        {
            using(var s=Program.Resource("icon")) trayIcon=new System.Drawing.Icon(s,32,32);
            var menu=new Forms.ContextMenuStrip();
            menu.Items.Add("打开 MathSnap",null,delegate{BringToFront();});
            menu.Items.Add(new Forms.ToolStripSeparator());
            for(int i=0;i<4;i++)
            {
                int a=i;
                menu.Items.Add(actions[i],null,delegate{RunAction(a);});
            }
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add("仅截取图片",null,delegate{RunAction(4);});
            menu.Items.Add("取消识别",null,delegate{CancelRecognition();});
            menu.Items.Add("模型管理",null,delegate{Go(6);BringToFront();});
            menu.Items.Add("软件设置",null,delegate{Go(3);BringToFront();});
            menu.Items.Add("用量统计",null,delegate{Go(7);BringToFront();});
            menu.Items.Add("退出 MathSnap",null,delegate{Exit();});
            tray=new Forms.NotifyIcon {Icon=trayIcon,Text="MathSnap · 公式快截",ContextMenuStrip=menu,Visible=visible};
            tray.DoubleClick+=delegate{BringToFront();};
        }
        void MinimizeTray()
        {
            if(tray==null)return;
            StopRecord();
            Window.Hide();
            Notice("已收起到托盘，双击图标可恢复窗口。");
        }
        internal void BringToFront()
        {
            if(inCapture||exiting||configOpen)return;
            if(!Window.IsVisible)Window.Show();
            if(Window.WindowState==WindowState.Minimized)Window.WindowState=WindowState.Normal;
            Window.Activate();
            SetForegroundWindow(handle);
        }
        void Exit()
        {
            if(exiting||inCapture)return;
            exiting=true;
            CancelRecognition();
            if(tray!=null)tray.Visible=false;
            if(hotkeys!=null)hotkeys.Dispose();
            Window.Close();
        }
        public void Dispose()
        {
            exiting=true;
            CancelRecognition();
            FlushEdit();
            toastTimer.Stop();
            if(floatNote!=null){floatNote.IsOpen=false;floatNote.Child=null;}
            if(hook!=null&&!hook.IsDisposed)hook.RemoveHook(WndProc);
            if(hotkeys!=null)hotkeys.Dispose();
            if(tray!=null)
            {
                tray.Visible=false;
                tray.ContextMenuStrip.Dispose();
                tray.Dispose();
            }
            if(trayIcon!=null)trayIcon.Dispose();
        }
        void ClearNotice() {toastTimer.Stop();if(floatNote!=null){floatNote.IsOpen=false;floatNote.Child=null;}Find<Border>("Toast").Visibility=Visibility.Collapsed;}
        void Notice(string text,bool error=false,Shot target=null,bool working=false)
        {
            ClearNotice();
            if(!Window.IsVisible||!Window.IsActive||Window.WindowState==WindowState.Minimized)
            {
                if(tray!=null && tray.Visible && (settings.Notifications||error||working))BackgroundNotice(text,error,target,working);
                return;
            }
            toastTimer.Interval=TimeSpan.FromSeconds(3);
            Find<TextBlock>("ToastText").Text=text+(target!=null&&!working?"  ·  "+ElapsedText(target):"");
            Find<Border>("Toast").Visibility=Visibility.Visible;
            toastTimer.Start();
        }
        void RunAction(int n)
        {
            if(inCapture||exiting||configOpen)return;
            StopRecord();
            if(pending!=null && n!=3){ Notice("正在识别，请稍候。也可从托盘菜单取消本次识别。",true);return; }
            if(n<=2&&!Ready())return;
            if(n==0||n==1||n==4) { Capture(n==1,n==4); return; }
            if(n==3)
            {
                if(recent.Count==0)Notice("还没有可用的截图记录。",true);
                else Preview(recent[0]);
                return;
            }
            try
            {
                var im=Pictures.ReadClipboard();
                if(im==null) {Notice("剪贴板中没有图片，请先复制图片。",true);return;}
                var row=new Shot(im,"剪贴板");
                Remember(row);
                if(n==2)Recognize(row,false);else Preview(row);
            }
            catch(Exception ex){Notice("无法读取图片。"+ex.Message,true);}
        }

        async void Capture(bool review,bool localOnly)
        {
            if(inCapture||exiting)return;
            inCapture=true;
            bool visible=Window.IsVisible && Window.WindowState!=WindowState.Minimized;
            IntPtr previous=GetForegroundWindow();
            bool fromHere=previous==handle||Window.IsActive;
            Shot shot=null;
            string error=null;
            ClearNotice();
            try
            {
                if(visible)Window.Hide();
                // Let DWM remove MathSnap and any tray menu before freezing pixels.
                await Task.Yield();
                if(DwmFlush()!=0)await Task.Delay(32);
                using(var box=new CaptureOverlay())
                {
                    box.ConfirmLabel=localOnly?"确认截图":review?"确认校对":"确认识别";
                    Forms.DialogResult answer=box.ShowDialog();
                    if(box.CaptureError!=null)throw box.CaptureError;
                    if(answer==Forms.DialogResult.OK && box.SelectionImage!=null)
                    {
                        using(var crop=box.SelectionImage)shot=new Shot(Pictures.FromScreen(crop),"区域截图");
                    }
                }
            }
            catch(Exception ex){error="截图未完成。"+ex.Message;}
            finally
            {
                inCapture=false;
                if(visible&&!exiting)
                {
                    Window.ShowActivated=fromHere;
                    Window.Show();
                    Window.ShowActivated=true;
                    if(!fromHere&&previous!=IntPtr.Zero)
                        SetWindowPos(handle,previous,0,0,0,0,0x13);
                }
                if(!fromHere && previous!=IntPtr.Zero && (!review||shot==null))
                    SetForegroundWindow(previous);
            }
            if(error!=null) {Notice(error,true);return;}
            if(shot==null||exiting)return;
            Remember(shot);
            if(localOnly) {Draw(); Copy(shot);}
            else Recognize(shot,review);
        }
        void Remember(Shot image)
        {
            FlushEdit();
            image.SessionOnly=!settings.History;
            recent.Insert(0,image);
            Persist(image);
            bool saved=settings.History && string.IsNullOrEmpty(history.Warning);
            foreach(var old in HistoryStore.Trim(recent)) {
                if(saved&&!old.SessionOnly) {history.Delete(old); CheckHistory();}
            }
        }
        void Copy(Shot image)
        {
            try {
                Pictures.Copy(image.Image);
                Notice("图片已复制  ·  "+image.Dimensions+"   可按 Ctrl + V 粘贴");
            }
            catch(Exception){Notice("剪贴板忙，截图已保留。请稍后在截图记录中重试复制。",true);}
        }
        void Save(Shot image)
        {
            if(image==null)return;
            try{
                string file=Pictures.Save(image.Image,Path.Combine(Program.Root,"截图"));
                Notice("已保存到程序目录下的「截图」文件夹\n"+file);
            }
            catch(Exception ex){Notice("无法保存图片。"+ex.Message,true);}
        }
        void Preview(Shot row)
        {
            if(page!=5)returnPage=page==1||page==2?page:0;
            current=row;
            Go(5);
#if !TESTS
            BringToFront();
#endif
        }
        void Go(int n)
        {
            StopRecord();
            if(n==3){draft=hotkeys.Keys;settingsTab=0;}
            if((n==1||n==2)&&page!=5&&page!=n){queryText="";historyPage=0;historyFilter=0;}
            if(n!=5)current=null;
            page=n;ClearNotice();
            Draw();
            Find<ScrollViewer>("Scroll").ScrollToTop();
        }
        void StopRecord()
        {
            if(recording<0)return;
            recording=-1;
            hotkeys.Resume();
        }
        void Record(int id)
        {
            StopRecord();
            hotkeys.Suspend();
            recording=id;
            Draw();
            Find<StackPanel>("Body").Focusable=true;
            Keyboard.Focus(body);
        }
        void OnKeys(object sender,KeyEventArgs e)
        {
            Key k=e.Key==Key.System?e.SystemKey:e.Key;
            if(recording>=0)
            {
                e.Handled=true;
                if(k==Key.Escape) {StopRecord();Draw();return;}
                if(k==Key.LeftShift||k==Key.RightShift||k==Key.LeftAlt||k==Key.RightAlt||k==Key.LeftCtrl||k==Key.RightCtrl)return;
                var mods=Keyboard.Modifiers;
                bool f=k>=Key.F1&&k<=Key.F11;
                if((mods&ModifierKeys.Windows)!=0||(!f&&((mods&(ModifierKeys.Alt|ModifierKeys.Control))==0 ||
                    !(k>=Key.A&&k<=Key.Z||k>=Key.D0&&k<=Key.D9))))
                { Notice("请按 Ctrl 或 Alt 加字母 / 数字，或使用 F1 至 F11。Esc 取消。",true);return; }
                string key=((mods&ModifierKeys.Control)!=0?"Ctrl + ":"")+((mods&ModifierKeys.Alt)!=0?"Alt + ":"")+
                    ((mods&ModifierKeys.Shift)!=0?"Shift + ":"")+(k>=Key.D0&&k<=Key.D9?((int)k-(int)Key.D0).ToString():k.ToString());
                draft[recording]=key;
                StopRecord();Draw();Notice("修改后请点击「保存快捷键」。");
                return;
            }
            if(k==Key.Escape && pending!=null){CancelRecognition();e.Handled=true;return;}
            if(e.OriginalSource is TextBox || e.OriginalSource is PasswordBox) {
                if(k==Key.Enter && Keyboard.Modifiers==ModifierKeys.Control && page==5 && current!=null && busyRow!=current) {CopySelected(current);e.Handled=true;}
                else if(k==Key.Escape && page==5){Go(returnPage);e.Handled=true;}
                return;
            }
            if(e.IsRepeat)return;
            if(k==Key.Escape&&page==5){Go(returnPage);e.Handled=true;}
            if(Keyboard.Modifiers==ModifierKeys.Control)
            {
                if(k==Key.V){RunAction(5);e.Handled=true;}
                if(page==5&&current!=null)
                {
                    if(k==Key.Enter && busyRow!=current){CopySelected(current);e.Handled=true;}
                    if(k==Key.C && busyRow!=current){if(current.Latex.Length>0)CopySelected(current);else Copy(current);e.Handled=true;}
                    if(k==Key.S){Save(current);e.Handled=true;}
                }
            }
        }
    }
}

