using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MathSnap
{
    internal static class HistoryChecks
    {
        static Shot Create(BitmapSource image, DateTime time)
        {
            return new Shot(image,"内置测试图",Guid.NewGuid().ToString("N"),time)
            {
                Title="History_Private_Title_42",
                Latex=@"x=\frac{42}{y}",
                ModelName="history-model-private"
            };
        }

        internal static void Run(Action<bool,string> assert, string testDir)
        {
            string folder=Path.Combine(testDir,"history-check-"+Guid.NewGuid().ToString("N"));
            var store=new HistoryStore(folder);
            assert(store.Load().Count==0 && store.Warning=="" && !Directory.Exists(folder),"history starts empty without creating storage");

            var bytes=new byte[] { 15,28,185,255, 25,36,191,255, 0,26,210,255, 188,111,2,255 };
            var image=BitmapSource.Create(2,2,96,96,PixelFormats.Bgra32,null,bytes,8);
            image.Freeze();
            var old=Create(image,DateTime.Now.AddMinutes(-3));
            var fresh=Create(image,DateTime.Now);
            string stem=Path.Combine(folder,"ms4-"+old.Id);
            string newer=Path.Combine(folder,"ms4-"+fresh.Id);
            string sentinel=Path.Combine(folder,"user-note.txt");
            string bad=Path.Combine(folder,"ms4-"+Guid.NewGuid().ToString("N"));
            store.Save(old);
            assert(store.Warning=="" && File.Exists(stem+".meta") && File.Exists(stem+".pic"),"encrypted metadata and image written");
            var pic=File.ReadAllBytes(stem+".pic");
            var meta=File.ReadAllBytes(stem+".meta");
            string text=Encoding.UTF8.GetString(meta);
            assert(!text.Contains(old.Title) && !text.Contains(old.ModelName) && !text.Contains(old.Id) &&
                !pic.Take(8).SequenceEqual(new byte[] {137,80,78,71,13,10,26,10}),"no plaintext formula metadata or PNG");
            old.Title="历史检索 · 高斯积分";
            old.Latex=@"\int_{-\infty}^{+\infty} e^{-x^2}\,dx = \sqrt{\pi}";
            old.Favorite=true;
            old.Error="测试备注";
            store.Save(old);
            assert(store.Warning=="" && !meta.SequenceEqual(File.ReadAllBytes(stem+".meta")) &&
                pic.SequenceEqual(File.ReadAllBytes(stem+".pic")) && Directory.GetFiles(folder,"*.tmp").Length==0,"edits change only metadata");
            store.Save(fresh);
            store=new HistoryStore(folder);
            var rows=store.Load();
            assert(store.Warning=="" && rows.Count==2 && rows[0].Id==fresh.Id &&
                rows[1].Id==old.Id && rows[1].Title==old.Title && rows[1].Favorite &&
                rows[1].Origin==old.Origin && rows[1].Created==old.Created &&
                rows[1].Latex==old.Latex && rows[1].Error==old.Error && rows[1].ModelName==old.ModelName,
                "history survives restart in newest-first order with edits and stars");
            var restored=new byte[bytes.Length];
            rows[1].Image.CopyPixels(restored,8,0);
            assert(rows[1].Image.IsFrozen && bytes.SequenceEqual(restored),"restored pixels independent of encrypted file");
            store.Delete(fresh);
            assert(store.Warning=="" && !File.Exists(newer+".pic") && !File.Exists(newer+".meta") &&
                store.Load().Single().Id==old.Id,"delete affects only selected history entry");
            store.Save(fresh);

            // Ambiguous or damaged files must be left alone, including files named like records.
            using(var f=File.Open(sentinel,FileMode.CreateNew))f.WriteByte(61);
            using(var f=File.Open(bad+".meta",FileMode.CreateNew))f.WriteByte(62);
            using(var f=File.Open(bad+".pic",FileMode.CreateNew))f.WriteByte(63);
            using(var f=File.Open(newer+".pic",FileMode.Append))f.WriteByte(64);
            store.Delete(new Shot(image,"test","../user-note.txt",DateTime.Now));
            assert(store.Warning!="" && File.Exists(sentinel),"reject non-GUID history id");
            rows=store.Load();
            assert(rows.Count==1 && rows[0].Id==old.Id && store.Warning!="","skip tampered image and unreadable record");
            store.Delete(fresh);
            assert(store.Warning!="" && File.Exists(newer+".pic") && File.Exists(newer+".meta"),"mismatched image protected from deletion");
            store.Clear();
            assert(store.Warning!="" && !File.Exists(stem+".meta") && !File.Exists(stem+".pic") &&
                File.Exists(newer+".pic") && File.Exists(newer+".meta") && File.ReadAllBytes(sentinel).Single()==61 &&
                File.ReadAllBytes(bad+".meta").Single()==62 && File.ReadAllBytes(bad+".pic").Single()==63,
                "clear removes only authenticated history files");
            foreach(string ownTestFile in new[]{newer+".pic",newer+".meta",sentinel,bad+".meta",bad+".pic"})
                File.Delete(ownTestFile);
            store.Save(old);
            store.Clear();
            assert(store.Warning=="" && store.Load().Count==0 && !Directory.EnumerateFileSystemEntries(folder).Any(),"authenticated history can be cleared");
            Directory.Delete(folder,false);

            var candidates=Enumerable.Range(0,102).Select(i=>Create(image,DateTime.Now.AddMinutes(-i))).ToList();
            var first=candidates[0];
            var last=candidates.Last();
            last.Favorite=true;
            var evicted=HistoryStore.Trim(candidates);
            assert(candidates.Count==100 && evicted.Count==2 && !evicted.Any(x=>x.Favorite) &&
                candidates[0]==first && candidates.Last()==last,"capacity evicts oldest non-favorites first");
            candidates.ForEach(x=>x.Favorite=true);
            candidates.Insert(0,fresh);
            assert(HistoryStore.Trim(candidates).Single()==last && candidates.First()==fresh,"always retain newest even with all favorites");

            // Share a single bitmap to exercise the pixel budget without allocating 256 MiB.
            var shared=new WriteableBitmap(1024,1024,96,96,PixelFormats.Bgra32,null);
            shared.Freeze();
            var many=Enumerable.Range(0,65).Select(i=>Create(shared,DateTime.Now.AddSeconds(-i))).ToList();
            assert(HistoryStore.Trim(many).Count==1 && many.Count==64 && many.Sum(r=>r.Cost)==256L*1024*1024,"history pixel budget");
        }
    }
}
