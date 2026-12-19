using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;

namespace MathSnap
{
    internal sealed partial class Desktop
    {
#if TESTS
        UsageStore usage=new UsageStore(null);
        bool statsDemo;
        internal void SeedStatsForCheck()
        {
            usage=new UsageStore(null);
            statsDemo=true;
            string meter=UsageSample.Meter("deepseek-flash","https://api.deepseek.com");
            int[] counts={17,24,12,38,28,33,21};
            for(int i=0;i<counts.Length;i++)
            for(int j=0;j<counts[i];j++)
            {
                usage.Record(new UsageSample{Day=DateTime.Today.AddDays(i-6),Model=meter,
                    Input=580,Output=122,Cached=50,Total=702});
            }
            usage.SetPrice(meter,new UsageRate{Input=2,Cache=1,Output=8});
            Draw();
        }
#else
        readonly UsageStore usage=new UsageStore(System.IO.Path.Combine(Program.Data,"usage.dat"));
#endif
        string statModel="";
        int statPeriod=7;
        bool chartTokens;

        static string TokenNumber(long count) {return count.ToString("N0",CultureInfo.InvariantCulture);}
        static string Money(decimal cost)
        {
            if(cost>0 && cost<0.000001m)return "< ¥0.000001";
            return "¥ "+cost.ToString("#,0.00####",CultureInfo.InvariantCulture);
        }
        static string Amount(List<UsageDay> rows,UsageData data)
        {
            if(rows.Count==0 || rows.Any(x=>!data.Prices.ContainsKey(x.Model) || x.Split!=x.Calls))return "—";
            return Money(rows.Sum(x=>data.Prices[x.Model].Price(x)));
        }
        static string ExpenseHint(List<UsageDay> rows,UsageData data)
        {
            if(rows.Count==0)return "暂无可估算的用量";
            if(rows.Any(x=>!data.Prices.ContainsKey(x.Model)))return "请先设置模型单价";
            if(rows.Any(x=>x.Split!=x.Calls))return "缺少输入或输出数据";
            return "按已设置的单价估算";
        }
        static Border StatTile(string name,string value,string detail,string glyph,string hue,string tint)
        {
            var icon=Icon(glyph,17);icon.Foreground=Paint(hue);
            var mark=PanelBox(icon,9,tint,tint);mark.Width=mark.Height=32;
            var title=Pair(Text(name,14,Grey),mark);
            var number=Text(value,value.Length<11?26:20,Ink,true);
            number.FontFamily=new FontFamily("Segoe UI, Microsoft YaHei UI");
            var scale=new Viewbox{Child=number,StretchDirection=StretchDirection.DownOnly,
                HorizontalAlignment=HorizontalAlignment.Left,Height=36,Margin=new Thickness(0,2,0,4)};
            var note=Text(detail,12,Grey);note.TextTrimming=TextTrimming.CharacterEllipsis;note.ToolTip=detail;
            var card=PanelBox(Group(title,scale,note));
            card.Padding=new Thickness(17,11,16,14);card.Margin=new Thickness(6,0,6,0);
            return card;
        }

        static Button StatOption(string label,bool selected,Action action)
        {
            var b=Btn(label,action,null,selected?"link":"flat");
            b.Padding=new Thickness(12,7,12,7);b.FontSize=13;
            if(selected)b.Background=Paint(Light);
            return b;
        }

