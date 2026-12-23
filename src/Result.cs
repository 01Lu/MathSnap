using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Threading;
using System.Windows.Automation;

namespace MathSnap
{
    internal sealed partial class Desktop
    {
        void FormulaView(Shot row)
        {
            if(row==null)return;
            bool busy=busyRow==row;
            var error=row.Error.Length>0&&!busy?Info(row.Error,true):null;
            if(historyIssue.Length>0)Info(historyIssue,true);
            var image=new Image{Source=row.Image,Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly};
            RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);
            var src=PanelBox(image,12,"#F8FAFD");src.Padding=new Thickness(10);
            src.Height=Math.Max(96,Math.Min(144,row.Image.PixelHeight+20));
            var name=Input(row.Title,60);
            AutomationProperties.SetName(name,"识别记录名称");
            name.ToolTip="输入名称，便于按名称搜索。";
            var empty=Text("添加名称，方便搜索",13,"#8998B0");empty.IsHitTestVisible=false;
            empty.Visibility=name.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
            var g=new Grid();g.Children.Add(name);g.Children.Add(empty);
            var cell=PanelBox(g,7);cell.Padding=new Thickness(8,4,8,4);cell.Margin=new Thickness(12,0,12,0);cell.MaxWidth=240;cell.HorizontalAlignment=HorizontalAlignment.Left;cell.Width=184;
            var left=new DockPanel();left.Children.Add(Text("原始截图",16,Ink,true));left.Children.Add(cell);
            name.TextChanged+=delegate{
                empty.Visibility=name.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
                row.Title=name.Text.Trim();QueueEdit(row);
            };
            var title=Pair(left,Row(Btn("复制图片",delegate{Copy(row);}, "\uE8B9","flat"),Space(3),Btn("保存 PNG",delegate{Save(row);}, "\uE74E","flat"),Fav(row)));
            title.Margin=new Thickness(0,0,0,8);body.Children.Add(title);body.Children.Add(src);

            var viewport=new ScrollViewer{HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,
                 VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalContentAlignment=HorizontalAlignment.Center,
                 VerticalContentAlignment=VerticalAlignment.Center,Focusable=false};
            var preview=PanelBox(viewport,12,"#F3F7FF","#DCE7FF");
            preview.Padding=new Thickness(8);
            preview.Height=126;
            var percent=Text(settings.Zoom+"%",13,Grey);percent.Width=46;percent.TextAlignment=TextAlignment.Center;
            var down=Btn("",delegate{},"\uE738","flat","缩小预览");
            var up=Btn("",delegate{},"\uE710","flat","放大预览");
            var bar=Pair(Row(Text("公式预览",16,Ink,true),Space(10),Text("本地排版",12,Grey)),
                Row(down,percent,up,Space(4),Btn("还原",delegate{if(ChangeSetting(p=>p.Zoom=100,false)){Draw();}},null,"link")));
            bar.Margin=new Thickness(0,10,0,5);body.Children.Add(bar);body.Children.Add(preview);

            var again=Btn(row.Latex.Length==0?"开始识别":"重新识别",delegate{
                if(row.Latex.Length>0 && !Ask("重新识别","将把原图发送给当前模型，并用识别结果替换源码。继续吗？"))return;
                Recognize(row,true);
            }, "\uE72C","link","向当前模型发送原始图片");
            again.IsEnabled=pending==null;
            
