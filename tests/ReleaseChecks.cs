using System;
using System.IO;
using System.Linq;
namespace MathSnap
{
    static class ReleaseChecks
    {
        internal static void Run(Action<bool,string> check,string dir)
        {
            string data=Path.Combine(dir,"Data"),backup=Path.Combine(dir,"Backup");
            Vault.Ensure(data);
            var path=Path.Combine(data,"preferences.json");
            new Preferences{StartHidden=true}.Save(path);
            var store=new HistoryStore(Path.Combine(data,"history"));
            store.Save(new Shot(Desktop.TestImage(),"release"){Latex="a+b",Favorite=true});
            var row=store.Load().Single();
            MathPreview.Thumbnail(row);
            var cached=row.Thumb;
            MathPreview.Thumbnail(row);
            check(cached==row.Thumb && cached.IsFrozen,"frozen thumbnail reused");
            row.Latex="c+d";MathPreview.Thumbnail(row);
            check(cached!=row.Thumb,"thumbnail refreshed after edit");
            string name=Vault.Save(data,backup);
            check(Vault.Names(backup).Single()==name,"backup created");
            new Preferences().Save(path);
            Vault.Restore(data,backup,name);
            string issue;
            check(Preferences.Load(path,out issue).StartHidden && store.Load().Single().Favorite,"restore encrypted history and launch option");
            var old=Vault.Names(backup).Single(x=>x!=name);
            check(!Preferences.Load(Path.Combine(backup,old,"preferences.json"),out issue).StartHidden,"rollback snapshot retained");
            File.AppendAllText(Path.Combine(backup,name,"preferences.json"),"bad");
            bool blocked=false;try{Vault.Restore(data,backup,name);}catch(IOException){blocked=true;}
            check(blocked && Preferences.Load(path,out issue).StartHidden,"corrupt backup blocked before touching live data");
            Vault.Restore(data,backup,old);
            check(!Preferences.Load(path,out issue).StartHidden,"rollback snapshot usable");
            for(int i=0;i<100;i++)if(Formula.ForMathType(@"\frac{a}{b}")!=@"\frac{a}{b}")throw new Exception();
            check(true,"100 local formula conversions");
        }
    }
}
