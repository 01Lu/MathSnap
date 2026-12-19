using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MathSnap
{
    internal sealed partial class Desktop
    {
        static string ElapsedText(Shot row)
        {
            if(!row.DurationMs.HasValue)return "";
            long ms=row.DurationMs.Value;
            return ms<1000?ms+" 毫秒":(ms/1000.0).ToString("0.00")+" 秒";
        }
        TimeSpan NoticeDelay(bool error)
        {
            return TimeSpan.FromSeconds(Math.Max(error?8:0,settings.NoticeSeconds));
        }
        Button NoticeButton(string label,Action action,bool primary=false)
        {
            var button=Btn(label,action,null,primary?"primary":"flat");
            button.Style=(Style)Window.FindResource(typeof(Button));
            button.Focusable=false;
            if(!primary)button.Foreground=Paint("#D7E6FF");
            button.Padding=new Thickness(11,6,11,6);
            return button;
        }
        Border NotificationCard(string text,bool error,Shot target,bool working)
        {
            var task=pending;
            var heading=Text(working?"正在识别":error?"请检查":target==null?"公式快截":"识别完成",14,
                error?"#FFD197":working?"#B7D2FF":"#90E9D3",true);
            var close=NoticeButton("关闭",ClearNotice);
            var top=Pair(Row(Text("MathSnap",15,"#FFFFFF",true),Space(12),heading),close);
            if(working && text.StartsWith("正在识别 · "))text=text.Substring("正在识别 · ".Length);
            if(target!=null && text==Copied(0))text="已复制，在 MathType 中按 Ctrl + V 粘贴";
            var note=Text(text,14,"#F1F6FF");
            note.TextWrapping=TextWrapping.Wrap;note.LineHeight=22;
            note.Margin=new Thickness(0,6,0,5);
            var content=Group(top,note);
            if(target!=null)
            {
                var info=Text(working?"识别结束后自动更新":"耗时  "+ElapsedText(target),12,"#B8CAEB");
                Button action;
                if(working)
                {
                    action=NoticeButton("取消识别",delegate{
                        if(task!=null && task==pending && busyRow==target)CancelRecognition();
                    });
                }
                else
                {
                    action=NoticeButton(error?"打开校对":"查看公式",delegate{
                        if(configOpen||inCapture||exiting)return;
                        if(!recent.Contains(target)){
                            ClearNotice();BringToFront();Go(1);Notice("这条记录已移除。",true);return;
                        }
                        Preview(target);
                    },true);
                }
                var foot=Pair(info,action);foot.Margin=new Thickness(0,7,0,1);
                content.Children.Add(foot);
            }
            var card=PanelBox(content,14,"#FC192B4A","#3A5279");
            card.Padding=new Thickness(16,9,12,12);card.Width=342;
            card.MouseEnter+=delegate{if(floatNote!=null && floatNote.Child==card)toastTimer.Stop();};
            card.MouseLeave+=delegate{
                if(!working && floatNote!=null && floatNote.Child==card && floatNote.IsOpen)toastTimer.Start();
            };
            return card;
        }
    }
}
