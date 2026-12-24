using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Automation;

namespace MathSnap
{
    internal sealed partial class Desktop
    {
        const string Ink="#182540", Grey="#657793", Blue="#3369EF", Light="#EBF2FF", Line="#E1E8F3";
        static readonly string[] Headings={"公式识别","历史记录","我的收藏","软件设置","使用帮助","公式校对","模型管理","用量统计"};
        static readonly string[] Glyphs={"\uE722","\uE81C","\uE734","\uE713","\uE897","\uE8B9","\uE8A9","\uE9D2"};
        static Brush Paint(string hex)
        {
            var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            b.Freeze();return b;
        }
        static TextBlock Text(string t,double size=14,string color=null,bool bold=false)
        {
            var x=new TextBlock {Text=t,FontSize=size,VerticalAlignment=VerticalAlignment.Center,
                FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal};
            if(color!=null)x.Foreground=Paint(color);
            return x;
        }
        static TextBlock Icon(string code,double size=17)
        {
            var x=Text(code,size);
            x.FontFamily=new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
            x.TextAlignment=TextAlignment.Center;
            return x;
        }
        static StackPanel Group(params UIElement[] children)
        {
            var p=new StackPanel();
            foreach(var c in children)if(c!=null)p.Children.Add(c);
            return p;
        }
        static StackPanel Row(params UIElement[] children)
        {
            var p=Group(children);
            p.Orientation=Orientation.Horizontal;
            p.VerticalAlignment=VerticalAlignment.Center;
            return p;
        }
        static Border Space(double width) {return new Border{Width=width};}
        static Grid Pair(FrameworkElement left,FrameworkElement right)
        {
            var g=new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition {Width=GridLength.Auto});
            g.Children.Add(left);
            Grid.SetColumn(right,1);
            g.Children.Add(right);
            left.VerticalAlignment=right.VerticalAlignment=VerticalAlignment.Center;
            return g;
        }
        static Border PanelBox(UIElement child,int radius=14,string bg="#FFFFFF",string edge=Line)
        {
            return new Border{CornerRadius=new CornerRadius(radius),Background=Paint(bg),BorderBrush=Paint(edge),
                BorderThickness=new Thickness(1),Child=child};
        }
        static Button Btn(string text,Action command,string glyph=null,string style="",string tooltip=null)
        {
            var b=new Button{VerticalAlignment=VerticalAlignment.Center,HorizontalContentAlignment=HorizontalAlignment.Center};
            var title=Text(text,14,null,style=="primary");
            b.Content=glyph==null?(UIElement)title:Row(Icon(glyph,17),Space(text==""?0:9),title);
            if(style=="primary"){b.Tag="primary";b.Background=b.BorderBrush=Paint(Blue);b.Foreground=Brushes.White;}
            if(style=="link"||style=="flat")
            {
                b.Background=b.BorderBrush=Brushes.Transparent;
                b.Foreground=Paint(style=="link"?Blue:Grey);
                b.Padding=new Thickness(7,7,7,7);
            }
            if(tooltip!=null)b.ToolTip=tooltip;
            AutomationProperties.SetName(b,tooltip??text);
            b.Click+=delegate{command();};
            return b;
        }
        static Button WinButton(string glyph,string tip,Action command)
        {
            var b=Btn("",command,glyph,"flat",tip);
            b.Content=Icon(glyph,12);
            b.Width=42;
            return b;
        }
        Button Nav(int n)
        {
            var b=Btn(Headings[n],delegate{Go(n);},Glyphs[n],"flat");
            bool selected=n==(page==5?returnPage:page);
            b.Style=(Style)Find<StackPanel>("Nav").FindResource("SideItem");
            b.Height=40;b.Margin=new Thickness(0,0,0,2);
            b.Padding=new Thickness(14,0,4,0);
            b.Foreground=Paint(selected?"#FFFFFF":"#263D61");
            var icon=Icon(n==4?"\uE9CE":n==7?"\uE9D2":Glyphs[n],18);
            icon.Width=21;
            UIElement symbol=icon;
            if(n==7){
                var bars=Row();bars.Width=21;bars.Height=17;
                foreach(int height in new[]{8,15,11}){
                    bars.Children.Add(new Border{Width=4,Height=height,Margin=new Thickness(2,0,0,1),
                        VerticalAlignment=VerticalAlignment.Bottom,BorderBrush=b.Foreground,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(1)});
                }
                symbol=bars;
            }
            b.Content=Row(symbol,Space(14),Text(Headings[n],15,null,selected));
            if(selected)b.Tag="selected";
            return b;
        }
        static Border Rule() {return new Border{Height=1,Background=Paint(Line)};}
        static Border Pill(string text)
        {
            var b=PanelBox(Text(text,12,Blue),6,Light,Light);
            b.Padding=new Thickness(9,3,9,3);b.VerticalAlignment=VerticalAlignment.Center;
            return b;
        }
        void Draw()
        {
            FlushEdit();
            var nav=Find<StackPanel>("Nav");
            var bottom=Find<StackPanel>("Bottom");
            var header=Find<Grid>("Header");
            nav.Children.Clear();bottom.Children.Clear();body.Children.Clear();header.Children.Clear();
            var wave=Find<Canvas>("Wave");
            if(wave.Children.Count==0){
                InstallSupport();
                var lines=new StreamGeometry();
                using(var ctx=lines.Open()){
                    for(int j=0;j<24;j++){
                        double t=j/23.0;
                        ctx.BeginFigure(new Point(-5,53+63*t),false,false);
                        ctx.BezierTo(new Point(52-39*t,4+97*t),new Point(64+44*t,139-68*t),new Point(106+17*t,93+21*t),true,true);
                        ctx.BezierTo(new Point(148+2*t,47+89*t),new Point(150+7*t,5+80*t),new Point(202,4+66*t),true,true);
                    }
                }
                lines.Freeze();
                wave.Children.Add(new System.Windows.Shapes.Path{Data=lines,Stroke=Paint("#95B9FF"),StrokeThickness=0.65,Opacity=0.34});
            }
            var workspace=Text("工作区",12,"#647DA5");workspace.Margin=new Thickness(10,2,0,10);
            nav.Children.Add(workspace);
            for(int i=0;i<3;i++)nav.Children.Add(Nav(i));
            var hr=Rule();hr.Background=Paint("#D4E1F7");hr.Margin=new Thickness(10,11,10,11);nav.Children.Add(hr);
            var manage=Text("管理",12,"#647DA5");manage.Margin=new Thickness(10,0,0,9);
            nav.Children.Add(manage);
            nav.Children.Add(Nav(6));nav.Children.Add(Nav(7));nav.Children.Add(Nav(3));
            bottom.Children.Add(Nav(4));
            var quit=Btn("退出",Exit,"\uE7E8","flat","退出程序并释放快捷键");
            var divider=Rule();divider.Background=Paint("#D4E1F7");divider.Margin=new Thickness(0,6,0,6);
            bottom.Children.Add(divider);
            var dot=new Border{Width=7,Height=7,CornerRadius=new CornerRadius(4),Background=Paint(Blue)};
            quit.Padding=new Thickness(5,6,3,6);quit.Foreground=Paint("#344B71");
            var section=Pair(Row(dot,Space(6),Text("v1.1.2 正式版",12,"#526B91")),quit);
            section.Margin=new Thickness(3,0,0,0);bottom.Children.Add(section);
            UIElement extra=null;
            if(pending!=null)ProgressRow();
            switch(page)
            {
                case 0:extra=Row(Icon("\uEC4A",16),Space(6),ModeChoice(),Space(9),Btn("仅截图",delegate{RunAction(4);},Glyphs[0],"flat","本地截图复制图片，不上传"),Space(7),Btn("快捷键",OpenKeys,"\uE765","flat"));Home();break;
                case 1:case 2:extra=Btn("截图识别",delegate{RunAction(0);},Glyphs[0],"primary");Gallery(false);break;
                case 3:extra=settingsTab==1?(UIElement)Btn("恢复默认",delegate{StopRecord();draft=Hotkeys.Defaults;Draw();Notice("点击「保存快捷键」后生效。");}):Pill("自动保存");SettingsView();break;
                case 7:extra=Btn("统计设置",delegate{Go(3);settingsTab=2;Draw();},Glyphs[3],"flat");Stats();break;
                case 4:extra=Pill("MathSnap 1.1.2 正式版");Help();break;
                case 6:extra=Btn("添加模型",delegate{EditProfile(-1);},"\uE710","primary");Models();break;
                case 5:extra=Btn("返回",delegate{Go(returnPage);}, "\uE72B","flat");FormulaView(current);break;
            }
            var title=Pair(Text(Headings[page],25,Ink,true),(FrameworkElement)extra);
            title.MinHeight=38;header.Children.Add(title);
        }
        Border Info(string msg,bool alert=false)
        {
            var t=Text(msg,13,alert?"#80511B":"#416295");
            t.TextWrapping=TextWrapping.Wrap;t.LineHeight=22;
            var g=Pair(t,Space(1));
            var info=PanelBox(g,10,alert?"#FFF6E4":"#F0F5FF",alert?"#F6E9CC":"#EAF1FF");
            info.Padding=new Thickness(16,10,16,10);
            info.Margin=new Thickness(0,0,0,14);
            body.Children.Add(info);return info;
        }
        void Home()
        {
            string[] keys=hotkeys.Keys;
            bool[] enabled=hotkeys.Active;
            if(hotkeys.Warning.Length>0)Info(hotkeys.Warning+"。点击「快捷键」可更改，窗口按钮仍然可用。",true);
            var hero=new Grid {Height=215};
            var grid=new StreamGeometry();
            using(var pen=grid.Open()){
                for(int k=-8;k<=30;k++){
                    pen.BeginFigure(new Point(k*92,0),false,false);pen.LineTo(new Point(k*92+490,215),true,false);
                    pen.BeginFigure(new Point(k*92,0),false,false);pen.LineTo(new Point(k*92-330,215),true,false);
                }
            }
            grid.Freeze();
            hero.Children.Add(new System.Windows.Shapes.Path{Data=grid,Stretch=Stretch.Fill,Stroke=Brushes.White,StrokeThickness=0.8,
                OpacityMask=new LinearGradientBrush(Colors.Transparent,Color.FromArgb(124,255,255,255),0),Margin=new Thickness(235,12,8,9),IsHitTestVisible=false});
            var art=new Image{Source=Artwork.Value,Stretch=Stretch.Uniform,HorizontalAlignment=HorizontalAlignment.Right,
                Margin=new Thickness(382,0,10,0),IsHitTestVisible=false};
            RenderOptions.SetBitmapScalingMode(art,BitmapScalingMode.HighQuality);
            hero.Children.Add(art);
            var quick=Btn("截图识别",delegate{RunAction(0);},Glyphs[0],"primary");
            var key=PanelBox(Text(enabled[0]?keys[0]:"未注册",12,"#FFFFFF",true),5,"#5783F5","#55FFFFFF");
            key.Padding=new Thickness(6,2,6,2);
            quick.Content=Row(Icon(Glyphs[0],18),Space(10),Text("截图识别",15,null,true),Space(10),key);

            var check=Btn("截图校对",delegate{RunAction(1);},Glyphs[5],"", "识别后先校对，再手动复制   "+keys[1]);
            quick.Height=check.Height=45;
            quick.Background=new LinearGradientBrush(Color.FromRgb(63,125,255),Color.FromRgb(20,72,238),82);
            check.Foreground=Paint("#224AA7");check.BorderBrush=Paint("#A9C2FF");
            var sub=Text(!settings.AutoCopy?"识别后先校对，再手动复制公式":settings.Format==0?"框选公式，识别后可直接粘贴到 MathType 编辑器":"框选公式，识别成功后自动复制 "+Outputs[settings.Format]+" 源码",14,"#526783");
            sub.Margin=new Thickness(0,9,0,25);
            var words=Group(Row(Text("一键截图转",31,"#10234B",true),Text("公式",31,"#2259F4",true)),sub,Row(quick,Space(12),check));
            words.VerticalAlignment=VerticalAlignment.Center;
            words.Margin=new Thickness(32,0,0,0);
            hero.Children.Add(words);
            var top=new Border {CornerRadius=new CornerRadius(15,15,0,0),Child=hero,
                Background=new LinearGradientBrush(Color.FromRgb(241,245,255),Color.FromRgb(212,224,255),8)};
            var read=Btn("识别剪贴板图片",delegate{RunAction(2);}, "\uE77F","flat","发送已有图片给当前模型   "+keys[2]);
            var controls=Pair(ModelPicker(),Row(read,Space(8),OutputMenu()));
            controls.Margin=new Thickness(22,11,26,11);
            body.Children.Add(PanelBox(Group(top,controls),16,"#FFFFFF","#CCDDFE"));
            bool ready=true;try{Profiles.Validate(profiles.Current);}catch{ready=false;}
            if(!ready) {
                var setup=Pair(Text("首次使用，请先配置支持图片输入的模型。",14,"#364F84"),Row(Btn("环境检测",OpenCalibration,null,"flat"),Btn("配置模型  ›",delegate{Go(6);},null,"link")));
                var callout=PanelBox(setup,10,"#F3F7FF","#DFE9FF");
                callout.Padding=new Thickness(16,5,8,5);callout.Margin=new Thickness(0,14,0,0);
                body.Children.Add(callout);
            }
            if(hotkeys.AlternateInfo.Length>0)
            {
                var note=Text("快捷键冲突，已自动切换    "+hotkeys.AlternateInfo,12,Grey);
                note.Margin=new Thickness(3,11,0,0);note.TextWrapping=TextWrapping.Wrap;
                body.Children.Add(note);
            }
            if(historyIssue.Length>0)Info(historyIssue,true);
            var shield=Icon(settings.History?"\uEA18":"\uE823",15);shield.Foreground=Paint(Grey);
            var line=Pair(Row(Text("最近识别",20,Ink,true),Space(14),shield,Space(5),Text(settings.History?"本机加密保存":"仅本次保留",12,Grey)),
                Row(Btn("试用公式预览",OpenSample,null,"flat"),Space(4),Btn("查看全部  ›",delegate{Go(1);},null,"link")));
            line.Margin=new Thickness(0,20,0,10);
            body.Children.Add(line);
            Gallery(true);
        }
        static readonly Lazy<BitmapSource> Artwork=new Lazy<BitmapSource>(delegate{return Program.Picture("surface");});