        void Stats()
        {
            var data=usage.Snapshot();
            if(!String.IsNullOrEmpty(usage.Warning))Info(usage.Warning,true);
            if(!settings.Usage)Info("已暂停用量统计，仅显示已有记录。可在软件设置中重新开启。",true);
            var ids=data.Days.Select(x=>x.Model).Concat(data.Prices.Keys)
                .Concat(profiles.Items.Select(x=>UsageSample.Meter(x.Model,x.BaseUrl))).Distinct().OrderBy(x=>x).ToList();
            if(!ids.Contains(statModel))statModel="";
            var filter=new ComboBox{Width=166,HorizontalContentAlignment=HorizontalAlignment.Left,
                VerticalContentAlignment=VerticalAlignment.Center,Height=34,Padding=new Thickness(9,5,9,5)};
            AutomationProperties.SetName(filter,"按模型查看");
            filter.Items.Add("全部模型");
            foreach(string id in ids)filter.Items.Add(id);
            filter.SelectedIndex=ids.IndexOf(statModel)+1;
            filter.ToolTip=statModel==""?"全部模型":statModel;
            filter.SelectionChanged+=delegate{
                if(filter.SelectedIndex<0)return;
                statModel=filter.SelectedIndex==0?"":ids[filter.SelectedIndex-1];Draw();
            };
            var periods=Row(StatOption("近 7 天",statPeriod==7,delegate{statPeriod=7;Draw();}),Space(3),
                StatOption("近 30 天",statPeriod==30,delegate{statPeriod=30;Draw();}),Space(3),
                StatOption("本月",statPeriod==0,delegate{statPeriod=0;Draw();}));
#if TESTS
            if(statsDemo)periods.Children.Add(Pill("示例数据"));
#endif
            var bar=Pair(periods,filter);bar.Margin=new Thickness(0,0,0,15);body.Children.Add(bar);
            var today=DateTime.Today;
            int count=statPeriod==0?today.Day:statPeriod;
            DateTime first=today.AddDays(1-count);
            string from=UsageStore.DayKey(first),to=UsageStore.DayKey(today);
            var rows=data.Days.Where(x=>(statModel==""||x.Model==statModel)&&String.CompareOrdinal(x.Day,from)>=0&&String.CompareOrdinal(x.Day,to)<=0).ToList();
            long requests=rows.Sum(x=>x.Calls),reported=rows.Sum(x=>x.Reported),split=rows.Sum(x=>x.Split);
            string total=reported>0?TokenNumber(rows.Sum(x=>x.Total)):"—";
            string tokensHint=requests==0?"暂无用量":reported<requests?"已上报 "+reported+" / "+requests+" 次":
                split<requests?"部分响应未提供明细":"输入 "+TokenNumber(rows.Sum(x=>x.Input))+"  /  输出 "+TokenNumber(rows.Sum(x=>x.Output));
            var cards=new UniformGrid {Rows=1,Columns=3,Margin=new Thickness(-6,0,-6,16)};
            cards.Children.Add(StatTile("请求次数",TokenNumber(requests),"含图片识别测试","\uE722",Blue,Light));
            cards.Children.Add(StatTile("Token 用量",total,tokensHint,"\uE8A9","#7A58D7","#F2EEFF"));
            cards.Children.Add(StatTile("预估费用",Amount(rows,data),ExpenseHint(rows,data),"\uE8C7","#0B947D","#E3F8F2"));
            body.Children.Add(cards);
            var mode=Row(StatOption("请求数",!chartTokens,delegate{chartTokens=false;Draw();}),
                StatOption("Token",chartTokens,delegate{chartTokens=true;Draw();}));
            var heading=Pair(Text("用量趋势",16,Ink,true),mode);
            var graph=Trend(rows,first,count,chartTokens);
            var graphCard=PanelBox(Group(heading,graph));
            graphCard.Padding=new Thickness(18,9,18,15);body.Children.Add(graphCard);

            var clear=Btn("清空统计",ClearUsage,null,"flat");
            clear.IsEnabled=data.Days.Count>0 && pending==null;
            var subtitle=Pair(Text("模型明细",16,Ink,true),clear);subtitle.Margin=new Thickness(0,12,0,7);
            body.Children.Add(subtitle);
            var list=Group();
            foreach(string id in ids.Where(x=>statModel==""||statModel==x).OrderByDescending(x=>rows.Where(r=>r.Model==x).Sum(r=>r.Calls)))
            {
                if(list.Children.Count>0)list.Children.Add(Rule());
                var results=rows.Where(x=>x.Model==id).ToList();
                var title=Text(id,14,Ink,true);title.TextTrimming=TextTrimming.CharacterEllipsis;title.ToolTip=id;
                long calls=results.Sum(x=>x.Calls),used=results.Sum(x=>x.Reported);
                string details=TokenNumber(calls)+" 次请求";
                if(used>0)details+="    "+TokenNumber(results.Sum(x=>x.Total))+" Token";
                if(used<calls)details+="（"+(calls-used)+" 次未上报）";
                if(results.Sum(x=>x.Cached)>0)details+="    缓存命中 "+TokenNumber(results.Sum(x=>x.Cached));
                var line=Text(details,12,Grey);line.Margin=new Thickness(0,5,0,0);line.TextWrapping=TextWrapping.Wrap;
                var edit=Btn(data.Prices.ContainsKey(id)?"编辑单价":"设置单价",delegate{EditCost(id);},null,"link");
                var row=Pair(Group(title,line),Row(Text(Amount(results,data),14,Ink,true),Space(14),edit));
                row.Margin=new Thickness(17,12,10,12);
                list.Children.Add(row);
            }
            body.Children.Add(PanelBox(list));
            var note=Text("按接口和模型汇总，含已上报用量的截断响应。费用按当前单价估算，以服务商账单为准。",12,Grey);
            note.Margin=new Thickness(1,12,0,0);note.TextWrapping=TextWrapping.Wrap;body.Children.Add(note);
        }

