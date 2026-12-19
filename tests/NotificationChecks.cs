using System;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MathSnap
{
    internal sealed partial class Desktop
    {
        static void RenderNotice(Border card,string name)
        {
            card.Measure(new Size(342,double.PositiveInfinity));
            card.Arrange(new Rect(card.DesiredSize));card.UpdateLayout();
            var target=new RenderTargetBitmap(342,(int)Math.Ceiling(card.ActualHeight),96,96,PixelFormats.Pbgra32);
            target.Render(card);
            using(var f=File.Create(Path.Combine(Program.Root,name+".png")))Pictures.WritePng(target,f);
        }
        internal void NotificationChecks(Action<bool,string> check)
        {
            var saved=settings;
            settings=new Preferences{History=false};
            check(NoticeDelay(false).TotalSeconds==5 && NoticeDelay(true).TotalSeconds==8,"default and error notification duration");
            Go(3);Window.UpdateLayout();
            ControlNamed<ComboBox>(body,"提示停留时间").SelectedIndex=3;
            string issue;
            check(Preferences.Load(preferencesPath,out issue).NoticeSeconds==12 && NoticeDelay(true).TotalSeconds==12,"notification duration persisted");
            var example=new Shot(TestImage(),"模拟"){Latex="x=123",DurationMs=1630};
            recent.Add(example);
            var buffer=TestBuffer;
            var success=NotificationCard(Copied(0),false,example,false);
            RenderNotice(success,"notice-success");
            check(!ControlNamed<Button>(success,"查看公式").Focusable,"notification button does not accept keyboard focus");
            ControlNamed<Button>(success,"查看公式").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            check(page==5 && current==example && recent[0]!=example,"open exact formula even when it is not the most recent");
            Go(0);
            var error=NotificationCard("存在无法辨认的符号，请校对公式后再复制。",true,example,false);
            RenderNotice(error,"notice-error");
            ControlNamed<Button>(error,"打开校对").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            check(page==5 && current==example && buffer==TestBuffer && pending==null,"review without clipboard changes or requests");
            Go(0);
            using(var first=new CancellationTokenSource())
            using(var second=new CancellationTokenSource())
            {
                busyRow=example;pending=first;
                var progress=NotificationCard("正在识别 · DeepSeek Flash",false,example,true);
                RenderNotice(progress,"notice-progress");
                var cancel=ControlNamed<Button>(progress,"取消识别");
                cancel.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                check(first.IsCancellationRequested,"notice cancels its own task");
                pending=second;
                cancel.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                check(!second.IsCancellationRequested,"stale notice cannot cancel new task");
                busyRow=null;pending=null;
            }
            recent.Remove(example);settings=saved;Go(0);
        }
    }
}
