using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;

namespace MathSnap
{
    internal static class Vault
    {
        internal static void Start(string data)
        {
            if(!Directory.Exists(data) && Directory.GetDirectories(Path.GetDirectoryName(data),"Data.restore-*").Length>0)
                throw new IOException("上次恢复可能被中断。请先核对 Backup 与 Data.restore-* 文件夹，找回 Data 后再启动。");
            Ensure(data);
        }
        internal static void Ensure(string path)
        {
            Directory.CreateDirectory(path);
            Check(path);
        }
        static void Check(string path)
        {
            if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException("不支持目录链接。");
        }
        static string Digest(string file)
        {
            Check(file);
            using(var f=File.OpenRead(file))using(var hash=SHA256.Create())
                return Convert.ToBase64String(hash.ComputeHash(f));
        }
        static string[] Files(string path)
        {
            Check(path);
            var files=Directory.GetFiles(path).Select(x=>Path.GetFileName(x)).Where(x=>x!="manifest.txt").ToList();
            if(files.Any(n=>!new[]{"usage.dat","models.dat","preferences.json","hotkeys.ini","welcome.done"}.Contains(n)))throw new IOException("数据目录有未知文件。");
            foreach(var folder in Directory.GetDirectories(path)){
                Check(folder);
                if(Path.GetFileName(folder)!="history" || Directory.GetDirectories(folder).Length!=0)throw new IOException();
                foreach(string item in Directory.GetFiles(folder)){
                    var name=Path.GetFileName(item);
                    if(!Regex.IsMatch(name,@"^ms4-[0-9a-f]{32}\.(pic|meta)$"))throw new IOException();
                    files.Add(Path.Combine("history",name));
                }
            }
            return files.OrderBy(x=>x,StringComparer.Ordinal).ToArray();
        }
        static string[] List(string path)
        {
            return Files(path).Select(name=>Digest(Path.Combine(path,name))+" "+name).ToArray();
        }
        static void Clone(string source,string target)
        {
            if(Directory.Exists(target))throw new IOException();
            Ensure(target);
            foreach(var name in Files(source)){
                string from=Path.Combine(source,name),to=Path.Combine(target,name);
                Check(from);Ensure(Path.GetDirectoryName(to));
                File.Copy(from,to,false);
            }
            if(!List(source).SequenceEqual(List(target)))throw new IOException("复制校验失败。");
        }
        internal static string Save(string data,string backups)
        {
            Ensure(backups);
            var name=DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,6);
            var path=Path.Combine(backups,name);
            Clone(data,path);
            File.WriteAllLines(Path.Combine(path,"manifest.txt"),List(path));
            return name;
        }
        internal static string[] Names(string backups)
        {
            if(!Directory.Exists(backups))return new string[0];
            Check(backups);
            return Directory.GetDirectories(backups).Select(x=>Path.GetFileName(x))
                .Where(x=>Regex.IsMatch(x,@"^\d{8}-\d{6}-[a-f0-9]{6}$") && File.Exists(Path.Combine(backups,x,"manifest.txt")))
                .OrderByDescending(x=>x).ToArray();
        }
        internal static void Restore(string data,string backups,string name)
        {
            if(!Names(backups).Contains(name))throw new IOException();
            var path=Path.Combine(backups,name);Check(path);
            var manifest=Path.Combine(path,"manifest.txt");Check(manifest);
            var expected=File.ReadAllLines(manifest);
            if(!expected.SequenceEqual(List(path)))throw new IOException("备份已更改。");
            var stage=data+".restore-"+Guid.NewGuid().ToString("N");
            Clone(path,stage);
            if(!expected.SequenceEqual(List(stage)))throw new IOException();
            var previous=Path.Combine(backups,DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,6));
            var original=List(data);
            Directory.Move(data,previous);
            try {
                File.WriteAllLines(Path.Combine(previous,"manifest.txt"),original);
                Directory.Move(stage,data);
            } catch {Directory.Move(previous,data);throw;}
        }
    }
    internal sealed partial class Desktop
    {
        void BackupPanel()
        {
            string backups=Path.Combine(Program.Root,"Backup");
            var save=Btn("立即备份",delegate{
                if(pending!=null||configOpen)return;
                try{FlushEdit();string name=Vault.Save(Program.Data,backups);Draw();Notice("备份完成 · "+name);}
                catch{Notice("备份未完成，请检查磁盘空间、文件权限及数据目录。",true);}
            },null,"link");
            save.IsEnabled=pending==null;
            body.Children.Add(PrefPanel(PreferenceRow("本机备份","包含模型、设置、用量与加密历史。请保管好 Backup 文件夹。导出的 PNG 另行保留。",save)));
            string[] names;
            try{names=Vault.Names(backups);}catch{Info("无法读取备份目录。",true);return;}
            if(names.Length==0)return;
            int index=0;
            var list=Choice("选择备份",names,0,i=>index=i,235);
            var restore=Btn("恢复并退出",delegate{
                if(pending!=null || !Ask("恢复备份","要恢复 "+names[index]+" 吗？当前数据将保留为备份。完成后程序退出，请重新运行。仅使用本账户可信的备份。"))return;
                try{FlushEdit();Vault.Restore(Program.Data,backups,names[index]);}
                catch{Notice("恢复失败，请检查备份完整性及数据目录权限。",true);return;}
                Exit();
            },null,"link");
            restore.IsEnabled=pending==null;
            body.Children.Add(PrefPanel(PreferenceRow("恢复备份","恢复前会保留当前数据。",Row(list,Space(6),restore))));
        }
    }
}