        FrameworkElement Trend(List<UsageDay> rows,DateTime first,int days,bool tokens)
        {
            var plot=new Grid {Margin=new Thickness(0,16,0,0),Height=180};
            if(rows.Count==0 || tokens&&!rows.Any(x=>x.Reported>0))
            {
                var icon=Icon("\uE9D2",29);icon.Foreground=Paint("#85A6E7");
                var name=Text(rows.Count==0?"暂无请求记录":"接口未上报 Token 用量",15,Ink,true);
                name.Margin=new Thickness(0,11,0,6);
                var empty=Group(icon,name,Text(rows.Count==0?"切换时间范围或完成一次图片识别后查看":"切换到请求数查看调用趋势",13,Grey));
                foreach(FrameworkElement c in empty.Children)c.HorizontalAlignment=HorizontalAlignment.Center;
                empty.VerticalAlignment=VerticalAlignment.Center;
                plot.Children.Add(empty);return plot;
            }
            var numbers=new List<long?>();
            var partials=new List<bool>();
            for(int i=0;i<days;i++)
            {
                var key=UsageStore.DayKey(first.AddDays(i));
                var bucket=rows.Where(x=>x.Day==key).ToList();
                long calls=bucket.Sum(x=>x.Calls),usageCount=bucket.Sum(x=>x.Reported);
                numbers.Add(!tokens?calls:usageCount==0&&calls>0?(long?)null:bucket.Sum(x=>x.Total));
                partials.Add(tokens&&usageCount<calls&&usageCount>0);
            }
            double peak=Math.Max(4,numbers.Max()??0);
            double basis=Math.Max(1,Math.Pow(10,Math.Floor(Math.Log10(peak/4))));
            double step=Math.Ceiling(peak/4/basis)*basis;
            const double height=136, top=14;
            double axisWidth=Math.Max(32,9*TokenNumber((long)(step*4)).Length+8);
            for(int k=0;k<=4;k++)
            {
                double y=top+height*(1-k/4.0);
                var guide=new System.Windows.Shapes.Line{X1=0,X2=1,Y1=0,Y2=0,Stretch=Stretch.Fill,Stroke=Paint(Line),
                    StrokeThickness=1,Height=1,VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(axisWidth,y,0,0)};
                if(k>0)guide.StrokeDashArray=new DoubleCollection{4,4};
                var tick=Text(TokenNumber((long)(step*k)),11,Grey);
                tick.Width=axisWidth-9;tick.TextAlignment=TextAlignment.Right;tick.VerticalAlignment=VerticalAlignment.Top;
                tick.HorizontalAlignment=HorizontalAlignment.Left;tick.Margin=new Thickness(0,y-8,0,0);
                plot.Children.Add(guide);plot.Children.Add(tick);
            }
            var columns=new UniformGrid{Columns=days,Rows=1,Margin=new Thickness(axisWidth,0,0,0)};
            for(int i=0;i<days;i++)
            {
                bool today=i==days-1;long? n=numbers[i];double h=height*(n??0)/(step*4);
                var d=first.AddDays(i);
                var tip=d.ToString("yyyy-MM-dd")+"    "+(n.HasValue?TokenNumber(n.Value)+(tokens?" Token":" 次请求"):"未上报")+
                    (partials[i]?"（部分上报）":"");
                var col=new Grid{ToolTip=tip,Background=Brushes.Transparent};
                var fill=new LinearGradientBrush(today?Color.FromRgb(49,101,240):Color.FromRgb(113,154,255),
                    today?Color.FromRgb(92,147,255):Color.FromRgb(157,193,255),90);
                var marker=new Border{MaxWidth=42,Height=n>0?Math.Max(h,1):0,Margin=new Thickness(2,top+height-h,2,0),
                    VerticalAlignment=VerticalAlignment.Top,CornerRadius=new CornerRadius(4,4,0,0),Background=fill};
                col.Children.Add(marker);
                if(days<=9||n==null)
                {
                    var value=Text(n.HasValue?TokenNumber(n.Value)+(partials[i]?"*":""):"—",11,today?Blue:Grey);
                    var fit=new Viewbox{Child=value,StretchDirection=StretchDirection.DownOnly,Height=16,
                        VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(0,top+height-h-16,0,0)};
                    col.Children.Add(fit);
                }
                if(days<=9 || i%((int)Math.Ceiling(days/7.0))==0 && i<days-2 || today)
                {
                    var label=Text(today?"今天":d.ToString("M/d",CultureInfo.InvariantCulture),11,today?Blue:Grey,today);
                    label.VerticalAlignment=VerticalAlignment.Bottom;label.HorizontalAlignment=HorizontalAlignment.Center;
                    var wide=new Grid {Margin=new Thickness(-12,0,-12,0),IsHitTestVisible=false};
                    wide.Children.Add(label);col.Children.Add(wide);
                }
                columns.Children.Add(col);
            }
            plot.Children.Add(columns);return plot;
        }


