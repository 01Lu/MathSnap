using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace MathSnap
{
    internal static class UsageChecks
    {
        sealed class MockUsage : System.Net.Http.HttpMessageHandler
        {
            internal string Data;
            internal bool Truncate;
            protected override System.Threading.Tasks.Task<System.Net.Http.HttpResponseMessage> SendAsync(
                System.Net.Http.HttpRequestMessage request,System.Threading.CancellationToken cancel)
            {
                var json="{\"choices\":[{\"message\":{\"content\":\"x^2\"}}]"+(Data==null?"":",\"usage\":"+Data)+"}";
                if(Truncate)json=json.Replace("\"message\"","\"finish_reason\":\"length\",\"message\"");
                return System.Threading.Tasks.Task.FromResult(new System.Net.Http.HttpResponseMessage(
                    System.Net.HttpStatusCode.OK){Content=new System.Net.Http.StringContent(json)});
            }
        }

        static void CheckRequests(Action<bool,string> assert)
        {
            var mock=new MockUsage();
            var events=new List<UsageSample>();
            using(var client=new System.Net.Http.HttpClient(mock))
            {
                Func<Action<UsageSample>,string> send=add=>Vision.SendAsync(client,"https://example.invalid/v1","",
                    "view-id","only TeX",new byte[]{1},System.Threading.CancellationToken.None,3000,add).GetAwaiter().GetResult();
                mock.Data="{\"prompt_tokens\":27,\"completion_tokens\":18,\"total_tokens\":45}";
                assert(send(events.Add)=="x^2" && events.Count==1 && events[0].Total==45 && events[0].Model=="view-id",
                    "response count callback receives provider usage and model ID");
                mock.Truncate=true;
                bool rejected=false;
                try {send(events.Add);}catch(InvalidOperationException) {rejected=true;}
                assert(rejected && events.Count==2 && events[1].Total==45,"truncated responses count reported tokens but do not yield formulas");
                mock.Truncate=false;
                events.RemoveAt(1);
                mock.Data=null;
                assert(send(events.Add)=="x^2" && events.Count==2 && events[1].Total==null,
                    "missing usage counts a request without inventing tokens");
                assert(send(delegate{throw new IOException();})=="x^2","statistics failure never discards recognized text");
            }
        }

        internal static void Run(Action<bool,string> assert,string testDir)
        {
            CheckRequests(assert);
            string meter=UsageSample.Meter("vision","https://one.invalid/v1");
            assert(meter==UsageSample.Meter("vision","https://one.invalid/v1/chat/completions") &&
                meter!=UsageSample.Meter("vision","https://two.invalid/v1") &&
                meter!=UsageSample.Meter("vision","https://one.invalid/v2"),"separate provider rates for identical model IDs");
            assert(!UsageSample.Meter("vision","https://one.invalid/secret-route/v1").Contains("secret-route"),"custom API paths are not stored in usage records");
            string path=Path.Combine(testDir,Guid.NewGuid().ToString("N")+".test-usage");
            try
            {
                string model="test-private-model-id";
                var json=new JavaScriptSerializer();
                var storage=new UsageStore(path);
                var a=UsageSample.Read(model,json.DeserializeObject(
                    "{\"prompt_tokens\":100,\"completion_tokens\":30,\"prompt_cache_hit_tokens\":45,\"total_tokens\":130}"));
                assert(a.Input==100 && a.Output==30 && a.Cached==45 && a.Total==130,"DeepSeek input/output and cache usage");
                var b=UsageSample.Read(model,json.DeserializeObject(
                    "{\"input_tokens\":200,\"output_tokens\":50,\"input_tokens_details\":{\"cached_tokens\":5}}"));
                assert(b.Input==200 && b.Output==50 && b.Total==250 && b.Cached==5,"alternate usage keys, inferred total");
                var c=UsageSample.Read(model,json.DeserializeObject(
                    "{\"prompt_tokens\":10,\"completion_tokens\":1,\"prompt_tokens_details\":{\"cached_tokens\":11}}"));
                assert(c.Cached==null && c.Total==11,"reject impossible hit count");
                var empty=UsageSample.Read(model,null);
                assert(!empty.Total.HasValue&&!empty.Input.HasValue&&!empty.Output.HasValue,"usage unavailable remains unknown");
                var bad=UsageSample.Read(model,json.DeserializeObject("{\"input_tokens\":-1,\"output_tokens\":null}"));
                assert(!bad.Input.HasValue&&!bad.Total.HasValue,"malformed token counters");
                var zero=UsageSample.Read(model,json.DeserializeObject("{\"input_tokens\":0,\"output_tokens\":0}"));
                assert(zero.Total==0,"reported zero remains zero");
                var day=DateTime.Today;a.Day=b.Day=empty.Day=day;c.Day=day.AddDays(-1);
                storage.Record(a);storage.Record(b);storage.Record(c);storage.Record(empty);
                var state=storage.Snapshot();
                var row=state.Days.First(x=>x.Day==UsageStore.DayKey(day));
                assert(state.Days.Count==2 && row.Calls==3 && row.Reported==2 && row.Total==380 && row.Cached==50 &&
                    row.Input==300 && row.Output==80,"aggregate one bucket per model per day, partial reporting");
                assert(state.Prices.Count==0,"no fabricated model pricing");
                var rate=new UsageRate{Input=2m,Output=8m,Cache=0.5m};
                assert(rate.Price(row)==0.001165m,"cached input priced once");
                assert(storage.SetPrice(model,rate),"save model-specific estimate");
                assert(!storage.SetPrice(model,new UsageRate{Input=-1}),"reject negative price");
                var reloaded=new UsageStore(path);
                assert(reloaded.Warning=="" && reloaded.Snapshot().Prices[model].Price(row)==0.001165m
                    && reloaded.Snapshot().Days.Count==2,"usage and pricing persisted");
                assert(!Encoding.UTF8.GetString(File.ReadAllBytes(path)).Contains(model),"encrypted counters");
                assert(reloaded.Clear() && new UsageStore(path).Snapshot().Days.Count==0 &&
                    new UsageStore(path).Snapshot().Prices.ContainsKey(model),"clear usage keeps pricing");
                assert(!storage.Clear(),"cannot overwrite a more recent on-disk version");
                var corrupt=new byte[]{1,2,3};File.WriteAllBytes(path,corrupt);
                var damaged=new UsageStore(path);damaged.Record(a);
                assert(damaged.Warning.Length>0&&File.ReadAllBytes(path).SequenceEqual(corrupt),"protect invalid usage file");
            }
            finally {if(File.Exists(path))File.Delete(path);}
        }
    }
}

