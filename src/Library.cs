using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using System.Windows.Input;

namespace MathSnap
{
    internal sealed partial class Desktop
    {
        readonly HistoryStore history=new HistoryStore(Path.Combine(Program.Data,"history"));
        readonly DispatcherTimer editTimer=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(520) };
        Shot dirty;
        string historyIssue="", queryText="";
        int historyPage, historyFilter;
        bool oldestFirst;
        const int PageSize=8;

        void CheckHistory()
        {
            if(!string.IsNullOrEmpty(history.Warning))historyIssue=history.Warning;
        }
        void RestoreHistory()
        {
            if(!settings.History)return;
            historyIssue="";
            var records=history.Load();CheckHistory();
            foreach(var r in records)if(!recent.Any(t=>t.Id==r.Id))recent.Add(r);
            recent.Sort((a,b)=>b.Created.CompareTo(a.Created));
            HistoryStore.Trim(recent);
        }
        void Persist(Shot row)
        {
            if(!settings.History || row==null || row.SessionOnly || !recent.Contains(row))return;
            history.Save(row);
            CheckHistory();
        }
        void QueueEdit(Shot row)
        {
            if(dirty!=null && dirty!=row)FlushEdit();
            if(!settings.History||row.SessionOnly||!recent.Contains(row))return;
            dirty=row;editTimer.Stop();editTimer.Start();
        }
        void FlushEdit()
        {
            editTimer.Stop();
            if(dirty==null)return;
            var item=dirty;dirty=null;Persist(item);
            if(!exiting&&!string.IsNullOrEmpty(history.Warning))Notice(history.Warning,true);
        }
        bool Ask(string title,string msg)
        {
            if(configOpen)return false;
            configOpen=true;
            try { return MessageBox.Show(Window,msg,title,MessageBoxButton.YesNo,MessageBoxImage.Question,
                MessageBoxResult.No)==MessageBoxResult.Yes; }
            finally { configOpen=false; }
        }
        void ClearHistory()
        {
            if(pending!=null){Notice("请先结束识别。",true);return;}
            if(!Ask("清空历史记录","要清空全部历史和收藏吗？这会删除磁盘中本程序已保存的历史，包括切换到临时模式前的记录。手动导出的图片与用量统计不受影响。"))return;
            FlushEdit();history.Clear();historyIssue=history.Warning??"";
            recent.Clear();current=null;historyPage=0;queryText="";Draw();
            Notice(historyIssue.Length>0?historyIssue:"历史和收藏已清空。",historyIssue.Length>0);
        }
        void RemoveShot(Shot shot)
        {
            if(shot==busyRow||!Ask("删除记录","从历史和收藏中删除这条公式及对应的截图？"))return;
            FlushEdit();history.Delete(shot);
            if(!string.IsNullOrEmpty(history.Warning)){Notice(history.Warning,true);return;}
            recent.Remove(shot);Draw();
        }
        void OpenSample()
        {
            // An offline example never counts as an API request or a captured image.
            var example=new Shot(TestImage(),"本地示例"){Title="圆的方程",Latex="x^{2}+y^{2}=25"};
            Preview(example);
        }
        Button Fav(Shot row)
        {
            bool added=recent.Contains(row);
            var b=Btn("",delegate{
                row.Favorite=!row.Favorite;
                if(!recent.Contains(row))Remember(row);else Persist(row);
                Draw();if(historyIssue.Length>0)Notice(historyIssue,true);
            },row.Favorite?"\uE735":"\uE734","flat",row.Favorite?"取消收藏":added?"收藏":"添加到收藏和历史");
            if(row.Favorite)b.Foreground=Paint("#E7A322");
            return b;
        }
        Button OutputMenu()
        {
            var menu=new ContextMenu();
            for(int j=0;j<Outputs.Length;j++){
                int n=j;
                var m=new MenuItem{Header=Outputs[j],IsChecked=n==settings.Format};
                m.Click+=delegate{ChangeSetting(p=>p.Format=n);};
                menu.Items.Add(m);
            }
            var button=Btn("",delegate{},null,"link","更改默认复制格式");
            button.Content=Row(Text(Outputs[settings.Format],13,Blue,true),Space(7),Icon("\uE70D",11));button.Background=Paint(Light);
            button.Click+=delegate{menu.PlacementTarget=button;menu.Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom;menu.IsOpen=true;};
            return button;
        }
        List<Shot> Filtered()
        {
            var items=recent.Where(x=>page!=2||x.Favorite);
            var q=queryText.Trim();
            if(q.Length>0)items=items.Where(x=>(x.Title+"\n"+x.Latex+"\n"+x.ModelName+"\n"+x.Origin+"\n"+x.Created.ToString("yyyy-MM-dd")).IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0);
            if(historyFilter==1)items=items.Where(x=>x.Created.Date==DateTime.Today);
            if(historyFilter==2)items=items.Where(x=>x.Created.Date>=DateTime.Today.AddDays(-6));
            if(historyFilter==3)items=items.Where(x=>x.Error.Length>0);
            if(historyFilter==4)items=items.Where(x=>x.Latex.Length==0&&x.Error.Length==0);
            return (oldestFirst?items.Reverse():items).ToList();
        }
        void Gallery(bool compact)
        {
            if(compact){body.Children.Add(HistoryRows(recent.Take(3).ToList(),true));return;}
            if(historyIssue.Length>0)Info(historyIssue,true);
            var results=new ContentControl{HorizontalContentAlignment=HorizontalAlignment.Stretch};
            Action refresh=delegate{results.Content=HistoryRows(Filtered(),false);};
            var search=Input(queryText,180);
            search.ToolTip="按名称、公式、模型或日期查找";
            search.MinWidth=42;
            var watermark=Text("搜索名称、LaTeX、模型或日期",13,"#8998B0");
            watermark.IsHitTestVisible=false;
            watermark.Visibility=queryText.Length>0?Visibility.Collapsed:Visibility.Visible;
            var wrap=new Grid();wrap.Children.Add(search);wrap.Children.Add(watermark);
            var magnify=Icon("\uE721",15);magnify.Margin=new Thickness(0,0,9,0);magnify.Foreground=Paint(Grey);
            var dock=new DockPanel();dock.Children.Add(magnify);
            var clear=Btn("",delegate{search.Clear();search.Focus();},"\uE894","flat","清空搜索");
            clear.Padding=new Thickness(4);clear.Content=Icon("\uE894",13);
            DockPanel.SetDock(clear,Dock.Right);dock.Children.Add(clear);dock.Children.Add(wrap);
            var box=PanelBox(dock,8);box.Padding=new Thickness(10,5,6,5);box.Margin=new Thickness(0,0,10,0);
            search.IsKeyboardFocusWithinChanged+=delegate{box.BorderBrush=Paint(search.IsKeyboardFocusWithin?Blue:Line);};
            search.TextChanged+=delegate{
                queryText=search.Text;historyPage=0;
                watermark.Visibility=queryText.Length>0?Visibility.Collapsed:Visibility.Visible;
                refresh();
            };
            var filter=Choice("范围",new[]{"全部记录","今天","最近 7 天","需要校对","仅图片"},historyFilter,
                i=>{historyFilter=i;historyPage=0;refresh();},110);
            var sort=Choice("排序",new[]{"最新优先","最早优先"},oldestFirst?1:0,
                i=>{oldestFirst=i==1;historyPage=0;refresh();},112);
            var bar=Pair(box,Row(filter,Space(9),sort));bar.Margin=new Thickness(0,0,0,11);
            body.Children.Add(bar);body.Children.Add(results);refresh();
        }
        static Border HomeSymbol(string tex)
        {
            var label=tex.Contains("matrix}")||tex.Contains(@"\begin{array}")?"[∷]":
                tex.Contains(@"\int")||tex.Contains(@"\iint")?"∫":tex.Contains(@"\sum")?"∑":
                tex.Contains(@"\sqrt")?"√x":tex.Contains(@"\begin{cases}")?"{…":tex.Contains(@"\frac")?"a⁄b":"ƒx";
            var mark=Text(label,label=="∫"?30:22,"#225AF4",true);
            mark.FontFamily=new FontFamily("Cambria Math, Segoe UI");mark.TextAlignment=TextAlignment.Center;
            var tile=PanelBox(mark,11,"#EBF2FF","#DFEAFF");tile.Width=tile.Height=49;
            tile.Margin=new Thickness(0,0,15,0);return tile;
        }
        static Border HomeDivider()
        {
            return new Border{Height=22,Width=1,Background=Paint("#D5E2F8"),Margin=new Thickness(6,0,10,0)};
        }
        FrameworkElement HistoryRows(List<Shot> items,bool compact)
        {
            var entries=Group();
            int pages=Math.Max(1,(items.Count+PageSize-1)/PageSize);
            if(!compact){
                historyPage=Math.Min(historyPage,pages-1);
                var how=Text("共 "+items.Count+" 条     ·     "+(settings.History?"本机加密保存":"仅本次运行保留新记录"),12,Grey);
                var meta=Pair(how,page==1?(FrameworkElement)Btn("清空全部记录",ClearHistory,null,"flat"):Space(1));
                meta.Margin=new Thickness(1,0,0,9);entries.Children.Add(meta);
            }
            if(items.Count==0){
                bool searching=!compact&&(queryText.Trim().Length>0||historyFilter!=0);
                bool favorite=page==2;
                var symbol=Icon(searching?"\uE721":favorite?"\uE734":"\uEB9F",28);symbol.Foreground=Paint("#7094DA");
                var title=Text(searching?"没有匹配的记录":favorite?"还没有收藏":"还没有识别记录",16,"#435B80",true);
                title.Margin=new Thickness(0,12,0,7);
                var line=Text(searching?"试试其他关键词或筛选条件。":favorite?"点击截图旁边的星标即可收藏。":"完成识别后，点击这里的记录即可校对、编辑或再次复制。",13,Grey);
                var inner=Group(symbol,title,line);
                foreach(FrameworkElement child in inner.Children)child.HorizontalAlignment=HorizontalAlignment.Center;
                inner.Margin=new Thickness(12,38,12,38);
                entries.Children.Add(PanelBox(inner,14,"#FBFCFF"));return entries;
            }
            var stack=Group();
            foreach(var row in items.Skip(compact?0:historyPage*PageSize).Take(PageSize)){
                if(!compact && stack.Children.Count>0)stack.Children.Add(Rule());
                var when=row.Created.Date==DateTime.Today?"今天 "+row.Created.ToString("HH:mm"):row.Created.ToString("MM-dd HH:mm");
                var name=(row.Title.Length>0?row.Title+"   ·   ":"")+when+"   ·   "+(row.ModelName.Length>0?row.ModelName:row.Origin);
                if(row.SessionOnly)name+="   ·   仅本次";
                var meta=Text(name,12,Grey);
                meta.TextTrimming=TextTrimming.CharacterEllipsis;
                meta.Margin=new Thickness(0,5,0,0);
                var state=Text(row==busyRow?"识别中…":row.Error.Length>0?"需要校对":row.Latex.Length>0?row.Latex:row.Dimensions,14,row.Error.Length>0?"#A36321":Ink);
                state.TextTrimming=TextTrimming.CharacterEllipsis;state.MaxHeight=24;
                FrameworkElement display=state;
                if(row.IsRecognized&&row!=busyRow&&row.Latex.Length<=450)
                {
                    try {
                        var formula=compact?MathPreview.Render(row.Latex,22):MathPreview.Thumbnail(row);
                        formula.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
                        if(formula.DesiredSize.Width<(compact?610:460) && formula.DesiredSize.Height<120){
                            display=new Viewbox{Child=formula,Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,
                                HorizontalAlignment=HorizontalAlignment.Left,MaxHeight=50};
                        }
                    } catch(FormatException) {}
                }
                var summary=Group(display,meta);
                var holder=new DockPanel();
                if(display==state){
                    var thumb=new Image{Source=row.Image,Stretch=Stretch.Uniform,Width=92,Height=46};
                    RenderOptions.SetBitmapScalingMode(thumb,BitmapScalingMode.HighQuality);
                    var border=PanelBox(thumb,6,"#FAFBFF","#EEF2F8");border.Padding=new Thickness(4);
                    border.Margin=new Thickness(0,0,14,0);holder.Children.Add(border);
                }
                if(compact && display!=state){
                    holder.Children.Add(HomeSymbol(row.Latex));
                    var rule=HomeDivider();rule.Margin=new Thickness(0,0,16,0);rule.Height=31;holder.Children.Add(rule);
                }
                holder.Children.Add(summary);
                var open=Btn("",delegate{Preview(row);},null,"flat","校对 · "+name);
                open.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                open.Content=holder;open.MinHeight=71;
                var commands=Row(Fav(row),Space(4),Btn("",delegate{Save(row);}, "\uE74E","flat","保存 PNG"),Space(5),RowCommand(row));
                if(compact){
                    var action=(Button)commands.Children[4];
                    action.Background=Paint("#E7EFFF");action.Padding=new Thickness(12,8,12,8);
                    commands.Children.RemoveAt(3);commands.Children.Insert(3,HomeDivider());
                    commands.Children.RemoveAt(1);commands.Children.Insert(1,HomeDivider());
                    open.Padding=new Thickness(3,2,7,2);
                    var content=Pair(open,commands);content.Margin=new Thickness(14,6,15,6);
                    var card=PanelBox(content,14,"#FFFFFF","#D4E2FC");
                    card.Margin=new Thickness(0,0,0,9);stack.Children.Add(card);
                    continue;
                }
                if(!compact && busyRow!=row)commands.Children.Add(Btn("",delegate{RemoveShot(row);}, "\uE74D","flat","删除记录"));
                var r=Pair(open,commands);r.Margin=new Thickness(12,5,13,5);stack.Children.Add(r);
            }
            if(compact)entries.Children.Add(stack);else entries.Children.Add(PanelBox(stack));
            if(!compact&&pages>1){
                var prev=Btn("上一页",delegate{historyPage--;Draw();Find<ScrollViewer>("Scroll").ScrollToTop();});
                var next=Btn("下一页",delegate{historyPage++;Draw();Find<ScrollViewer>("Scroll").ScrollToTop();});
                prev.IsEnabled=historyPage>0;next.IsEnabled=historyPage<pages-1;
                var line=Row(prev,Space(14),Text((historyPage+1)+" / "+pages,13,Grey),Space(14),next);
                line.HorizontalAlignment=HorizontalAlignment.Center;line.Margin=new Thickness(0,14,0,4);entries.Children.Add(line);
            }
            return entries;
        }
    }
}
