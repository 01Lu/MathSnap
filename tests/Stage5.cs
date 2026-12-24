using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MathSnap
{
    internal sealed partial class Desktop
    {
        static BitmapSource Pattern(bool dark)
        {
            byte[] pixels=Enumerable.Repeat((byte)(dark?0:255),100*60).ToArray();
            foreach(int k in new[]{1515,1570,2532,2533,2534,2535,2536,2537,2538,4520,4584})
                pixels[k]=(byte)(dark?75:180);
            var image=BitmapSource.Create(100,60,96,96,PixelFormats.Gray8,null,pixels,100);
            image.Freeze();return image;
        }
        static byte[] Gray(BitmapSource x)
        {
            var data=new byte[x.PixelWidth*x.PixelHeight];
            x.CopyPixels(data,x.PixelWidth,0);return data;
        }
        internal void BenchChecks(Action<bool,string> check)
        {
            var folder=Path.Combine(Program.Root,"samples");
            Directory.CreateDirectory(folder);
            var index=new StringBuilder("# 5A 公式对照库\r\n\r\n图像由本地预览器生成。请对照标准 TeX 检查实际识别与粘贴结果。两列图片均为离线生成，未调用模型。\r\n\r\n|样本|原图|处理后|标准 TeX|MathType 实测|\r\n|---|---|---|---|---|\r\n");
            var prefs=new Preferences();
            var old=settings;settings=prefs;
            var light=Pattern(false);var dark=Pattern(true);
            var gray=Gray(light);
            var fixedImage=ImagePrep.Apply(light,prefs,CancellationToken.None);
            check(fixedImage.PixelWidth==160 && fixedImage.PixelHeight==82,"trim, scale and 10px margins");
            var data=Gray(fixedImage);
            check(data.Count(x=>x!=255)==44 && data[10*160+10]==30 && data[71*160+149]==30,"isolated decimal points and minus stroke survive enhancement");
            check(Gray(light).SequenceEqual(gray),"source untouched");
            check(Gray(ImagePrep.Apply(dark,prefs,CancellationToken.None)).SequenceEqual(data),"dark background normalization");
            check(ImagePrep.Apply(dark,new Preferences{InvertDark=false},CancellationToken.None)==dark,"dark bypass");
            check(ImagePrep.Apply(light,new Preferences{Enhance=false},CancellationToken.None)==light,"processing disabled");
            check(ImagePrep.Apply(light,new Preferences{TrimWhite=false,Enlarge=false},CancellationToken.None).PixelWidth==120,"individual crop and scale options");
            check(Gray(ImagePrep.Apply(light,new Preferences{Contrast=false},CancellationToken.None)).Min()==180,"contrast disabled");
            bool aborted=false;try{ImagePrep.Apply(light,prefs,new CancellationToken(true));}catch(OperationCanceledException){aborted=true;}
            check(aborted,"preprocessing cancellation");
            var alpha=BitmapSource.Create(20,20,96,96,PixelFormats.Bgra32,null,new byte[1600],80);
            check(ImagePrep.Apply(alpha,prefs,CancellationToken.None)==alpha,"alpha fallback");
            var color=BitmapSource.Create(20,20,96,96,PixelFormats.Bgr32,null,Enumerable.Repeat(255,400).ToArray(),80);
            check(ImagePrep.Apply(color,prefs,CancellationToken.None)==color,"color fallback");
            check(Bench.All.Length>=50 && Bench.All.Select(x=>x.Tex).Distinct().Count()==Bench.All.Length,"unique formula bank");
            prefs.Prefix=@"\(";prefs.Suffix=@"\)";
            int changed=0;
            foreach(var item in Bench.All)
            {
                Console.WriteLine("Sample "+item.Name);
                var img=item.Picture();
                var prep=ImagePrep.Apply(img,prefs,CancellationToken.None);
                if(img!=prep)changed++;
                string id=item.Name.Substring(0,2);
                File.WriteAllBytes(Path.Combine(folder,id+".png"),ImageBytes(img));
                File.WriteAllBytes(Path.Combine(folder,id+"-opt.png"),ImageBytes(prep));
                string t=item.Tex;
                string[] expected={MathTransfer.Smart(t),"$"+t+"$",@"\["+t+@"\]",@"\("+t+@"\)"};
                var row=new Shot(img,"fixture"){Latex=t};
                for(int j=0;j<4;j++){
                    prefs.PasteMode=j;TestBuffer=null;
                    CopySelected(row);
                    check(TestBuffer!=null && TestBuffer.GetText()==expected[j] && !TestBuffer.ContainsImage(),"TeX clipboard "+id+" mode "+j);
                }
                index.AppendLine("|"+item.Name+"|[原图]("+id+".png)|[处理]("+id+"-opt.png)|"+((char)96)+t+((char)96)+"|待验收|");
            }
            TransferChecks.Run(check);
            check(RunProbe().Split(new[]{"写入及回读通过"},StringSplitOptions.None).Length==4,"offline clipboard diagnostic");
            check(!VerifyData(new DataObject(DataFormats.UnicodeText,"abc"),"abc",true),"missing MathML detected");
            check(FailureCode(new Exception("secret")).IndexOf("secret")<0,"no sensitive exception message");
            Console.WriteLine("Enhanced samples "+changed+" / "+Bench.All.Length);
            File.WriteAllText(Path.Combine(folder,"样本索引.md"),index.ToString(),Encoding.UTF8);
            string path=Path.Combine(folder,"check.json"),issue;
            prefs.TrimWhite=false;prefs.VerifiedMode=3;prefs.VerifiedSample=0;prefs.EditorVersion="7.4";prefs.Save(path);
            var loaded=Preferences.Load(path,out issue);
            check(issue=="" && !loaded.TrimWhite && loaded.Wrap("x")==@"\(x\)","persist compatibility and optimization preferences");
            check(loaded.Verified() && loaded.EditorVersion=="7.4","manual confirmation restored for selected mode");
            loaded.ActivePasteMode=5;loaded.Save(path);
            loaded=Preferences.Load(path,out issue);
            check(issue==""&&loaded.PasteMode==0&&loaded.ActivePasteMode==5&&loaded.Wrap("x").StartsWith("<math "),"structured mode survives restart with v1.0-safe settings");
            loaded.ActivePasteMode=2;
            check(!loaded.Verified(),"other modes remain unverified");
            File.WriteAllText(path,"{\"Version\":1,\"Zoom\":125}");
            loaded=Preferences.Load(path,out issue);
            check(issue=="" && loaded.Zoom==125 && loaded.PasteMode==0 && loaded.Enhance,"load legacy v0.4 preferences");
            File.WriteAllText(path,"{\"Mode\":2}");
            check(Preferences.Load(path,out issue).Mode==1,"never double requests without explicit opt-in");
            prefs.Mode=2;prefs.DoubleConfirmed=true;prefs.Save(path);
            check(Preferences.Load(path,out issue).Mode==2,"explicit high accuracy preference persists");
            File.Delete(path);
            settings=old;
        }
    }
}
