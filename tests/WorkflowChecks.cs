using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Threading;

namespace MathSnap
{
    internal sealed partial class Desktop
    {
        static DataObject TestBuffer;
        static uint BufferVersion;
        internal Window EditorForTest(){return MakeEditor(0,true);}

        // Local-only, one request per listener. The transmitted image is synthetic.
        static void Simulate(TcpListener server,byte[] expected,string answer)
        {
            using(var socket=server.AcceptTcpClient())
            using(var stream=socket.GetStream())
            {
                stream.ReadTimeout=4000;
                var headers=new StringBuilder();
                while(headers.Length<16384)
                {
                    int c=stream.ReadByte();if(c<0)throw new EndOfStreamException();
                    headers.Append((char)c);
                    if(c==10 && headers.ToString().EndsWith("\r\n\r\n")) break;
                }
                string text=headers.ToString();
                if(!text.StartsWith("POST /v1/chat/completions HTTP/")||text.IndexOf("Authorization: Bearer sk-demo-test",StringComparison.OrdinalIgnoreCase)<0)
                    throw new Exception("Unexpected path or auth");
                if(text.IndexOf("100-continue",StringComparison.OrdinalIgnoreCase)>=0)
                {
                    byte[] cont=Encoding.ASCII.GetBytes("HTTP/1.1 100 Continue\r\n\r\n");
                    stream.Write(cont,0,cont.Length);
                }
                string length=text.Split('\n').First(x=>x.StartsWith("Content-Length:",StringComparison.OrdinalIgnoreCase)).Split(':')[1];
                var bytes=new byte[int.Parse(length)];
                int n=0;
                while(n<bytes.Length){
                    int count=stream.Read(bytes,n,bytes.Length-n);if(count==0)throw new EndOfStreamException();n+=count;
                }
                var json=new JavaScriptSerializer();
                var data=(IDictionary)json.DeserializeObject(Encoding.UTF8.GetString(bytes));
                var content=(IList)((IDictionary)((IList)data["messages"])[0])["content"];
                var prompt=(string)((IDictionary)content[0])["text"];
                if(!prompt.Contains(@"\boldsymbol")||!prompt.Contains(@"\text{中文}"))throw new Exception("Missing style instructions");
                string png=(string)((IDictionary)((IDictionary)content[1])["image_url"])["url"];
                if((string)data["model"]!="vision-mock"||png!="data:image/png;base64,"+Convert.ToBase64String(expected))
                    throw new Exception("Not the expected cropped PNG or model ID.");
                var result=Encoding.UTF8.GetBytes(json.Serialize(new {choices=new[]{new {message=new {content=answer},finish_reason="stop"}}}));
                var reply=Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nContent-Length: "+result.Length+"\r\nConnection: close\r\n\r\n");
                stream.Write(reply,0,reply.Length);stream.Write(result,0,result.Length);
            }
        }
        internal void WorkflowChecks(Action<bool,string> assert)
        {
            var context=SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Window.Dispatcher));
            var original=profiles.Items;
            int index=profiles.Selected;
            try
            {
                var test=TestImage();
                var optimized=ImageBytes(ImagePrep.Apply(test,settings,CancellationToken.None));
                string sample=@"\[x^{2}+y^{2}=\dfrac{50}{2}\]";
                string manual=@"x=5\tag{3.2}",reviewOnly="a+b=c";
                foreach(string answer in new[]{sample,Bench.All[50].Tex,Bench.All[51].Tex,Bench.All[52].Tex,"[UNCERTAIN]","x^2+y^2=25",manual,reviewOnly,"x=7","x=8","y=1","y=2","y=3","y=4"})
                {
                    bool extra=answer=="x=7"||answer=="x=8";
                    bool dual=answer.StartsWith("y=")&&answer!="y=1";
                    settings.Mode=dual?2:answer=="y=1"?0:1;
                    settings.DoubleConfirmed=dual;
                    settings.History=extra||dual;
                    settings.Enhance=answer!="x=8";
                    settings.PasteMode=answer=="x=7"?1:answer=="x=8"?2:0;
                    var png=settings.Enhance && settings.Mode!=0?optimized:ImageBytes(test);
                    settings.Usage=answer!="x^2+y^2=25";
                    settings.AutoCopy=answer!=manual;
                    settings.KeepNumber=answer==manual;
                    long baseline=usage.Snapshot().Days.Sum(x=>x.Calls);
                    var server=new TcpListener(IPAddress.Loopback,0);
                    server.Start();
                    try
                    {
                        var profile=new ModelProfile{Name="本机测试",BaseUrl="http://127.0.0.1:"+((IPEndPoint)server.LocalEndpoint).Port+"/v1",
                            Key="sk-demo-test",Model="vision-mock"};
                        profiles.Items=new System.Collections.Generic.List<ModelProfile>{profile};profiles.Selected=0;
                        var rawBytes=ImageBytes(test);
                        Task request=Task.Run(()=>{
                            Simulate(server,png,answer=="y=3"?"x^2+y^2=25":answer);
                            if(dual)Simulate(server,rawBytes,answer=="y=3"?"x^2+y^2=2S":answer=="y=4"?"[UNCERTAIN]":answer);
                        });
                        var item=new Shot(test,"工作流测试");Remember(item);
                        TestBuffer=null;
                        Recognize(item,answer==reviewOnly);
                        if(extra)settings.PasteMode=0;
                        if(answer=="x^2+y^2=25")BufferVersion++;
                        var frame=new DispatcherFrame();
                        var poll=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(30)};
                        int attempts=0;
                        poll.Tick+=delegate {if(pending==null||++attempts>250)frame.Continue=false;};
                        poll.Start();
                        Dispatcher.PushFrame(frame);
                        poll.Stop();
                        if(request.IsFaulted)request.GetAwaiter().GetResult();
                        assert(pending==null&&request.Wait(1200),"loopback HTTP POST and image verification "+item.Error);
                        var usageAfter=usage.Snapshot().Days;
                        assert(usageAfter.Sum(x=>x.Calls)==baseline+(settings.Usage?(dual?2:1):0),"loopback accounting honors local usage setting");
                        if(settings.Usage)assert(usageAfter.Any(x=>x.Model==UsageSample.Meter(profile.Model,profile.BaseUrl)),"recognition uses selected provider for accounting");
                        if(answer.StartsWith("y=")){
                            if(answer=="y=1"||answer=="y=2")
                                assert(TestBuffer!=null && TestBuffer.GetText()==answer,"fast single or matching dual output");
                            else{
                                assert(TestBuffer==null && page==5 && current==item && item.Latex==(answer=="y=3"?"x^2+y^2=25":answer) && item.Error.Length>0,"conflicting or uncertain review retains first response without copying");
                                if(answer=="y=3"){
                                    assert(history.Load().Single(x=>x.Id==item.Id).Alternative=="x^2+y^2=2S","conflicting candidate restored");
                                    Tests.Render(this,Path.Combine(Program.Root,"compare.png"));
                                    ControlNamed<System.Windows.Controls.Button>(body,"交换两版").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                                    assert(item.Latex=="x^2+y^2=2S" && item.Alternative=="x^2+y^2=25" && TestBuffer==null,"swap candidates without copy");
                                }
                            }
                            if(dual){FlushEdit();history.Delete(item);}
                        }
                        else if(answer==Bench.All[50].Tex||answer==Bench.All[52].Tex){
                            assert(item.Latex==answer && TestBuffer!=null && TestBuffer.GetDataPresent("MathML",false) && TestBuffer.GetText()==MathPreview.MathML(answer),"automatic structured copy retains original TeX");
                        }
                        else if(answer==Bench.All[51].Tex){
                            assert(item.Latex==answer && TestBuffer!=null && TestBuffer.GetText()=="$E_{p}(k)$","automatic short script copy");
                        }
                        else if(answer==sample){
                            assert(TestBuffer!=null&&TestBuffer.GetText()==@"x^{2}+y^{2}=\frac{50}{2}","MathType TeX clipboard payload");
                            assert(!TestBuffer.ContainsImage() && TestBuffer.GetDataPresent(DataFormats.UnicodeText),"text-only clipboard");
                            Tests.VerifyNative(TestBuffer,13,System.Runtime.InteropServices.ComTypes.TYMED.TYMED_HGLOBAL);
                            Tests.VerifyNative(TestBuffer,1,System.Runtime.InteropServices.ComTypes.TYMED.TYMED_HGLOBAL);
                        }
                        else if(extra){
                            assert(TestBuffer!=null && TestBuffer.GetText()==(answer=="x=7"?"$x=7$":@"\[x=8\]"),"automatic copy honors mode captured at request start");
                            var saved=history.Load().Single(s=>s.Id==item.Id);
                            assert(item.DurationMs.HasValue && saved.DurationMs==item.DurationMs,"recognition duration persisted");
                            assert(saved.Latex==answer && saved.Image.PixelWidth==test.PixelWidth && saved.Image.PixelHeight==test.PixelHeight,"history restores raw formula and original dimensions");
                            history.Delete(item);
                        }
                        else if(answer==manual || answer==reviewOnly){
                            assert(TestBuffer==null && page==5 && current==item && item.Error.Length==0,"review mode leaves clipboard untouched");
                            if(answer==manual)assert(item.Latex==@"x=5\quad (3.2)","keeping equation numbers in manual mode");
                            CopySelected(item);
                            assert(TestBuffer!=null && TestBuffer.GetText()==item.Latex,"manual confirmation copies reviewed formula");
                        }
                        else assert(TestBuffer==null&&item.Error.Length>0,"no paste for uncertain result or clipboard changed");
                        recent.Remove(item);
                    }
                    finally {server.Stop();}
                }
            }
            finally {settings.Mode=1;settings.DoubleConfirmed=false;settings.History=false;settings.Enhance=true;settings.PasteMode=0;settings.Usage=true;settings.AutoCopy=true;settings.KeepNumber=false;profiles.Items=original;profiles.Selected=index;SynchronizationContext.SetSynchronizationContext(context);}
        }
    }
}
