using System;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MathSnap
{
    internal sealed partial class Desktop
    {
        int benchIndex;
        string testedPayload="";
        int testedMode=-1,testedIndex=-1;
        static readonly string[] Modes={"智能兼容","美元符号  $…$",@"行间公式  \[…\]","自定义前后缀","标准 TeX","MathML 结构化"};
        void OpenCalibration()
        {
            Go(3);settingsTab=4;Draw();
        }
        FrameworkElement SamplePicker()
        {
            return Choice("测试公式",Bench.All.Select(x=>x.Name).ToArray(),benchIndex,i=>{benchIndex=i;Draw();},184);
        }
        static Border SamplePicture(BitmapSource picture,string label)
        {
            var tag=Text(label+"   ·   "+picture.PixelWidth+" × "+picture.PixelHeight,12,Grey);
            var image=new Image{Source=picture,Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,Height=100,Margin=new Thickness(4)};
            RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);
            var panel=PanelBox(Group(tag,image),11);
            panel.Padding=new Thickness(14,10,14,6);
            return panel;
        }
        void OptimizePanel()
        {
            var pick=Pair(Text("发送前对比",16,Ink,true),SamplePicker());
            pick.Margin=new Thickness(0,0,0,10);body.Children.Add(pick);
            var original=Bench.All[benchIndex].Picture();
            var processed=settings.Mode==0?original:ImagePrep.Apply(original,settings,CancellationToken.None);
            var samples=new System.Windows.Controls.Primitives.UniformGrid{Columns=2,Margin=new Thickness(0,0,0,14)};
            var first=SamplePicture(original,"原始图片");first.Margin=new Thickness(0,0,6,0);
            var second=SamplePicture(processed,processed==original?"原图直传":"优化副本");second.Margin=new Thickness(6,0,0,0);
            samples.Children.Add(first);samples.Children.Add(second);body.Children.Add(samples);
            body.Children.Add(PrefPanel(
                PreferenceRow("智能图片预处理","仅优化发送副本。保留校对原图，使用无损 PNG。",Switch("智能图片预处理",settings.Enhance,p=>p.Enhance=!p.Enhance)),
                PreferenceRow("自动裁剪空白","保留所有非背景像素，四周增加 10 像素留白。",Switch("自动裁剪空白",settings.TrimWhite,p=>p.TrimWhite=!p.TrimWhite)),
                PreferenceRow("小图放大","内容高度低于 80 像素且宽度不超过 1400 时放大两倍。",Switch("小图放大",settings.Enlarge,p=>p.Enlarge=!p.Enlarge)),
                PreferenceRow("深色背景转换","深底浅色字转为白底深色字。关闭后深色图片使用原图。",Switch("深色背景转换",settings.InvertDark,p=>p.InvertDark=!p.InvertDark)),
                PreferenceRow("增强对比度","按明暗范围自动调节，保留灰度和细小笔画。",Switch("增强对比度",settings.Contrast,p=>p.Contrast=!p.Contrast))));
            Info((settings.Mode==0?"极速模式直接使用原图。":settings.Mode==2?"显示首次发送的副本，复核使用原图。":"")+"以上对比完全离线。背景复杂、透明、明显彩色或超过 800 万像素时跳过优化。");
        }
        void Calibration()
        {
            int activeKeys=hotkeys.Active.Count(x=>x);
            bool ready=true;try{Profiles.Validate(profiles.Current);}catch{ready=false;}
            var info=Pair(Text("程序已启动   ·   全局快捷键 "+activeKeys+" / 4",14,activeKeys==4?"#127861":"#A95321",true),
                Btn("快捷键设置",OpenKeys,null,"link"));
            body.Children.Add(info);DiagnosticPanel();
            var picker=Pair(Text("1   离线验证 MathType 粘贴",16,Ink,true),SamplePicker());
            picker.Margin=new Thickness(0,10,0,10);body.Children.Add(picker);
            var item=Bench.All[benchIndex];
            body.Children.Add(SamplePicture(item.Picture(),"对照公式"));
            var choice=Choice("粘贴模式",Modes,settings.ActivePasteMode,i=>ChangeSetting(p=>p.ActivePasteMode=i),163);
            var line=Pair(Row(Text("粘贴模式",14,Ink,true),Space(12),choice),
                Btn("复制测试公式",delegate{
                    try{
                        string outgoing=settings.Wrap(Prepare(item.Tex));
                        WriteText(outgoing,true);
                        testedPayload=outgoing;testedMode=settings.ActivePasteMode;testedIndex=benchIndex;
                        Notice("已复制，请在 MathType 中粘贴并试着编辑。");
                    }catch(Exception){Notice("复制失败，请检查剪贴板。",true);}
                },"\uE8C8","primary"));
            line.Margin=new Thickness(0,12,0,9);body.Children.Add(line);
            if(settings.ActivePasteMode==3)
            {
                var a=Input(settings.Prefix,32);var b=Input(settings.Suffix,32);
                a.Width=b.Width=100;
                var x=PanelBox(a,7);x.Padding=new Thickness(6);
                var y=PanelBox(b,7);y.Padding=new Thickness(6);
                var edit=Pair(Row(Text("前缀"),Space(6),x,Space(12),Text("后缀"),Space(6),y),
                    Btn("应用前后缀",delegate{
                        if((a.Text+b.Text).Any(char.IsControl)){Notice("请输入单行定界符。",true);return;}
                        ChangeSetting(p=>{p.Prefix=a.Text;p.Suffix=b.Text;if(p.VerifiedMode==3)p.VerifiedMode=-1;});
                    }));
                edit.Margin=new Thickness(0,0,0,10);body.Children.Add(edit);
            }
            var samplePayload=settings.Wrap(Prepare(item.Tex));
            bool cases=MathTransfer.IsMathML(samplePayload) && (item.Tex.Contains(@"\begin{cases}")||item.Tex.Contains(@"\left\{"));
            if(cases){
                var style=Choice("分段括号",new[]{"A · 整体大括号","B · 配对大括号"},settings.PairedCases?1:0,i=>{
                    if((i==1)==settings.PairedCases)return;
                    ChangeSetting(p=>{
                        p.PairedCases=i==1;
                        if(p.VerifiedSample>=0 && p.VerifiedSample<Bench.All.Length &&
                           Bench.All[p.VerifiedSample].Tex.Contains(@"\begin{cases}"))p.VerifiedMode=-1;
                    });
                    testedPayload="";
                },163);
                var line2=Row(Text("分段括号",14,Ink,true),Space(12),style);
                line2.Margin=new Thickness(0,0,0,10);body.Children.Add(line2);
            }
            var code=Text(MathTransfer.IsMathML(samplePayload)?"MathML  ·  "+item.Tex:samplePayload,13,Blue);
            code.FontFamily=new FontFamily("Consolas");code.TextWrapping=TextWrapping.Wrap;
            code.Margin=new Thickness(0,0,0,11);body.Children.Add(code);
            Info(cases?"检查左括号是否覆盖所有行、两列是否对齐。若 A 的大括号偏小或缺失，请切换 B 并重新复制。选择自动保存。":
                "在 MathType 编辑窗口按 Ctrl + V。智能兼容对中文和粗体优先用 MathML，简单上下标加 $。若显示源码，可改用其他模式。样本 51–53 用于检查中文、下标和粗体。");
            var version=Input(settings.EditorVersion,20);version.Width=70;
            var versionBox=PanelBox(version,7);versionBox.Padding=new Thickness(7,5,7,5);
            var marked=settings.Verified();
            var confirm=Btn("记录实测通过",delegate{
                if(testedMode!=settings.ActivePasteMode||testedIndex!=benchIndex||testedPayload!=settings.Wrap(Prepare(item.Tex))){Notice("先复制所选测试公式，并在 MathType 中实际粘贴。",true);return;}
                var value=version.Text.Trim();
                if(!System.Text.RegularExpressions.Regex.IsMatch(value,@"\A[0-9]+(\.[0-9]+)*\z")){Notice("请输入实际版本号，例如 7.4。",true);return;}
                if(Ask("记录手动验证","已在 MathType "+value+" 粘贴此样本、核对排版并确认可以编辑？仅保留最近一次人工确认。"))
                    ChangeSetting(p=>{p.VerifiedSample=benchIndex;p.VerifiedMode=p.ActivePasteMode;p.EditorVersion=value;});
            },null,"link");
            var status=Text(marked?"已人工确认 · "+Bench.All[settings.VerifiedSample].Name:"待人工确认",13,marked?"#127861":Grey);
            status.TextTrimming=TextTrimming.CharacterEllipsis;
            var record=Pair(status,Row(Text("MathType 版本",13,Grey),Space(8),versionBox,Space(6),confirm));
            record.Margin=new Thickness(0,0,0,14);body.Children.Add(record);
            var title=Pair(Text("2   验证模型识别",16,Ink,true),Btn("模型管理",delegate{Go(6);},null,"link"));
            body.Children.Add(title);
            var check=Btn(ready?"测试当前图片":"配置 API",delegate{
                if(!ready){Go(6);return;}
                if(!Ask("测试图片识别",(settings.Mode==2?"高精度最多请求两次。":"")+"仅向 "+Vision.Endpoint(profiles.Current.BaseUrl).Host+" 发送当前样本及识别提示词，可能收费。继续吗？"))return;
                var row=new Shot(item.Picture(),"识别检测"){Title=item.Name};
                Recognize(row,true);
            },null,"primary");
            check.IsEnabled=pending==null;
            body.Children.Add(PrefPanel(PreferenceRow(profiles.Current.Name,
                ready?"配置格式有效，尚需实际请求。测试后进入校对页，不自动复制。":"当前配置不完整。请在模型管理中填写视觉模型的接口信息。",check)));
        }
    }
}
