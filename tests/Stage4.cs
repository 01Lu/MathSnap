using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Automation;

namespace MathSnap
{
    internal sealed partial class Desktop
    {
        internal void AddDemoItems()
        {
            Action<string,string,int,bool> add=(title,latex,minutes,star)=>{
                var paper=new Border{Padding=new Thickness(18,9,18,9),Child=MathPreview.Render(latex,27),Background=Brushes.White};
                paper.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
                paper.Arrange(new Rect(paper.DesiredSize));paper.UpdateLayout();
                var image=new RenderTargetBitmap((int)Math.Ceiling(paper.ActualWidth),(int)Math.Ceiling(paper.ActualHeight),96,96,PixelFormats.Pbgra32);
                image.Render(paper);image.Freeze();
                recent.Add(new Shot(image,"本地示例",Guid.NewGuid().ToString("N"),DateTime.Now.AddMinutes(-minutes)){
                    Title=title,Latex=latex,ModelName="本地示例",Favorite=star});
            };
            add("一元二次方程求根公式",@"x=\frac{-b\pm\sqrt{b^2-4ac}}{2a}",0,true);
            add("高斯积分",@"\int_{-\infty}^{+\infty}e^{-x^2}\,\mathrm{d}x=\sqrt{\pi}",23,false);
            add("二阶矩阵",@"\mathbf{A}=\begin{bmatrix}a&b\\c&d\end{bmatrix}",78,true);
            add("等差数列求和",@"\sum_{k=1}^n k=\frac{n(n+1)}{2}",1570,false);
            add("波动方程",@"\frac{\partial^2 u}{\partial t^2}=c^2\left(\frac{\partial^2 u}{\partial x^2}+\frac{\partial^2 u}{\partial y^2}+\frac{\partial^2 u}{\partial z^2}\right)",15000,false);
        }

        internal void ShowDemoResult()
        {
            current=recent.First(x=>x.Title.Contains("求根公式"));page=5;returnPage=1;Draw();
        }

        internal void SettingsPage(int tab)
        {
            settingsTab=tab;page=3;Draw();
        }

        static TextBox GetField(DependencyObject o,string name)
        {
            return ControlNamed<TextBox>(o,name);
        }

        internal void LargeResult()
        {
            current=recent.First(x=>x.Title=="波动方程");
            settings.Zoom=200;page=5;Draw();
        }

        internal void CompactCheck(Action<bool,string> check)
        {
            var preview=body.Children.OfType<Border>().Select(b=>b.Child).OfType<ScrollViewer>().Single();
            var original=(FrameworkElement)preview.Content;
            check(original.ActualWidth>preview.ViewportWidth && preview.ScrollableWidth>0,"long formula scrolls at 200% in the smallest window");
            preview.ScrollToRightEnd();
            Window.UpdateLayout();
            check(preview.HorizontalOffset>0,"end of formula reachable");
            settings.Zoom=100;
        }

        static T ControlNamed<T>(DependencyObject o,string name) where T:FrameworkElement
        {
            if(o is T && AutomationProperties.GetName(o).StartsWith(name,StringComparison.Ordinal))return (T)o;
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(o);i++)
            {
                var result=ControlNamed<T>(VisualTreeHelper.GetChild(o,i),name);
                if(result!=null)return result;
            }
            return null;
        }

        internal void CaseChecks(Action<bool,string> check)
        {
            var previous=settings;
            settings=new Preferences{History=false,Usage=false};
            benchIndex=50;SettingsPage(4);Window.UpdateLayout();
            Tests.Render(this,Path.Combine(Program.Root,"cases-calibration.png"));
            ControlNamed<Button>(body,"复制测试公式").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            check(TestBuffer.GetText().Contains("<mfenced"),"copy sample 51 through UI, layout A");
            var picker=ControlNamed<ComboBox>(body,"分段括号");
            picker.SelectedIndex=1;Window.UpdateLayout();
            string issue;
            var stored=Preferences.Load(preferencesPath,out issue);
            check(issue=="" && stored.PairedCases && !stored.History && !stored.Usage,"saved alternate keeps privacy settings");
            ControlNamed<Button>(body,"复制测试公式").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            check(TestBuffer.GetText().Contains("minsize=\"4em\"") && TestBuffer.GetText()==stored.Wrap(Bench.All[50].Tex),"copy sample 51 through UI, layout B");
            benchIndex=51;SettingsPage(4);Window.UpdateLayout();
            ControlNamed<Button>(body,"复制测试公式").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            check(ControlNamed<ComboBox>(body,"分段括号")==null && TestBuffer.GetText()=="$E_{p}(k)$","sample 52 unchanged after alternate saved");
            benchIndex=0;settings=previous;settings.Save(preferencesPath);
        }
        internal void ControlsCheck(Action<bool,string> check)
        {
            settings=new Preferences();
            Go(3);Window.UpdateLayout();
            var output=ControlNamed<ComboBox>(body,"输出格式");
            var toggle=output.Template.FindName("PART_Popup",output);
            check(toggle!=null && output.SelectedIndex==0,"output dropdown template and selection");
            output.SelectedIndex=2;Window.UpdateLayout();
            var zoom=ControlNamed<ComboBox>(body,"预览大小");
            zoom.SelectedIndex=5;Window.UpdateLayout();
            ControlNamed<Button>(body,"自动复制，").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            string issue;
            var stored=Preferences.Load(preferencesPath,out issue);
            check(issue=="" && !stored.AutoCopy && stored.Zoom==200 && stored.Format==2,"UI changes saved for output, scale and copy toggle");
            int count=recent.Count;
            long originalCalls=usage.Snapshot().Days.Sum(x=>x.Calls);
            OpenSample();Window.UpdateLayout();
            check(current.Origin=="本地示例" && recent.Count==count && usage.Snapshot().Days.Sum(x=>x.Calls)==originalCalls,"offline sample opens without adding history");
            var text=GetField(Window,"LaTeX 源码");
            text.Text="F_{q}";text.Select(0,1);
            ControlNamed<Button>(body,"选中要加粗").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            check(current.Latex==@"\boldsymbol{F}_{q}" && usage.Snapshot().Days.Sum(x=>x.Calls)==originalCalls,"apply bold to selection only without sending");
            text.Text=@"\sqrt{a^2+b^2}";CopySelected(current);
            check(TestBuffer.GetText()==@"$\sqrt{a^2+b^2}$","manual copy uses new format and edited source");
            ControlNamed<Button>(body,"添加到收藏").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Window.UpdateLayout();
            GetField(Window,"识别记录名称").Text="距离";
            GetField(Window,"LaTeX 源码").Text=@"c=\sqrt{a^2+b^2}";
            Go(2);
            var reloaded=history.Load();
            check(reloaded.Count==1 && reloaded[0].Favorite && reloaded[0].Title=="距离" && reloaded[0].Latex==@"c=\sqrt{a^2+b^2}","navigation flushes edits and favorite to encrypted history");
            history.Clear();recent.RemoveAll(s=>s.Title=="距离");
            settings=new Preferences{History=false};Go(0);
        }