        void Bindings()
        {
            Info("点击右侧按键框，然后按下新组合键。按 Esc 放弃录入，点击「保存快捷键」后生效。");
            var stack=Group();
            for(int i=0;i<actions.Length;i++)
            {
                int n=i;
                if(i>0)stack.Children.Add(Rule());
                var tip=Text(tips[i],13,Grey);tip.Margin=new Thickness(0,5,0,0);
                var left=Group(Text(actions[i],15,Ink,true),tip);
                var button=Btn(recording==i?"请按组合键…":draft[i],delegate{Record(n);},null,recording==i?"primary":"");
                button.MinWidth=145;
                bool failed=recording<0&&!hotkeys.Active[i]&&draft[i]==hotkeys.Keys[i];
                var status=Text(failed?"未注册  ":draft[i]!=hotkeys.Keys[i]?"待保存  ":"",12,failed?"#BA6520":Blue);
                var r=Pair(left,Row(status,button));
                r.Margin=new Thickness(20,19,20,19);
                stack.Children.Add(r);
            }
            body.Children.Add(PanelBox(stack));
            var save=Btn("保存快捷键",delegate{
                StopRecord();
                string error;
                bool ok=hotkeys.Apply(draft,out error);
                if(ok)draft=hotkeys.Keys;
                Draw();Notice(ok?"快捷键已更新。":error,!ok);
            },"\uE74E","primary");
            var line=Pair(Text("支持 Ctrl / Alt + 字母或数字，可加 Shift。也可使用 F1 至 F11。",12,Grey),save);
            line.Margin=new Thickness(0,20,0,20);
            body.Children.Add(line);
        }
        void Help()
        {
            Info("先在「模型管理」设置 API。截图识别会发送框选区域，剪贴板识别会发送整张图片。点击「仅截图」可离线复制图片。");
            var stack=Group();
            string[] names={"如何截取公式","如何取消","如何预览和保存","如何管理图片","如何在后台使用"};
            string[] details={
              "按 "+hotkeys.Keys[0]+" 或点击「截图识别」，拖动框选后可移动或拉伸边框，点击确认或按 Enter 开始。默认输出为 MathType。看到复制成功提示后，在 MathType 7 编辑窗口按 Ctrl + V。",
              "按 Esc 或单击鼠标右键即可取消，原剪贴板内容保持不变。小于 4 × 4 像素的选区需要重新框选。",
              "按 "+hotkeys.Keys[1]+" 识别后校对，按 "+hotkeys.Keys[2]+" 识别剪贴板图片，按 "+hotkeys.Keys[3]+" 查看最近结果。编辑框中按 Ctrl + Enter 按默认格式复制。",
              "历史记录在本机加密保存，最多 100 条，像素占用约 256 MB，优先保留收藏。可在软件设置中关闭或清空。重要图片请另存 PNG。",
              "默认关闭窗口会收起到托盘，可在软件设置中更改。双击托盘图标恢复窗口。点击左下角「退出」释放全局快捷键。"
            };
            for(int i=0;i<names.Length;i++)
            {
                if(i>0)stack.Children.Add(Rule());
                var desc=Text(details[i],13,Grey);
                desc.TextWrapping=TextWrapping.Wrap;desc.Margin=new Thickness(0,6,0,0);desc.LineHeight=22;
                var pair=Group(Text(names[i],15,Ink,true),desc);
                pair.Margin=new Thickness(20,14,20,14);
                stack.Children.Add(pair);
            }
            body.Children.Add(PanelBox(stack));
        }
    }
}

