using System;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using System.Security.Cryptography;
using System.Linq;

class Setup
{
    static void Extract(string name,string root)
    {
        string target=Path.Combine(root,name);
        using(var input=Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
        using(var output=new FileStream(target,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            input.CopyTo(output);
        using(var input=Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
        using(var output=File.OpenRead(target))
        using(var sha=SHA256.Create())
            if(!sha.ComputeHash(input).SequenceEqual(sha.ComputeHash(output)))throw new IOException();
    }
    static void Install(string path)
    {
        if(Directory.Exists(path)||File.Exists(path))throw new IOException("目录已存在，请选择另一个父目录。");
        Directory.CreateDirectory(path);
        Extract("MathSnap.exe",path);
        Extract("使用说明.md",path);
        Directory.CreateDirectory(Path.Combine(path,"Data"));
        Directory.CreateDirectory(Path.Combine(path,"Backup"));
        Directory.CreateDirectory(Path.Combine(path,"截图"));
    }
    [STAThread]
    static int Main(string[] args)
    {
        bool test=args.Length==1 && args[0]=="--test-local";
        try {
            string folder=AppDomain.CurrentDomain.BaseDirectory;
            if(test){
                string dest=Path.Combine(folder,"install-test-"+Guid.NewGuid().ToString("N"));
                Install(dest);
                try{Install(dest);return 2;}catch(IOException){}
                return 0;
            }
            Application.EnableVisualStyles();
            using(var picker=new FolderBrowserDialog()){
                picker.Description="MathSnap 1.1.2 · 请选择可写的父目录。将在其中新建 MathSnap 文件夹，已有文件不会被覆盖。";
                picker.SelectedPath=folder;
                if(picker.ShowDialog()!=DialogResult.OK)return 0;
                folder=Path.Combine(picker.SelectedPath,"MathSnap");
                Install(folder);
            }
            MessageBox.Show("安装完成。请双击以下程序启动：\n"+Path.Combine(folder,"MathSnap.exe")+"\n\n本地安装，不修改系统设置。","MathSnap 1.1.2");
            return 0;
        }catch(Exception e){if(!test)MessageBox.Show(e.Message,"安装未完成");return 1;}
    }
}
