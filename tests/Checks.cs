using System;
using System.Reflection;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Interop;
using System.Windows.Threading;
using Win=System.Windows.Forms;
using D=System.Drawing;

namespace MathSnap
{
    internal static class Tests
    {
        static int total;
        static void Assert(bool ok,string what) {
            if(!ok)throw new Exception("FAIL "+what);
            Console.WriteLine("PASS "+what);total++;
        }
        static object Call(object o,string name,params object[] args) {
            return o.GetType().GetMethod(name,BindingFlags.NonPublic|BindingFlags.Instance).Invoke(o,args);
        }
        static D.Bitmap Sample(int width=240,int height=120)
        {
            var pix=new D.Bitmap(width,height,D.Imaging.PixelFormat.Format32bppRgb);
            using(var g=D.Graphics.FromImage(pix)) {
                g.Clear(D.Color.White);
                using(var font=new D.Font("Cambria Math",27,D.FontStyle.Regular,D.GraphicsUnit.Pixel))
                    g.DrawString("a² + b² = c²",font,D.Brushes.DarkBlue,35,30);
            }
            pix.SetPixel(10,20,D.Color.FromArgb(20,90,180));
            pix.SetPixel(width-1,height-1,D.Color.LimeGreen);
            return pix;
        }
        static void Mouse(CaptureOverlay c,string what,int x,int y,bool right=false)
        {
            Call(c,"OnMouse"+what,new Win.MouseEventArgs(right?Win.MouseButtons.Right:Win.MouseButtons.Left,1,x,y,0));
        }
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        static void DragCheck()
        {
            var bounds=new D.Rectangle(0,0,1200,690);
            var sample=new D.Bitmap(1200,690,D.Imaging.PixelFormat.Format32bppRgb);
            using(var g=D.Graphics.FromImage(sample))
            using(var font=new D.Font("Cambria Math",33)){
                g.Clear(D.Color.White);
                g.DrawString("x² + y² = 25",font,D.Brushes.Black,404,292);
            }
            using(var overlay=new CaptureOverlay(sample,bounds))
            using(var actual=new D.Bitmap(1200,690))
            using(var reference=new D.Bitmap(1200,690))
            using(var g=D.Graphics.FromImage(actual))
            using(var expected=D.Graphics.FromImage(reference)){
                var start=new D.Point(372,268);
                Mouse(overlay,"Down",start.X,start.Y);
                Call(overlay,"OnPaint",new Win.PaintEventArgs(g,bounds));
                var before=D.Rectangle.Empty;
                var field=typeof(CaptureOverlay).GetField("lastTip",BindingFlags.Instance|BindingFlags.NonPublic);
                bool match=true;
                for(int i=0;i<32;i++){
                    var point=i==31?new D.Point(705,386):new D.Point((i*173+91)%1199,(i*107+82)%689);
                    var oldTip=(D.Rectangle)field.GetValue(overlay);
                    Mouse(overlay,"Move",point.X,point.Y);
                    var after=CaptureOverlay.Normalize(start,point,bounds);
                    var dirty=CaptureOverlay.Dirty(before,after,oldTip,point,Math.Max(1,g.DpiX/96),true,bounds);
                    g.SetClip(dirty);
                    Call(overlay,"OnPaint",new Win.PaintEventArgs(g,dirty));
                    g.ResetClip();
                    Call(overlay,"OnPaint",new Win.PaintEventArgs(expected,bounds));
                    for(int y=1;y<690;y+=11)for(int x=1;x<1200;x+=11)
                        if(actual.GetPixel(x,y)!=reference.GetPixel(x,y)){
                            if(match)Console.WriteLine("diff "+i+" "+x+","+y+" "+actual.GetPixel(x,y)+" "+reference.GetPixel(x,y)+" "+dirty);match=false;
                        }
                    before=after;
                }
                Assert(match,"32 simulated drag frames match full repaint at sampled pixels");
                Mouse(overlay,"Up",705,386);
                Call(overlay,"OnPaint",new Win.PaintEventArgs(g,bounds));
                actual.Clone(new D.Rectangle(265,190,650,310),D.Imaging.PixelFormat.Format32bppRgb).Save(Path.Combine(Program.Root,"capture-preview.png"),D.Imaging.ImageFormat.Png);
            }
        }
        static void AdjustChecks()
        {
            var bounds=new D.Rectangle(0,0,1000,600);
            foreach(int x in new[]{200,350,500})foreach(int y in new[]{200,260,320})
            using(var c=new CaptureOverlay(new D.Bitmap(1000,600),bounds)){
                Mouse(c,"Down",200,200);Mouse(c,"Up",500,320);
                Mouse(c,"Down",x,y);Mouse(c,"Move",x+12,y+7);Mouse(c,"Up",x+12,y+7);
                bool move=x==350 && y==260;
                var expected=D.Rectangle.FromLTRB(x==200||move?212:200,y==200||move?207:200,
                    x==500||move?512:500,y==320||move?327:320);
                Assert(c.SelectionBounds==expected && c.SelectionImage==null && c.DialogResult==Win.DialogResult.None,"edit grip "+x+","+y);
                var bar=c.ActionBounds;
                int bx=bar.Left+bar.Width*(move?1:3)/4,by=bar.Top+bar.Height/2;
                Mouse(c,"Down",bx,by);Mouse(c,"Up",bx,by);
                using(var img=c.SelectionImage){
                    Assert(move?img==null&&c.DialogResult==Win.DialogResult.Cancel:
                        img!=null&&img.Size==expected.Size&&c.DialogResult==Win.DialogResult.OK,"button result after adjustment");
                }
            }
            using(var c=new CaptureOverlay(new D.Bitmap(1000,600),bounds)){
                Mouse(c,"Down",150,120);Mouse(c,"Up",430,240);
                Mouse(c,"Down",240,165);Mouse(c,"Up",-150,-120);
                Assert(c.SelectionBounds==new D.Rectangle(0,0,280,120),"move clamps at desktop bounds");
                Mouse(c,"Down",280,120);Mouse(c,"Up",-5,-5);
                Assert(c.SelectionBounds.Size==new D.Size(4,4),"corner cannot invert or create empty crop");
                Mouse(c,"Down",440,350);Mouse(c,"Up",550,400);
                Assert(c.SelectionBounds==new D.Rectangle(440,350,110,50),"redraw outside");
                Call(c,"ProcessCmdKey",new Win.Message(),Win.Keys.Escape);
                Assert(c.DialogResult==Win.DialogResult.Cancel && c.SelectionImage==null,"escape after adjustment");
            }
            var screen=new D.Rectangle(480,0,520,600);
            foreach(float scale in new[]{1f,1.5f,2f}){
                var a=CaptureOverlay.ToolbarFor(new D.Rectangle(490,510,500,88),screen,scale);
                Assert(screen.Contains(a)&&a.Bottom<510 && screen.Contains(CaptureOverlay.ToolbarFor(screen,screen,scale)),"toolbar edge "+scale);
            }
        }
        static BitmapSource Crops()
        {
            using(var src=Sample())
            {
                var dc=CreateCompatibleDC(IntPtr.Zero);
                var bmp=src.GetHbitmap();
                var old=SelectObject(dc,bmp);
                try {
                    using(var dest=CaptureOverlay.ReadPixels(dc,new D.Rectangle(10,20,230,100)))
                    {

                        Assert(dest.GetPixel(0,0).B==180 && dest.GetPixel(229,99).ToArgb()==D.Color.LimeGreen.ToArgb(),"GDI BitBlt from controlled in-memory display");
                    }
                } finally { SelectObject(dc,old); DeleteObject(bmp); DeleteDC(dc); }
            }
            // Run the real modal loop in a fully invisible offscreen form with synthetic pixels.
            using(var dialog=new CaptureOverlay(Sample(),new D.Rectangle(-30000,-30000,240,120)))
            using(var watchdog=new Win.Timer{Interval=1700})
            {
                dialog.Opacity=0;
                dialog.TopMost=false;
                dialog.Shown+=delegate{
                    dialog.BeginInvoke(new Action(delegate{
                        Mouse(dialog,"Down",10,20);Mouse(dialog,"Move",210,95);Mouse(dialog,"Up",210,95);
                        Call(dialog,"ProcessCmdKey",new Win.Message(),Win.Keys.Enter);
                    }));
                };
                watchdog.Tick+=delegate{watchdog.Stop();dialog.DialogResult=Win.DialogResult.Cancel;};
                watchdog.Start();
                var response=dialog.ShowDialog();
                watchdog.Stop();
                Assert(response==Win.DialogResult.OK&&dialog.CaptureError==null,"modal window mouse capture and confirm");
                using(var selected=dialog.SelectionImage)
                    Assert(selected.Width==200&&selected.Height==75,"result retained after modal close");
            }
            var bounds=new D.Rectangle(-240,-60,240,120);
            Assert(CaptureOverlay.Normalize(new D.Point(50,160),new D.Point(-55,-35),bounds)==new D.Rectangle(-55,-35,55,95),"negative desktop coordinates");
            Assert(CaptureOverlay.Normalize(new D.Point(1,5),new D.Point(12,10),bounds).IsEmpty,"completely outside");
            using(var c=new CaptureOverlay(Sample(),bounds))
            {
                Mouse(c,"Down",15,15);Mouse(c,"Up",17,17);
                Assert(c.DialogResult==Win.DialogResult.None&&c.SelectionImage==null,"tiny click ignored");
                Mouse(c,"Down",210,95);Mouse(c,"Move",10,20);
                using(var preview=new D.Bitmap(240,120))
                using(var canvas=D.Graphics.FromImage(preview))
                {
                    Call(c,"OnPaint",new Win.PaintEventArgs(canvas,new D.Rectangle(0,0,240,120)));
                    Assert(preview.GetPixel(5,5).B<240 && preview.GetPixel(187,85).B>245,"dimming mask outside selection only");
                }
                Mouse(c,"Up",10,20);
                Assert(c.DialogResult==Win.DialogResult.None && c.SelectionImage==null,"mouse release waits for confirmation");
                Call(c,"ProcessCmdKey",new Win.Message(),Win.Keys.Enter);
                Assert(c.DialogResult==Win.DialogResult.OK,"reverse drag");
                using(var crop=c.SelectionImage) {
                    Assert(crop.Width==200&&crop.Height==75&&crop.GetPixel(0,0).B==180,"exact color, no overlay");
                }
            }
            using(var c=new CaptureOverlay(Sample(),bounds))
            {
                Mouse(c,"Down",10,20);Mouse(c,"Move",85,48);
                Call(c,"ProcessCmdKey",new Win.Message(),Win.Keys.Escape);
                Assert(c.DialogResult==Win.DialogResult.Cancel&&c.SelectionImage==null,"Esc cancels");
            }
            using(var c=new CaptureOverlay(Sample(),bounds))
            {
                Mouse(c,"Down",40,50,true);
                Assert(c.DialogResult==Win.DialogResult.Cancel&&c.SelectionImage==null,"right click cancels");
            }
            using(var c=new CaptureOverlay(Sample(),bounds))
            {
                Mouse(c,"Down",10,20);Mouse(c,"Move",160,90);Call(c,"OnDeactivate",EventArgs.Empty);
                Assert(c.DialogResult==Win.DialogResult.Cancel&&c.SelectionImage==null,"focus loss cancels");
            }
            using(var c=new CaptureOverlay(Sample(),bounds))
            {
                Mouse(c,"Down",10,20);Mouse(c,"Up",239,119);
                Call(c,"ProcessCmdKey",new Win.Message(),Win.Keys.Enter);
                using(var crop=c.SelectionImage)
                {
                    Assert(crop.Width==230&&crop.Height==100&&crop.GetPixel(229,99).ToArgb()==D.Color.LimeGreen.ToArgb(),"edge alignment");
                    return Pictures.FromScreen(crop);
                }
            }
        }
        static void Pixel(BitmapSource img)
        {
            byte[] p=new byte[4];
            img.CopyPixels(new Int32Rect(0,0,1,1),p,4,0);
            Assert(p[0]==180&&p[1]==90&&p[2]==20,"decoded RGB");
        }
        [DllImport("ole32.dll")]
        static extern void ReleaseStgMedium(ref System.Runtime.InteropServices.ComTypes.STGMEDIUM medium);
        internal static void VerifyNative(DataObject obj,int formatId,System.Runtime.InteropServices.ComTypes.TYMED type)
        {
            var native = (System.Runtime.InteropServices.ComTypes.IDataObject)obj;
            var spec=new System.Runtime.InteropServices.ComTypes.FORMATETC {
                cfFormat=unchecked((short)formatId),dwAspect=System.Runtime.InteropServices.ComTypes.DVASPECT.DVASPECT_CONTENT,
                lindex=-1,ptd=IntPtr.Zero,tymed=type};
            System.Runtime.InteropServices.ComTypes.STGMEDIUM media;
            native.GetData(ref spec,out media);
            try { Assert(media.tymed==type && media.unionmember!=IntPtr.Zero,"native OLE format "+DataFormats.GetDataFormat(formatId).Name); }
            finally { ReleaseStgMedium(ref media); }
        }
        static void Formats(BitmapSource img,string output)
        {
            Pixel(img);
            var data=Pictures.ForClipboard(img);
            Assert(data.ContainsImage()&&data.GetDataPresent("PNG",false),"clipboard bitmap and PNG");
            VerifyNative(data,2,System.Runtime.InteropServices.ComTypes.TYMED.TYMED_GDI);
            VerifyNative(data,DataFormats.GetDataFormat("PNG").Id,System.Runtime.InteropServices.ComTypes.TYMED.TYMED_HGLOBAL);
            var p=(Stream)data.GetData("PNG");p.Position=0;
            var img2=Pictures.Decode(p);
            Assert(img2.PixelWidth==230&&img2.PixelHeight==100,"PNG dimensions");
            Pixel(img2);
            string name=Pictures.Save(img,output);
            using(var f=File.OpenRead(Path.Combine(output,name)))Pixel(Pictures.Decode(f));
            Assert(Pictures.Save(img,output)!=name,"separate PNG saves");
        }
        static void KeyTests(IntPtr hwnd,string dir)
        {
            var ini=Path.Combine(dir,"sample.ini");
            var custom=new[]{"Ctrl + Alt + Shift + F7","Ctrl + Alt + Shift + F8","Ctrl + Alt + Shift + F9","Ctrl + Alt + Shift + F10"};
            File.WriteAllLines(ini,new[]{"[Hotkeys]","Capture="+custom[0],"Preview="+custom[1],"Clipboard="+custom[2],"Last="+custom[3]});
            using(var k=new Hotkeys(hwnd,ini))
            {
                k.Start();
                Assert(k.Active.All(x=>x),"register 4 test shortcuts: "+k.Warning);
                Assert(k.Match(new IntPtr(0x4801))==1,"WM_HOTKEY dispatch ID");
                string err;
                Assert(!k.Apply(new[]{"a","b","c","d"},out err)&&k.Active.All(x=>x),"reject plain letters");
                Assert(!k.Apply(new[]{custom[0],custom[0],custom[1],custom[2]},out err)&&k.Active.All(x=>x),"duplicate rejected");
                var other=new HwndSource(new HwndSourceParameters("conflict"){WindowStyle=0,Width=1,Height=1});
                using(other)
                using(var rival=new Hotkeys(other.Handle,ini)){
                    rival.Start();
                    Assert(!rival.Active.Any(x=>x)&&!String.IsNullOrEmpty(rival.Warning),"registration conflict warning");
                }
                k.Suspend();Assert(k.Active.All(x=>!x),"key editing suspend");
                k.Resume();Assert(k.Active.All(x=>x),"key editing resume");
                Array.Reverse(custom);
                Assert(k.Apply(custom,out err)&&k.Active.All(x=>x),"rebind and save "+err);
            }
            using(var bad=new Hotkeys(hwnd,Path.Combine(dir,"broken.ini")))
            {
                string error;
                Directory.CreateDirectory(Path.Combine(dir,"broken.ini"));
                Assert(!bad.Apply(custom,out error),"cannot save settings to a directory");
            }
            using(var loaded=new Hotkeys(hwnd,ini)){
                Assert(loaded.Keys.SequenceEqual(custom),"read saved bindings");
                loaded.Start();Assert(loaded.Active.All(x=>x),"dispose releases hotkeys");
            }
        }
        internal static void Render(Desktop ui, string file)
        {
            var frame=(FrameworkElement)ui.Window.FindName("Frame");
            ui.Window.UpdateLayout();
            ui.Window.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(delegate{}));
            int w=(int)Math.Ceiling(frame.ActualWidth),h=(int)Math.Ceiling(frame.ActualHeight);
            var target=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
            target.Render(frame);
            using(var f=File.Create(file))Pictures.WritePng(target,f);
        }
        [STAThread]
        static int Main()
        {
            try {
                string dir=Path.Combine(Program.Root,"check-"+Guid.NewGuid().ToString("N").Substring(0,6));
                Directory.CreateDirectory(dir);
                var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
                FormulaChecks.Run(Assert);
                PreviewChecks.Run(Assert);
                HistoryChecks.Run(Assert,dir);
                ReleaseChecks.Run(Assert,dir);
                UsageChecks.Run(Assert,dir);
                ProfileChecks.Run(Assert,dir);
                VisionChecks.Run(Assert);
                var dirty=CaptureOverlay.Dirty(new D.Rectangle(600,400,200,100),new D.Rectangle(600,400,214,104),new D.Rectangle(820,520,100,31),new D.Point(814,504),1,true,new D.Rectangle(0,0,3840,2160));
                Assert(dirty.Contains(600,400)&&dirty.Contains(919,550)&&dirty.Width*dirty.Height<3840*2160/10,"4K partial repaint covers old tooltip and new selection");
                DragCheck();AdjustChecks();
                var test=Crops();
                Formats(test,dir);
                using(var ui=new Desktop())
                {
                    ui.Window.ShowActivated=false;
                    ui.Window.ShowInTaskbar=false;
                    ui.Window.WindowStartupLocation=WindowStartupLocation.Manual;
                    ui.Window.Left=-30000;ui.Window.Top=-30000;
                    ui.Window.Opacity=0;
                    var hwnd=new WindowInteropHelper(ui.Window).EnsureHandle();
                    ui.BenchChecks(Assert);
                    KeyTests(hwnd,dir);
                    var keys=new Hotkeys(hwnd,Path.Combine(dir,"unused.ini"));
                    keys.Start();
                    Console.WriteLine("Shortcuts "+string.Join(", ",keys.Keys)+" "+keys.Warning);
                    if(keys.Active.All(x=>x)) {
                        string saveError;
                        using(var temp=new Hotkeys(hwnd,Path.Combine(dir,"temp.ini"))) {
                            keys.Suspend();
                            Assert(temp.Apply(keys.Keys,out saveError),"fallback shortcuts can be saved "+saveError);
                        }
                        keys.Resume();
                    }
                    ui.Design(keys,0,null);
                    ui.Window.Show();
                    Render(ui,Path.Combine(Program.Root,"home.png"));
                    var sample=new Shot(test,"测试图"){Latex="a^2 + b^2 = c^2",ModelName="内置样例"};
                    ui.AddDemoItems();
                    foreach(int page in new[]{0,1,2,3,4,5,6,7}) {
                        ui.Design(keys,page,sample);
                        Render(ui,Path.Combine(Program.Root,"page"+page+".png"));
                    }
                    ui.Window.Height=900;ui.Design(keys,0,sample);
                    Render(ui,Path.Combine(Program.Root,"workspace.png"));ui.Window.Height=765;
                    ui.SettingsPage(3);Render(ui,Path.Combine(Program.Root,"optimize.png"));
                    ui.SettingsPage(4);Render(ui,Path.Combine(Program.Root,"calibration.png"));
                    ui.CaseChecks(Assert);
                    ui.SettingsPage(1);Render(ui,Path.Combine(Program.Root,"bindings.png"));
                    ui.SettingsPage(2);Render(ui,Path.Combine(Program.Root,"privacy.png"));
                    ui.Design(keys,7,sample);
                    ui.SeedStatsForCheck();
                    Render(ui,Path.Combine(Program.Root,"statistics.png"));
                    ui.ShowDemoResult();
                    Render(ui,Path.Combine(Program.Root,"quadratic.png"));
                    ui.StageChecks(Assert,dir);
                    ui.ControlsCheck(Assert);
                    var editor=ui.EditorForTest();
                    editor.ShowActivated=false;editor.ShowInTaskbar=false;
                    editor.WindowStartupLocation=WindowStartupLocation.Manual;editor.Left=editor.Top=-30000;editor.Opacity=0;
                    editor.Show();editor.UpdateLayout();
                    var surface=(FrameworkElement)editor.Content;
                    var picture=new RenderTargetBitmap((int)surface.ActualWidth,(int)surface.ActualHeight,96,96,PixelFormats.Pbgra32);
                    picture.Render(surface);
                    using(var output=File.Create(Path.Combine(Program.Root,"editor.png"))) Pictures.WritePng(picture,output);
                    editor.Close();
                    ui.WorkflowChecks(Assert);
                    ui.NotificationChecks(Assert);
                    ui.Window.Width=826;ui.Window.Height=580;
                    ui.Design(keys,0,sample);
                    Render(ui,Path.Combine(Program.Root,"compact.png"));
                    ui.LargeResult();Render(ui,Path.Combine(Program.Root,"compactReview.png"));
                    ui.CompactCheck(Assert);
                    ui.Dispose();
                    ui.Window.Close();
                }
                using(var desktop=new Desktop())
                {
                    desktop.Window.Opacity=0;
                    desktop.Window.ShowActivated=false;
                    desktop.Window.ShowInTaskbar=false;
                    desktop.Window.WindowStartupLocation=WindowStartupLocation.Manual;
                    desktop.Window.Left=desktop.Window.Top=-30000;
                    desktop.Start(false);
                    desktop.Window.UpdateLayout();
                    Assert(desktop.Window.IsVisible && desktop.Window.Icon!=null,"native startup with window hook and hidden tray");
                    // Exercise the normal exit path without touching the desktop or clipboard.
                    Call(desktop,"Exit");
                }
                Console.WriteLine(total+" checks passed");
                app.Shutdown();
                return 0;
            } catch(Exception e) {Console.WriteLine(e);return 1;}
        }
    }
}