        void ClearUsage()
        {
            if(pending!=null||configOpen)return;
            configOpen=true;
            try
            {
                var confirmed=MessageBox.Show(Window,"清除全部模型、所有日期的用量统计？已设置的单价和公式历史保留。此操作无法撤销。",
                    "清空统计",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No);
                if(confirmed!=MessageBoxResult.Yes)return;
                bool ok=usage.Clear();Draw();
                Notice(ok?"已清空用量统计。":"清除失败，已保留原有统计。",!ok);
            }
            finally {configOpen=false;}
        }

        static bool ParseRate(string value,out decimal rate)
        {
            return decimal.TryParse(value.Trim(),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out rate)
                && rate>=0 && rate<=1000000;
        }

        void EditCost(string id)
        {
            if(configOpen)return;
            configOpen=true;
            try
            {
                UsageRate currentRate;
                usage.Snapshot().Prices.TryGetValue(id,out currentRate);
                var form=new Window{Title="模型单价",Owner=Window,WindowStartupLocation=WindowStartupLocation.CenterOwner,
                    Width=468,Height=Math.Min(530,SystemParameters.WorkArea.Height-20),ShowInTaskbar=false,
                    FontFamily=Window.FontFamily,FontSize=14,Icon=Window.Icon,Background=Brushes.White,
                    MinWidth=415,MinHeight=360,UseLayoutRounding=true};
                form.Resources[typeof(Button)]=Window.FindResource(typeof(Button));
                var model=Text(id,17,Ink,true);model.TextTrimming=TextTrimming.CharacterEllipsis;model.ToolTip=id;
                var guidance=Text("人民币 / 百万 Token。所有日期均按当前价格重算。",13,Grey);
                guidance.Margin=new Thickness(0,8,0,18);
                var input=Input(currentRate==null?"":currentRate.Input.ToString(CultureInfo.InvariantCulture),20);
                var output=Input(currentRate==null?"":currentRate.Output.ToString(CultureInfo.InvariantCulture),20);
                var cache=Input(currentRate==null||!currentRate.Cache.HasValue?"":currentRate.Cache.Value.ToString(CultureInfo.InvariantCulture),20);
                var message=Text("缓存价留空或接口未返回缓存数量时，按普通输入价估算。请按服务商公布的单价填写。",13,Grey);
                message.TextWrapping=TextWrapping.Wrap;message.Margin=new Thickness(0,0,0,14);
                Action<UsageRate> save=price=>{
                    if(!usage.SetPrice(id,price)){message.Text="保存未完成，请检查目录写入权限。";message.Foreground=Paint("#A24519");return;}
                    form.DialogResult=true;
                };
                var reset=Btn("移除单价",delegate{save(null);},null,"flat");reset.IsEnabled=currentRate!=null;
                reset.HorizontalAlignment=HorizontalAlignment.Left;
                var back=Btn("取消",delegate{form.Close();});back.IsCancel=true;
                var submit=Btn("保存单价",delegate{
                    decimal a,b,c=0;
                    bool cached=!String.IsNullOrWhiteSpace(cache.Text);
                    if(!ParseRate(input.Text,out a)||!ParseRate(output.Text,out b)||cached&&!ParseRate(cache.Text,out c))
                    {
                        message.Text="输入价和输出价为必填项。请输入 0 至 1000000 的数字，小数点请用英文句点。";
                        message.Foreground=Paint("#9A481D");return;
                    }
                    save(new UsageRate{Input=a,Output=b,Cache=cached?(decimal?)c:null});
                },null,"primary");
                var fields=Group(model,guidance,Field("输入单价",input),Field("输出单价",output),
                    Field("缓存命中输入单价（可选）",cache),message,Pair(reset,Row(back,Space(8),submit)));
                form.Content=new Border{Padding=new Thickness(22),Child=new ScrollViewer{
                    Content=fields,VerticalScrollBarVisibility=ScrollBarVisibility.Auto}};
                if(form.ShowDialog()==true)Draw();
            }
            finally {configOpen=false;}
        }
    }
}

