using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace MathSnap
{
    internal sealed class UsageSample
    {
        internal string Model;
        internal DateTime Day;
        internal long? Input, Output, Cached, Total;

        // Keep identical model IDs from different services on separate rates.
        // Do not store credentials, prompts or user-defined API paths.
        internal static string Meter(string model,string baseUrl)
        {
            var uri=Vision.Endpoint(baseUrl);
            string suffix=uri.Authority;
            string route=uri.AbsolutePath;
            if(uri.Scheme=="http")suffix="http://"+suffix;
            if(route=="/v1/chat/completions")suffix+="/v1";
            else if(route!="/chat/completions")
            {
                using(var sha=SHA256.Create())
                    suffix+=" #"+BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(route)),0,5).Replace("-","");
            }
            return model.Trim()+" · "+suffix;
        }

        private static object Get(object data, string field)
        {
            var dict=data as IDictionary;
            return dict!=null && dict.Contains(field)?dict[field]:null;
        }

        private static long? Count(object data, string field)
        {
            var raw=Get(data,field);
            long value;
            if(raw!=null && long.TryParse(Convert.ToString(raw,CultureInfo.InvariantCulture),
                NumberStyles.None,CultureInfo.InvariantCulture,out value) && value>=0 && value<=1000000000L)
                return value;
            return null;
        }

        internal static UsageSample Read(string id,object data)
        {
            var s=new UsageSample{Model=id,Day=DateTime.Today};
            s.Input=Count(data,"prompt_tokens")??Count(data,"input_tokens");
            s.Output=Count(data,"completion_tokens")??Count(data,"output_tokens");
            s.Total=Count(data,"total_tokens")??(s.Input+s.Output);
            s.Cached=Count(data,"prompt_cache_hit_tokens")
                ??Count(Get(data,"prompt_tokens_details"),"cached_tokens")
                ??Count(Get(data,"input_tokens_details"),"cached_tokens");
            if(!s.Input.HasValue || s.Cached>s.Input)s.Cached=null;
            return s;
        }
    }

    // Only per-model daily counters are stored. Missing data must stay distinguishable
    // from a response that reports a real zero.
    internal sealed class UsageDay
    {
        public string Model,Day;
        public long Calls,Total,Reported,Split,Input,Output,Cached;
        internal void Add(UsageSample s)
        {
            Calls++;
            if(s.Total.HasValue){Total+=s.Total.Value;Reported++;}
            if(s.Input.HasValue && s.Output.HasValue)
            {
                Split++;
                Input+=s.Input.Value;Output+=s.Output.Value;
                Cached+=s.Cached??0;
            }
        }
        internal UsageDay Copy(){return (UsageDay)MemberwiseClone();}
    }

    internal sealed class UsageRate
    {
        public decimal Input, Output;
        public decimal? Cache;
        internal bool Valid()
        {
            return Input>=0 && Input<=1000000 && Output>=0 && Output<=1000000 &&
                (!Cache.HasValue || Cache.Value>=0 && Cache.Value<=1000000);
        }
        internal decimal Price(UsageDay d)
        {
            return ((d.Input-d.Cached)*Input+d.Cached*(Cache??Input)+d.Output*Output)/1000000m;
        }
    }

    internal sealed class UsageData
    {
        public int Version=1;
        public List<UsageDay> Days=new List<UsageDay>();
        public Dictionary<string,UsageRate> Prices=new Dictionary<string,UsageRate>();
    }

    internal sealed class UsageStore
    {
        const int MaxBytes=8*1024*1024;
        static readonly byte[] entropy=Encoding.UTF8.GetBytes("MathSnap.Usage.v1");
        readonly object gate=new object();
        readonly string file;
        UsageData data=new UsageData();
        byte[] original;
        internal string Warning {get;private set;}

        internal static string DayKey(DateTime date){return date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);}
        static bool ValidId(string id)
        {
            return !String.IsNullOrWhiteSpace(id) && id.Length<=512 && !id.Any(char.IsControl);
        }
        static void Validate(UsageData x)
        {
            if(x==null || x.Version!=1 || x.Days==null || x.Prices==null ||
                x.Prices.Any(p=>!ValidId(p.Key)||p.Value==null||!p.Value.Valid()))throw new InvalidDataException();
            DateTime ignored;
            foreach(var b in x.Days)
                if(b==null || !ValidId(b.Model) || !DateTime.TryParseExact(b.Day,"yyyy-MM-dd",CultureInfo.InvariantCulture,
                        DateTimeStyles.None,out ignored) || b.Calls<=0 || b.Reported<0 || b.Split<0 ||
                    b.Reported>b.Calls || b.Split>b.Reported || b.Input<0 || b.Output<0 || b.Total<0 ||
                    b.Cached<0 || b.Cached>b.Input)throw new InvalidDataException();
        }
        byte[] Read()
        {
            var f=new FileInfo(file);
            if(!f.Exists || (f.Attributes&FileAttributes.ReparsePoint)!=0 || f.Length<1 || f.Length>MaxBytes)
                throw new InvalidDataException();
            return File.ReadAllBytes(file);
        }
        static JavaScriptSerializer Serializer()
        {
            return new JavaScriptSerializer{MaxJsonLength=MaxBytes,RecursionLimit=12};
        }
        internal UsageStore(string path)
        {
            Warning="";
            file=path;
            if(file==null || !File.Exists(file) && !Directory.Exists(file))return;
            try
            {
                byte[] saved=Read();
                byte[] plain=ProtectedData.Unprotect(saved,entropy,DataProtectionScope.CurrentUser);
                var decoded=Serializer().Deserialize<UsageData>(Encoding.UTF8.GetString(plain));
                Validate(decoded);
                original=saved;
                data=decoded;
            }
            catch(Exception)
            {
                Warning="未能读取 usage.dat，已保留原文件。新统计暂存于本次运行。";
            }
        }

        bool Commit()
        {
            if(file==null)return true; // In-memory test store.
            string temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
            bool created=false;
            try
            {
                byte[] bytes=ProtectedData.Protect(Encoding.UTF8.GetBytes(Serializer().Serialize(data)),
                    entropy,DataProtectionScope.CurrentUser);
                if(bytes.Length>MaxBytes)throw new IOException();
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                {
                    created=true;
                    f.Write(bytes,0,bytes.Length);f.Flush(true);
                }
                if(File.Exists(file))
                {
                    if(original==null || !Read().SequenceEqual(original))throw new IOException();
                    File.Replace(temp,file,null);
                }
                else File.Move(temp,file);
                created=false;
                original=bytes;
                Warning="";
                return true;
            }
            catch(Exception)
            {
                Warning="统计文件写入失败，原文件已保留。新增用量暂存于本次运行，请检查目录权限或配置文件。";
                return false;
            }
            finally
            {
                if(created)try{File.Delete(temp);}catch(IOException){}catch(UnauthorizedAccessException){}
            }
        }
        internal void Record(UsageSample sample)
        {
            if(sample==null || !ValidId(sample.Model))return;
            string day=DayKey(sample.Day);
            lock(gate)
            {
                var bucket=data.Days.Find(x=>x.Model==sample.Model && x.Day==day);
                if(bucket==null)data.Days.Add(bucket=new UsageDay{Day=day,Model=sample.Model});
                bucket.Add(sample);
                Commit();
            }
        }
        internal UsageData Snapshot()
        {
            lock(gate)return new UsageData{Days=data.Days.Select(x=>x.Copy()).ToList(),
                Prices=data.Prices.ToDictionary(p=>p.Key,p=>new UsageRate{Input=p.Value.Input,Output=p.Value.Output,Cache=p.Value.Cache})};
        }
        internal bool SetPrice(string model,UsageRate price)
        {
            if(!ValidId(model) || price!=null && !price.Valid())return false;
            lock(gate)
            {
                var previous=data.Prices;
                data.Prices=new Dictionary<string,UsageRate>(previous);
                if(price==null)data.Prices.Remove(model);
                else data.Prices[model]=new UsageRate{Input=price.Input,Output=price.Output,Cache=price.Cache};
                if(Commit())return true;
                data.Prices=previous;
                return false;
            }
        }
        internal bool Clear()
        {
            lock(gate)
            {
                var previous=data.Days;data.Days=new List<UsageDay>();
                if(Commit())return true;
                data.Days=previous;
                return false;
            }
        }
    }
}