            var code=Input(row.Latex,16000);
            code.FontFamily=new FontFamily("Consolas, Microsoft YaHei UI");
            code.FontSize=16;code.TextWrapping=TextWrapping.Wrap;code.Height=72;
            code.VerticalAlignment=VerticalAlignment.Stretch;code.VerticalContentAlignment=VerticalAlignment.Top;
            code.AcceptsReturn=true;code.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
            code.IsReadOnly=busy;
            AutomationProperties.SetName(code,"LaTeX 源码");
            var mark=Btn("选中加粗",delegate{
                if(code.SelectionLength==0){Notice("先在源码中选中字母或命令，例如 F 或 \\alpha。");code.Focus();return;}
                var start=code.SelectionStart;
                var selected=code.SelectedText;
                if(start>0 && code.Text[start-1]=='\\'){Notice("请选中完整命令，包含开头的反斜杠。");return;}
                var changed=@"\boldsymbol{"+selected+"}";
                if(code.Text.Length-selected.Length+changed.Length>code.MaxLength)return;
                code.SelectedText=changed;code.Focus();code.Select(start,changed.Length);
            },null,"link","选中要加粗的符号，保留普通上下标在选区外。Ctrl + Z 撤销。");
            mark.IsEnabled=!busy;
            var modelLine=Pair(Row(Text("LaTeX 源码",16,Ink,true),Space(8),mark),Row(ModelPicker(),Space(7),again));
            modelLine.Margin=new Thickness(0,11,0,6);body.Children.Add(modelLine);
            var box=PanelBox(code,10,"#FCFDFF");box.Padding=new Thickness(11,9,11,9);
            code.IsKeyboardFocusWithinChanged+=delegate{box.BorderBrush=Paint(code.IsKeyboardFocusWithin?Blue:Line);};
            body.Children.Add(box);
            if(!busy && row.Alternative.Length>0){
                var alt=Text(row.Alternative,15,Ink);alt.TextWrapping=TextWrapping.Wrap;
                alt.FontFamily=code.FontFamily;
                var button=Btn("交换两版",delegate{
                    string old=row.Latex;row.Latex=row.Alternative;row.Alternative=old;
                    QueueEdit(row);Draw();
                },null,"link");
                var panel=PanelBox(Group(Pair(Text("另一版源码 · 交换后可预览",13,Blue,true),button),alt),10,"#F3F7FF");
                panel.Margin=new Thickness(0,8,0,0);panel.Padding=new Thickness(12,5,12,10);
                body.Children.Add(panel);
            }
            var status=Text("",13,Grey);status.Margin=new Thickness(0,9,0,13);
            status.TextWrapping=TextWrapping.Wrap;
            var copy=Btn(settings.Format==0?"复制到 MathType":"复制 "+Outputs[settings.Format],delegate{CopySelected(row);}, "\uE8C8","primary","Ctrl + Enter 复制默认格式");
            var menu=new ContextMenu();
            foreach(int fmt in new[]{0,1,2,3,4}){
                int id=fmt;
                var option=new MenuItem{Header=new[]{"复制 MathType 公式","复制 LaTeX 原文","复制 Markdown","复制带 $ 的 TeX","复制 MathML（中文 / 粗体）"}[id]};
                option.Click+=delegate{
                    if(id==0||id==3){CopyFormula(row,id==3);return;}
                    try{
                        if(id==4){WriteText(MathPreview.MathML(row.Latex,settings.PairedCases),true);Notice(Copied(0));return;}
                        WriteText(id==1?row.Latex:OutputText(row.Latex,id));Notice(Copied(id));}
                    catch(FormatException ex){Notice(ex.Message,true);}
                    catch{Notice("复制未完成，请检查源码和剪贴板。",true);}
                };
                menu.Items.Add(option);
            }
            var more=Btn("其他格式",delegate{});
            more.Click+=delegate{menu.PlacementTarget=more;menu.Placement=System.Windows.Controls.Primitives.PlacementMode.Top;menu.IsOpen=true;};
            Action refresh=delegate{
                more.IsEnabled=!busy&&!string.IsNullOrWhiteSpace(row.Latex);
                copy.IsEnabled=false;
                percent.Text=settings.Zoom+"%";up.IsEnabled=settings.Zoom<200;down.IsEnabled=settings.Zoom>75;
                status.Foreground=Paint(Grey);status.ToolTip=null;
                if(busy || !more.IsEnabled){
                    viewport.Content=Text(busy?"正在识别…":"在下方输入公式即可预览",14,Grey);
                    status.Text=busy?"正在等待模型响应。":"可手动编辑，也可使用上方的识别按钮。";return;
                }
                try {
                    string t=OutputText(row.Latex,settings.Format);
                    status.Text=settings.Format==0?"复制后在 MathType 编辑窗口按 Ctrl + V 粘贴。":"按 Ctrl + Enter 复制 "+Outputs[settings.Format]+"。";
                    if(settings.Format==0&&MathTransfer.IsMathML(t))
                        status.Text="将以 MathML 复制。若粘贴异常，请在「其他格式」试用带 $ 的 TeX。";
                    status.ToolTip=MathTransfer.IsMathML(t)?"结构化 MathML":t;copy.IsEnabled=true;
                }catch(FormatException ex){status.Text=ex.Message;status.Foreground=Paint("#A95321");}
                try{
                    var formula=MathPreview.Render(row.Latex,26.0*settings.Zoom/100.0);
                    formula.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
                    preview.Height=Math.Max(126,Math.Min(213,formula.DesiredSize.Height+37));
                    viewport.Content=formula;
                }
                catch(FormatException){
                    viewport.Content=Text("当前语法暂时无法排版，请核对下方源码",14,Grey);
                }
                viewport.ScrollToHorizontalOffset(0);viewport.ScrollToVerticalOffset(0);
            };
            Action<int> changeZoom=i=>{if(ChangeSetting(p=>p.Zoom=Math.Max(75,Math.Min(200,p.Zoom+i)),false))refresh();};
            down.Click+=delegate{changeZoom(-25);};up.Click+=delegate{changeZoom(25);};
            var delay=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(170)};
            delay.Tick+=delegate{delay.Stop();refresh();};
            code.Unloaded+=delegate{delay.Stop();};
            code.TextChanged+=delegate{
                if(error!=null)error.Visibility=Visibility.Collapsed;
                row.Latex=code.Text;row.Error="";QueueEdit(row);delay.Stop();delay.Start();
            };
            refresh();body.Children.Add(status);
            var from=Text((row.ModelName.Length>0?row.ModelName:row.Origin)+(row.DurationMs.HasValue&&!busy?"   ·   "+ElapsedText(row):""),12,Grey);
            from.TextTrimming=TextTrimming.CharacterEllipsis;
            var tail=Text(settings.History && !row.SessionOnly && recent.Contains(row)?(historyIssue.Length>0?"请检查保存状态":"编辑自动保存"):"仅本次编辑",12,Grey);
            var footer=Group(from,tail);
            body.Children.Add(Pair(footer,Row(more,Space(10),copy)));
        }
    }
}