        internal void StageChecks(Action<bool,string> check,string dir)
        {
            string issue,path=Path.Combine(dir,"settings-check.json");
            if(File.Exists(path))File.Delete(path);
            var p=Preferences.Load(path,out issue);
            check(issue=="" && p.Format==0 && p.AutoCopy && p.Zoom==100 && p.History && p.Usage,"default preferences");
            p.Zoom=175;p.Format=2;p.AutoCopy=false;p.History=false;p.Tray=false;p.Review=true;p.Save(path);
            p.KeepNumber=true;p.Save(path);
            p=Preferences.Load(path,out issue);
            check(issue=="" && !p.Tray && p.Zoom==175 && p.Format==2 && p.Review && !p.History && !p.AutoCopy && p.KeepNumber,"saved preferences survive atomic replacement");
            File.WriteAllText(path,"{\"Zoom\":-1}");
            p=Preferences.Load(path,out issue);
            check(issue.Length>0 && !p.History && !p.Usage,"invalid preferences suspend data collection");
            File.Delete(path);
            check(OutputText(@"\dfrac{1}{2}",0)==@"\frac{1}{2}" && OutputText(@"\dfrac{1}{2}",1)==@"\dfrac{1}{2}" && OutputText("x+1",2)=="$x+1$","three output formats");
            check(PreserveTag(@"x=2\tag{1.1}")==@"x=2\quad (1.1)","formula numbering");
            settings.History=false;
            var latex=GetField(Window,"LaTeX 源码");var title=GetField(Window,"识别记录名称");
            check(latex!=null && title!=null,"review editor visible");
            latex.Text=@"\frac{1}{b}";title.Text="临时公式";
            check(current.Latex==latex.Text && current.Title==title.Text && dirty==null,"private live editing without disk writes");
            var view=body.Children.OfType<Border>().Select(b=>b.Child).OfType<ScrollViewer>().Single();
            var initial=view.Content;
            Action settle=()=>{
                var frame=new System.Windows.Threading.DispatcherFrame();
                var timer=new System.Windows.Threading.DispatcherTimer {Interval=TimeSpan.FromMilliseconds(240)};
                timer.Tick+=delegate{timer.Stop();frame.Continue=false;};
                timer.Start();System.Windows.Threading.Dispatcher.PushFrame(frame);
            };
            settle();
            check(!(view.Content is TextBlock) && view.Content!=initial,"debounced preview shows the edited formula");
            latex.Text=@"\sqrt{";settle();
            check(view.Content is TextBlock && current.Latex==latex.Text,"incomplete formula retains source and hides stale rendering");
            latex.Text=@"\frac{1}{b}";settle();
            check(!(view.Content is TextBlock),"repaired formula restores preview");
            page=1;queryText="临时";
            check(Filtered().Single()==current,"history title search");
            queryText=@"\INT";
            check(Filtered().Single().Title=="高斯积分","LaTeX search");
            queryText="";page=2;
            check(Filtered().Count==2,"favorites view");
            page=1;historyFilter=2;
            check(!Filtered().Any(r=>r.Title=="波动方程") && Filtered().Contains(current),"week filter");
            historyFilter=0;oldestFirst=true;
            check(Filtered().Last()==current,"reverse sort");
            oldestFirst=false;
            var hidden=new Shot(current.Image,"private");
            Remember(hidden);
            settings.History=true;
            QueueEdit(hidden);
            check(hidden.SessionOnly && dirty==null,"temporary records stay private when history is re-enabled");
            recent.Remove(hidden);settings.History=false;
        }
    }
}
