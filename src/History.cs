using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace MathSnap
{
    // Images are immutable. Only the small metadata file changes on edits or starring.
    internal sealed class HistoryStore
    {
        const int MaxItems = 100;
        const long MaxPixelsBytes = 256L * 1024 * 1024;
        const int MaxMeta = 1024 * 1024, MaxImage = 220 * 1024 * 1024;
        static readonly Regex RecordName = new Regex(@"\Ams4-([0-9a-f]{32})\.meta\z");
        readonly string directory;
        readonly JavaScriptSerializer serializer = new JavaScriptSerializer { MaxJsonLength = MaxMeta, RecursionLimit = 8 };
        internal string Warning { get; private set; }

        sealed class Entry
        {
            public int Version;
            public string Id, Title, Origin, Latex, Model, Error, ImageHash;
            public long Stamp;
            public long? DurationMs;
            public string Alternative;
            public int Width, Height;
            public bool Favorite;
        }

        internal HistoryStore(string directory)
        {
            this.directory = Path.GetFullPath(directory);
            Warning = "";
        }

        static bool Exists(string path, bool folder)
        {
            FileAttributes flags;
            try { flags = File.GetAttributes(path); }
            catch (FileNotFoundException) { return false; }
            catch (DirectoryNotFoundException) { return false; }
            if ((flags & FileAttributes.ReparsePoint) != 0 || ((flags & FileAttributes.Directory) != 0) != folder)
                throw new IOException();
            return true;
        }

        bool Folder(bool create)
        {
            // Stop at the portable app's root. Do not inspect or follow paths
            // through a junction, including one at a missing folder's parent.
            string root = Path.GetFullPath(Program.Root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (!directory.StartsWith(root,StringComparison.OrdinalIgnoreCase) || directory.Length == root.Length)
                throw new IOException();
            var ancestors = new Stack<string>();
            for (var d = new DirectoryInfo(directory); d != null && d.FullName.StartsWith(root,StringComparison.OrdinalIgnoreCase); d = d.Parent)
                ancestors.Push(d.FullName);
            Exists(root, true);
            while (ancestors.Count > 0) Exists(ancestors.Pop(), true);
            if (create) Directory.CreateDirectory(directory);
            return Exists(directory, true);
        }

        string FileFor(string id, bool image)
        {
            Guid value;
            if (!Guid.TryParseExact(id, "N", out value) || value.ToString("N") != id)
                throw new InvalidDataException();
            return Path.Combine(directory, "ms4-" + id + (image ? ".pic" : ".meta"));
        }

        static byte[] Salt(string path)
        {
            return Encoding.UTF8.GetBytes("MathSnap.History.v1/" + Path.GetFileName(path));
        }
        static byte[] Read(string path, int limit)
        {
            if (!Exists(path,false)) throw new FileNotFoundException();
            using (var f = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                if (f.Length < 1 || f.Length > limit) throw new InvalidDataException();
                using (var reader = new BinaryReader(f)) return reader.ReadBytes((int)f.Length);
            }
        }

        static byte[] Seal(string path, byte[] data, int limit)
        {
            try
            {
                byte[] enc = ProtectedData.Protect(data, Salt(path), DataProtectionScope.CurrentUser);
                if (enc.Length > limit) throw new InvalidDataException();
                return enc;
            }
            finally { Array.Clear(data,0,data.Length); }
        }
        static string Hash(byte[] bytes)
        {
            using (var h = SHA256.Create()) return Convert.ToBase64String(h.ComputeHash(bytes));
        }

        static void Write(string path, byte[] bytes, bool replace)
        {
            string tmp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            bool created = false;
            try
            {
                using (var f = new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                {
                    created = true;
                    f.Write(bytes,0,bytes.Length);
                    f.Flush(true);
                }
                if (replace && Exists(path,false)) File.Replace(tmp,path,null);
                else File.Move(tmp,path);
                created = false;
            }
            finally
            {
                if (created && Exists(tmp,false)) File.Delete(tmp);
            }
        }

        Entry Metadata(string id)
        {
            var file = FileFor(id,false);
            var data = ProtectedData.Unprotect(Read(file,MaxMeta),Salt(file),DataProtectionScope.CurrentUser);
            try
            {
                var e = serializer.Deserialize<Entry>(Encoding.UTF8.GetString(data));
                if (e == null || e.Version != 1 || e.Id != id || string.IsNullOrEmpty(e.ImageHash) ||
                    e.Stamp < 0 || e.Stamp > DateTime.MaxValue.Ticks)
                    throw new InvalidDataException();
                Pictures.CheckSize(e.Width,e.Height);
                return e;
            }
            finally { Array.Clear(data,0,data.Length); }
        }

        IEnumerable<string> Ids()
        {
            foreach (string path in Directory.GetFiles(directory, "ms4-*.meta", SearchOption.TopDirectoryOnly))
            {
                var match = RecordName.Match(Path.GetFileName(path));
                if (match.Success) yield return match.Groups[1].Value;
            }
        }

        Shot Restore(Entry e)
        {
            var path = FileFor(e.Id,true);
            var encrypted = Read(path,MaxImage);
            if (Hash(encrypted) != e.ImageHash) throw new InvalidDataException();
            var data = ProtectedData.Unprotect(encrypted,Salt(path),DataProtectionScope.CurrentUser);
            try
            {
                using (var stream = new MemoryStream(data,false))
                {
                    var image = Pictures.Decode(stream);
                    if (image.PixelWidth != e.Width || image.PixelHeight != e.Height) throw new InvalidDataException();
                    return new Shot(image,e.Origin??"",e.Id,new DateTime(e.Stamp,DateTimeKind.Utc).ToLocalTime()) {
                        Alternative=e.Alternative??"",DurationMs=e.DurationMs,Latex=e.Latex??"", Title=e.Title??"", Error=e.Error??"", Favorite=e.Favorite, ModelName=e.Model??""
                    };
                }
            }
            finally { Array.Clear(data,0,data.Length); }
        }

        internal List<Shot> Load()
        {
            Warning = "";
            var rows = new List<Shot>();
            try
            {
                if (!Folder(false)) return rows;
                var entries = new List<Entry>();
                int failed = 0;
                foreach (var id in Ids())
                {
                    try { entries.Add(Metadata(id)); }
                    catch (Exception) { failed++; }
                }
                // Check the pixel budget before decoding. Load newest first, then
                // favorites and other records. Preserve any unreadable files.
                long bytes = 0;
                var sorted = entries.OrderByDescending(x=>x.Stamp).ToList();
                foreach (var entry in sorted.Take(1).Concat(sorted.Skip(1).OrderByDescending(x=>x.Favorite)))
                {
                    long cost = (long)entry.Width * entry.Height * 4;
                    if (rows.Count >= MaxItems || bytes + cost > MaxPixelsBytes) continue;
                    try { rows.Add(Restore(entry)); bytes+=cost; }
                    catch (Exception) { failed++; }
                }
                if (failed>0) Warning = "有 " + failed + " 条记录无法解密或已损坏，已跳过并保留原文件。";
            }
            catch (Exception) { Warning = "无法读取历史目录，请检查文件夹及访问权限。"; }
            return rows.OrderByDescending(s=>s.Created).ToList();
        }

        internal void Save(Shot item)
        {
            Warning = "";
            try
            {
                if (!Folder(true)) throw new IOException();
                Pictures.CheckSize(item.Image.PixelWidth,item.Image.PixelHeight);
                var meta = FileFor(item.Id,false);
                var image = FileFor(item.Id,true);
                bool update = Exists(meta,false);
                var e = update ? Metadata(item.Id) : new Entry {
                    Version = 1, Id = item.Id, Stamp = item.Created.ToUniversalTime().Ticks,
                    Width = item.Image.PixelWidth, Height = item.Image.PixelHeight
                };
                e.Alternative=item.Alternative;e.DurationMs=item.DurationMs;e.Title=item.Title; e.Origin=item.Origin; e.Latex=item.Latex;
                e.Favorite=item.Favorite; e.Error=item.Error; e.Model=item.ModelName;
                if (Exists(image,false) != update) throw new InvalidDataException();
                byte[] png = null;
                if (!update)
                {
                    using (var stream = new MemoryStream())
                    {
                        Pictures.WritePng(item.Image,stream);
                        png=Seal(image,stream.ToArray(),MaxImage);
                    }
                    e.ImageHash=Hash(png);
                }
                var data=Seal(meta,Encoding.UTF8.GetBytes(serializer.Serialize(e)),MaxMeta);
                if (!update) Write(image,png,false);
                try { Write(meta,data,update); }
                catch
                {
                    if (!update && !Exists(meta,false) && Hash(Read(image,MaxImage))==e.ImageHash)
                        File.Delete(image);
                    throw;
                }
            }
            catch (Exception) { Warning="未能保存本次历史记录，请检查磁盘空间、文件权限或 Windows 账户。"; }
        }

        void Remove(string id)
        {
            var meta=FileFor(id,false);
            if (!Exists(meta,false)) return;
            var e=Metadata(id);
            var image=FileFor(id,true);
            if (Exists(image,false))
            {
                // The encrypted metadata authenticates the image digest. A matching
                // filename alone is not permission to remove a replaced file.
                if (Hash(Read(image,MaxImage))!=e.ImageHash) throw new InvalidDataException();
                File.Delete(image);
            }
            if (Exists(meta,false)) File.Delete(meta);
        }
        internal void Delete(Shot item)
        {
            Warning="";
            try { if (Folder(false)) Remove(item.Id); }
            catch (Exception) { Warning="无法删除磁盘中的记录，请检查文件是否损坏或正在使用。"; }
        }
        internal void Clear()
        {
            Warning="";
            try
            {
                if (!Folder(false)) return;
                foreach (var id in Ids())
                {
                    try { Remove(id); }
                    catch (Exception) { Warning="部分历史文件无法验证或正在使用，已保留这些文件。"; }
                }
            }
            catch (Exception) { Warning="无法清空历史记录，请检查目录及访问权限。"; }
        }

        // Newest first. Always retain the newest shot, even when older ones are pinned.
        internal static List<Shot> Trim(List<Shot> recent)
        {
            var removed=new List<Shot>();
            long cost=recent.Sum(x=>x.Cost);
            while (recent.Count>1 && (recent.Count>MaxItems || cost>MaxPixelsBytes))
            {
                int i=recent.FindLastIndex(x=>!x.Favorite);
                if (i<1) i=recent.Count-1;
                var shot=recent[i];
                cost-=shot.Cost;
                removed.Add(shot);
                recent.RemoveAt(i);
            }
            return removed;
        }
    }
}
