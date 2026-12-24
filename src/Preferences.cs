using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Automation;

namespace MathSnap
{
    // These flags contain no model keys, formula text, images, or user identifiers.
    internal sealed class Preferences
    {
        public bool Enhance=true,TrimWhite=true,Enlarge=true,InvertDark=true,Contrast=true;
        // v1.0 accepts PasteMode 0..3 only. Store additional modes in a separate optional field.
        public int PasteMode=0,ExtendedPasteMode=0,VerifiedSample=-1,VerifiedMode=-1;
        [ScriptIgnore]
        public int ActivePasteMode {
            get {return PasteMode==0 && (ExtendedPasteMode==4||ExtendedPasteMode==5)?ExtendedPasteMode:PasteMode;}
            set {PasteMode=value<4?value:0;ExtendedPasteMode=value<4?0:value;}
        }
        public bool PairedCases=false;
        public string EditorVersion="";
        public bool Verified()
        {
            return VerifiedMode==ActivePasteMode && VerifiedSample>=0 && VerifiedSample<Bench.All.Length;
        }
        public string Prefix="",Suffix="";
        public string Wrap(string tex)
        {
            if(ActivePasteMode==0)return MathTransfer.Smart(tex,PairedCases);
            if(ActivePasteMode==5)return MathPreview.MathML(tex,PairedCases);
            if(ActivePasteMode==1)return "$"+tex+"$";
            if(ActivePasteMode==2)return @"\["+tex+@"\]";
            if(ActivePasteMode==3)return Prefix+tex+Suffix;
            return tex;
        }
        public int NoticeSeconds=5;
        public int Mode=1;
        public bool DoubleConfirmed=false;
        public int Version=1, Format=0, Zoom=100;
        public bool StartHidden=false;
        public bool AutoCopy=true, Review=false, KeepNumber=false;
        public bool History=true, Usage=true, Tray=true, Notifications=true;
        internal Preferences Copy(){return (Preferences)MemberwiseClone();}
        static void Validate(Preferences p)
        {
            if(p!=null && !new[]{3,5,8,12}.Contains(p.NoticeSeconds))p.NoticeSeconds=5;
            if(p!=null && (p.Mode<0 || p.Mode>2 || (p.Mode==2&&!p.DoubleConfirmed)))p.Mode=1;
            if(p==null||p.Version!=1||p.EditorVersion==null||!Regex.IsMatch(p.EditorVersion,@"\A[0-9.]{0,20}\z")||p.PasteMode<0||p.PasteMode>3||p.Prefix==null||p.Suffix==null||
                p.Prefix.Length>32||p.Suffix.Length>32||(p.Prefix+p.Suffix).Any(char.IsControl)||p.Format<0||p.Format>2||p.Zoom<75||p.Zoom>200||p.Zoom%25!=0)
                throw new InvalidDataException();
        }
        internal static Preferences Load(string path,out string issue)
        {
            issue="";
            try
            {
                if(!File.Exists(path))return new Preferences();
                var info=new FileInfo(path);
                if((info.Attributes&FileAttributes.ReparsePoint)!=0||info.Length>16384)
                    throw new InvalidDataException();
                var p=new JavaScriptSerializer().Deserialize<Preferences>(File.ReadAllText(path,Encoding.UTF8));
                Validate(p);return p;
            }
            catch
            {
                issue="设置文件无法读取。为保护隐私，暂时关闭历史保存和用量统计。";
                return new Preferences{History=false,Usage=false};
            }
        }
        internal void Save(string path)
        {
            Validate(this);
            string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            bool created=false;
            try
            {
                if(File.Exists(path)&&(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)
                    throw new IOException();
                using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                    created=true;
                    var bytes=Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(this));
                    f.Write(bytes,0,bytes.Length);f.Flush(true);
                }
                if(File.Exists(path))File.Replace(temp,path,null);
                else File.Move(temp,path);
                created=false;
            }
            finally { if(created)try{File.Delete(temp);}catch(IOException){} }
        }
    }

    internal sealed partial class Desktop
    {
        readonly string preferencesPath=Path.Combine(Program.Data,"preferences.json");
        volatile Preferences settings=new Preferences();
        string preferenceIssue="";
        int settingsTab;
        static readonly string[] Outputs={"MathType","LaTeX","Markdown"};
        string OutputText(string tex,int format,Preferences snapshot=null)
        {
            var valid=Prepare(tex);
            if(format==1)return Formula.Clean(tex);
            if(format==2)return "$"+Formula.Clean(tex)+"$";
            return (snapshot??settings).Wrap(valid);
        }
        static string PreserveTag(string s)
        {
            return Regex.Replace(s,@"\\tag\*?\s*\{([A-Za-z0-9.\-]{1,25})\}\s*$",@"\quad ($1)");
        }
        static string Copied(int format)
        {
            return format==0?"公式已复制，在 MathType 编辑窗口按 Ctrl + V 粘贴":Outputs[format]+" 公式已复制";
        }
        void CopySelected(Shot row)
        {
            try {
                WriteText(OutputText(row.Latex,settings.Format),settings.Format==0);
                Notice(Copied(settings.Format));
            }catch(FormatException ex){Notice(ex.Message,true);}
            catch(Exception){Notice("复制失败，请到环境检测运行剪贴板自检。",true);}
        }
        bool ChangeSetting(Action<Preferences> change,bool repaint=true)
        {
            var next=settings.Copy();
            change(next);
            try {next.Save(preferencesPath);}
            catch {if(repaint)Draw();Notice("设置未保存，请检查程序目录的写入权限。",true);return false;}
            preferenceIssue="";
            bool load=next.History&&!settings.History;
            settings=next;
            if(load)RestoreHistory();
            if(repaint)Draw();
            return true;
        }
        Button Switch(string label,bool value,Action<Preferences> change)
        {
            var b=Btn("",delegate{ChangeSetting(change);},null,"flat",label+(value?"，已开启":"，已关闭"));
            b.Padding=new Thickness(2);
            var track=new Border{CornerRadius=new CornerRadius(12),Width=39,Height=22,
                Background=Paint(value?Blue:"#C9D2E1"),Padding=new Thickness(3)};
            track.Child=new Border{Background=Brushes.White,Width=16,Height=16,CornerRadius=new CornerRadius(9),
                HorizontalAlignment=value?HorizontalAlignment.Right:HorizontalAlignment.Left};
            b.Content=track;return b;
        }
        static Grid PreferenceRow(string name,string note,FrameworkElement control)
        {
            var inner=Group(Text(name,14,Ink,true));
            if(!string.IsNullOrEmpty(note)){
                var msg=Text(note,12,Grey);
                msg.TextWrapping=TextWrapping.Wrap;msg.LineHeight=20;msg.Margin=new Thickness(0,4,13,0);inner.Children.Add(msg);
            }
            var r=Pair(inner,control);r.Margin=new Thickness(19,13,18,13);return r;
        }
        static Border PrefPanel(params UIElement[] entries)
        {
            var entriesPanel=Group();
            foreach(var entry in entries)
            {
                if(entriesPanel.Children.Count>0)entriesPanel.Children.Add(Rule());
                entriesPanel.Children.Add(entry);
            }
            var pane=PanelBox(entriesPanel);pane.Margin=new Thickness(0,0,0,16);return pane;
        }
        static ComboBox Choice(string label,string[] options,int selected,Action<int> change,double width=132)
        {
            var c=new ComboBox{ItemsSource=options,SelectedIndex=selected,Width=width,Height=34,FontSize=13,
                Padding=new Thickness(10,5,7,5),VerticalContentAlignment=VerticalAlignment.Center,Foreground=Paint(Ink),
                BorderBrush=Paint(Line),Background=Brushes.White};
            AutomationProperties.SetName(c,label);
            c.SelectionChanged+=delegate {if(c.SelectedIndex>=0)change(c.SelectedIndex);};return c;
        }
        void OpenKeys()
        {
            StopRecord();draft=hotkeys.Keys;settingsTab=1;
            page=3;current=null;ClearNotice();Draw();Find<ScrollViewer>("Scroll").ScrollToTop();
        }
        ComboBox ModeChoice()
        {
            var c=Choice("识别模式",new[]{"极速 · 1 次","标准 · 1 次","高精度 · 2 次"},settings.Mode,i=>{
                if(i==settings.Mode)return;
                if(i==2 && !Ask("启用高精度识别","每次识别最多向当前模型发送两次图片，第二次使用原图独立复核，可能产生两次费用。选择将持续生效，直到切回标准或极速。继续吗？")){Draw();return;}
                ChangeSetting(p=>{p.Mode=i;p.DoubleConfirmed=i==2;});
            },143);
            c.IsEnabled=pending==null;
            c.ToolTip="极速发送原图，标准遵循图片优化设置，高精度增加一次原图复核。";
            return c;
        }
        void SettingsView()
        {
            var tabs=Row();
            var names=new[]{"通用","快捷键","数据与隐私","图片优化","环境检测"};
            for(int k=0;k<names.Length;k++)
            {
                int n=k;bool selected=k==settingsTab;
                var b=Btn(names[k],delegate{
                    StopRecord();settingsTab=n;Draw();Find<ScrollViewer>("Scroll").ScrollToTop();
                },null,selected?"link":"flat");
                b.Padding=new Thickness(14,8,14,8);
                if(selected)b.Background=Paint(Light);
                tabs.Children.Add(b);tabs.Children.Add(Space(6));
            }
            tabs.Margin=new Thickness(0,0,0,18);body.Children.Add(tabs);
            if(preferenceIssue.Length>0)Info(preferenceIssue,true);
            if(settingsTab==1){Bindings();return;}
            if(settingsTab==3){OptimizePanel();return;}
            if(settingsTab==4){Calibration();return;}
            if(settingsTab==2)
            {
                BackupPanel();
                body.Children.Add(PrefPanel(
                    PreferenceRow("加密保存历史记录","开启后，原图和公式保存在本机。关闭后，新记录仅本次可见，已有文件保留。",Switch("保存历史",settings.History,p=>p.History=!p.History)),
                    PreferenceRow("用量统计","按日期和模型记录调用数及 Token，不记录图片或公式。关闭不会清除已有统计。",Switch("用量统计",settings.Usage,p=>p.Usage=!p.Usage)),
                    PreferenceRow("清空历史记录","移除本次和已保存的识别记录，包括收藏。手动导出的 PNG 不受影响。",Btn("清空记录",ClearHistory,"\uE74D"))));
                Info("配置在 Data，备份在 Backup，清空历史不会移除备份。模型配置、历史和用量使用当前 Windows 账户加密。截图识别会将选区发送给所选模型，剪贴板识别会发送整张图片。");
                body.Children.Add(PrefPanel(
                    PreferenceRow("用量与费率","前往用量统计查看模型费用、调整价格或删除统计。",Btn("查看统计",delegate{Go(7);},null,"link")),
                    PreferenceRow("账户与模型","可在模型管理中编辑提示词、删除密钥所在的模型配置。",Btn("模型管理",delegate{Go(6);},null,"link"))));
                return;
            }
            var output=Choice("输出格式",Outputs,settings.Format,i=>ChangeSetting(p=>p.Format=i),139);
            var zoomOptions=new[]{75,100,125,150,175,200};
            var zoom=Choice("预览大小",zoomOptions.Select(v=>v+"%").ToArray(),Array.IndexOf(zoomOptions,settings.Zoom),
                i=>ChangeSetting(p=>p.Zoom=zoomOptions[i]),122);
            body.Children.Add(PrefPanel(
                PreferenceRow("识别模式","极速发原图，标准按设置优化，高精度额外复核。两次结果不同将打开校对页。",ModeChoice()),
                PreferenceRow("默认输出格式","应用于自动复制、历史记录和校对页的主按钮。",output),
                PreferenceRow("自动复制","关闭时会先打开校对页，等你手动复制。",Switch("自动复制",settings.AutoCopy,p=>p.AutoCopy=!p.AutoCopy)),
                PreferenceRow("识别后打开校对页","可与自动复制同时开启。专用校对快捷键始终只预览。",Switch("打开校对页",settings.Review,p=>p.Review=!p.Review)),
                PreferenceRow("保留公式编号","识别时提示模型保留右侧的论文编号。",Switch("保留编号",settings.KeepNumber,p=>p.KeepNumber=!p.KeepNumber)),
                PreferenceRow("公式预览大小","校对页也可以随时放大或缩小。",zoom)));
            body.Children.Add(PrefPanel(
                PreferenceRow("后台完成提示","关闭后仍会提示错误，并保留识别中的取消按钮。",Switch("完成提示",settings.Notifications,p=>p.Notifications=!p.Notifications)),
                PreferenceRow("提示停留时间","鼠标悬停时暂停倒计时。错误提示至少停留 8 秒。",
                    Choice("提示停留时间",new[]{"3 秒","5 秒","8 秒","12 秒"},Array.IndexOf(new[]{3,5,8,12},settings.NoticeSeconds),
                        i=>ChangeSetting(p=>p.NoticeSeconds=new[]{3,5,8,12}[i]),122)),
                PreferenceRow("启动后收起到托盘","再次运行程序或双击托盘图标可显示主窗口。",Switch("托盘启动",settings.StartHidden,p=>p.StartHidden=!p.StartHidden)),
                PreferenceRow("关闭窗口时收起到托盘","关闭此项后，点击窗口右上角的关闭按钮将直接退出。",Switch("收起到托盘",settings.Tray,p=>p.Tray=!p.Tray))));
        }
    }
}
