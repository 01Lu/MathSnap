using System;
using System.Windows;
using System.Windows.Controls;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Diagnostics;
namespace MathSnap {
    internal sealed partial class Desktop {
        [DllImport("user32.dll")] static extern IntPtr GetOpenClipboardWindow();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
        [DllImport("user32.dll")] static extern bool OpenClipboard(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool CloseClipboard();
        static string lastFailure="";
        string diagnostic="";
        static string Holder(){
            try{
                var hwnd=GetOpenClipboardWindow();
                if(hwnd!=IntPtr.Zero){
                    uint pid;GetWindowThreadProcessId(hwnd,out pid);
                    using(var proc=Process.GetProcessById((int)pid))return "当前打开剪贴板的进程 "+proc.ProcessName;
                }
            }catch(Exception){}
            return "未定位占用进程";
        }
        internal static string FailureCode(Exception ex){
            int hr=ex.HResult;
            string why=hr==unchecked((int)0x800401D0)?"无法打开剪贴板，可能短时占用":
                hr==unchecked((int)0x80070005)?"访问被拒绝，请核对系统限制":
                hr==unchecked((int)0x80040064)?"数据格式不受支持":"操作异常，需结合测试结果判断";
            return why+" 0x"+hr.ToString("X8")+" "+ex.GetType().Name;
        }
        static string Probe(){
#if TESTS
            return "模拟检查";
#else
            if(!OpenClipboard(IntPtr.Zero))return "无法打开 · "+Holder();
            try{return "可打开（仅代表当前时刻）";}finally{CloseClipboard();}
#endif
        }
        internal static bool VerifyData(IDataObject data,string value,bool structured){
            if(data==null || !object.Equals(data.GetData(DataFormats.UnicodeText,false),value))return false;
            if(structured)foreach(string fmt in new[]{"MathML","MathML Presentation"}){
                var stream=data.GetData(fmt,false) as MemoryStream;
                if(stream==null||Encoding.UTF8.GetString(stream.ToArray()).TrimEnd('\0')!=value)return false;
            }
            return true;
        }
        string RunProbe(){
            var log=new StringBuilder("MathSnap 1.1.2 · 剪贴板自检  "+DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            log.AppendLine().AppendLine("系统 "+Environment.OSVersion.Version+" · "+Modes[settings.ActivePasteMode]);
            log.AppendLine("本次启动最近一次公式复制异常 · "+(lastFailure==""?"暂无":lastFailure));
            log.AppendLine("即时检查 · "+Probe());
            uint version=ClipboardVersion();
            bool[] ok=new bool[3];
            string[] names={"普通文本","TeX 下标","MathML 中文分段"};
            for(int i=0;i<3;i++){
                if(ClipboardVersion()!=version)return log.AppendLine("剪贴板已变化，停止后续写入。").ToString();
                string phase="生成";
                try{
                    string value=i==0?"MathSnap test":i==1?"$E_{p}(k)$":MathPreview.MathML(Bench.All[50].Tex,settings.PairedCases);
                    phase="写入";
                    if(ClipboardVersion()!=version)return log.AppendLine("剪贴板已变化，停止测试。").ToString();
                    WriteText(value,i==2);
                    version=ClipboardVersion();
                    phase="回读";
#if TESTS
                    IDataObject data=TestBuffer;
#else
                    IDataObject data=Clipboard.GetDataObject();
#endif
                    ok[i]=VerifyData(data,value,i==2);
                    log.AppendLine(names[i]+" · "+(ok[i]?"写入及回读通过":"回读内容或格式不匹配"));
                }catch(Exception ex){log.AppendLine(names[i]+" · "+phase+"失败 · "+FailureCode(ex)+" · "+Holder());}
            }
            log.AppendLine(!ok[0]?"请在记事本测试普通复制粘贴，核对占用进程和系统限制。":
                !ok[1]?"TeX 测试异常，请再次检查剪贴板是否被其他程序改写。":
                !ok[2]?"仅结构化测试失败，尝试美元符号模式，中文公式需核对。":
                "本次剪贴板正常。可在 MathType 粘贴最后的分段样本。未验证编辑器解析，间歇故障请在出错后立即自检。");
            return log.ToString();
        }
        void DiagnosticPanel(){
            var output=Input(diagnostic,6000);
            output.IsReadOnly=true;output.AcceptsReturn=true;output.TextWrapping=TextWrapping.Wrap;
            output.Height=170;output.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
            output.Visibility=diagnostic==""?Visibility.Collapsed:Visibility.Visible;
            var save=Btn("保存报告",delegate{
                var dialog=new Microsoft.Win32.SaveFileDialog{Filter="文本文件|*.txt",FileName="MathSnap-自检报告.txt",InitialDirectory=Program.Root};
                if(dialog.ShowDialog(Window)==true){
                    try{File.WriteAllText(dialog.FileName,diagnostic,Encoding.UTF8);Notice("已保存自检报告");}
                    catch(Exception){Notice("保存失败，请选择可写目录。",true);}
                }
            },null,"link");
            save.IsEnabled=diagnostic!="";
            var copy=Btn("复制报告",delegate{
                try{WriteText(diagnostic);Notice("已复制自检报告");}catch{Notice("请使用保存报告。",true);}
            },null,"link");
            copy.IsEnabled=save.IsEnabled;
            var run=Btn("开始自检",delegate{
                if(pending!=null||inCapture){Notice("请等待当前任务结束。");return;}
                if(!Ask("离线剪贴板自检","将覆盖剪贴板，依次写入并回读内置文本、TeX 和 MathML。请先保存重要内容。报告可能含占用进程名，不包含原剪贴板内容、公式或密钥。继续吗？"))return;
                diagnostic=RunProbe();output.Text=diagnostic;output.Visibility=Visibility.Visible;
                save.IsEnabled=copy.IsEnabled=true;
            },null,"primary");
            var panel=PanelBox(Group(Pair(Text("剪贴板自检",15,Ink,true),Row(copy,save,run)),output));
            panel.Margin=new Thickness(0,8,0,6);body.Children.Add(panel);
        }
    }
}
