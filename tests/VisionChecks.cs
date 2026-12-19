using System;
using System.Collections;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace MathSnap
{
    // The injected transport is entirely in memory, including error and timeout tests.
    internal static class VisionChecks
    {
        const string Official="https://api.deepseek.com";
        const string Secret="sk-not-a-real-credential";
        const string Prompt="请只输出 LaTeX，不要计算。";
        static readonly byte[] Image=Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO6deuoAAAAASUVORK5CYII=");

        sealed class Transport : HttpMessageHandler
        {
            public int Count;
            public HttpStatusCode Code=HttpStatusCode.OK;
            public string Json="{\"choices\":[{\"finish_reason\":\"stop\",\"message\":{\"reasoning_content\":\"hidden\",\"content\":\"\\\\frac{1}{2}\"}}]}";
            public Dictionary<string,object> Body;
            public string Url, Auth;
            public bool Stall;
            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage r,CancellationToken token)
            {
                Count++;
                Url = r.RequestUri.AbsoluteUri;
                Auth = r.Headers.Authorization==null ? null : r.Headers.Authorization.ToString();
                Body = new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(
                    await r.Content.ReadAsStringAsync().ConfigureAwait(false));
                if(Stall) await Task.Delay(Timeout.Infinite,token).ConfigureAwait(false);
                return new HttpResponseMessage(Code) { Content=new StringContent(Json, Encoding.UTF8, "application/json") };
            }
        }

        static string Submit(HttpClient client, string url=Official, string key=Secret, int time=3000)
        {
            return Vision.SendAsync(client,url,key,url==Official?"deepseek-flash":"custom-vl",
                Prompt,Image,CancellationToken.None,time).GetAwaiter().GetResult();
        }

        static bool Reject(Action request,string fragment="")
        {
            try { request(); return false; }
            catch(InvalidOperationException ex) { return ex.Message.Contains(fragment) && !ex.Message.Contains(Secret); }
        }

        static IDictionary ImagePart(IDictionary root)
        {
            var msg=(IDictionary)((IList)root["messages"])[0];
            var pair=(IList)msg["content"];
            if ((string)msg["role"]!="user" || (string)((IDictionary)pair[0])["text"]!=Prompt ||
                (string)((IDictionary)pair[1])["type"]!="image_url") throw new Exception("Invalid vision request");
            return (IDictionary)((IDictionary)pair[1])["image_url"];
        }

        internal static void Run(Action<bool,string> assert)
        {
            assert(Vision.Endpoint("https://vl.example/v1/chat/completions/").AbsolutePath=="/v1/chat/completions",
                "vision accepts a complete endpoint");
            assert(Vision.Endpoint("http://localhost:8080/v1/").AbsolutePath=="/v1/chat/completions" &&
                Vision.Endpoint("http://[::1]:8800/v1").IsLoopback, "local endpoints");
            assert(Reject(()=>Vision.Endpoint("http://vl.example/v1"))&&
                Reject(()=>Vision.Endpoint("http://localhost.example/v1"))&&
                Reject(()=>Vision.Endpoint("https://test:password@vl.example"))&&
                Reject(()=>Vision.Endpoint("https://vl.example/?api_key="+Secret)), "reject unsafe endpoints");

            var handler=new Transport();
            using(var client=new HttpClient(handler))
            {
                assert(Reject(()=>Submit(client,Official,""))&&handler.Count==0,"missing DeepSeek key never sent");
                var raw=Submit(client);
                var image=ImagePart(handler.Body);
                assert(handler.Url==Official+"/chat/completions" && handler.Auth=="Bearer "+Secret &&
                    (string)handler.Body["model"]=="deepseek-flash" && !(bool)handler.Body["stream"] &&
                    (string)((IDictionary)handler.Body["thinking"])["type"]=="disabled" &&
                    (string)image["detail"]=="original" &&
                    (string)image["url"]=="data:image/png;base64,"+Convert.ToBase64String(Image),
                    "DeepSeek non-thinking image request");
                assert(raw==@"\frac{1}{2}", "raw LaTeX without reasoning content");
                handler.Json="{\"choices\":[{\"message\":{\"content\":[{\"type\":\"text\",\"text\":\"x\"},{\"type\":\"text\",\"text\":\"^2\"}]}}]}";
                raw=Submit(client,"http://127.0.0.1:9090/v1","");
                assert(handler.Auth==null && handler.Url=="http://127.0.0.1:9090/v1/chat/completions" &&
                    (string)handler.Body["model"]=="custom-vl" && !handler.Body.ContainsKey("thinking") &&
                    !ImagePart(handler.Body).Contains("detail") && raw=="x^2", "custom model, no credential carry-over");
                handler.Json=Secret;
                handler.Code=HttpStatusCode.Unauthorized;
                assert(Reject(()=>Submit(client),"401"), "API error does not echo server body");
                handler.Code=HttpStatusCode.OK;
                assert(Reject(()=>Submit(client),"JSON"), "reject malformed JSON without echoing body");
                handler.Json="{\"choices\":[{\"finish_reason\":\"length\",\"message\":{\"content\":\"x\"}}]}";
                assert(Reject(()=>Submit(client),"截断"), "reject truncated formulas");
                handler.Json="{\"choices\":[{\"message\":{\"content\":\""+Secret+"\"}}]}";
                assert(Reject(()=>Submit(client),"拦截"), "prevent reflected API credentials");

                int count=handler.Count;
                var cancelled=false;
                try { Vision.SendAsync(client,Official,Secret,"deepseek-flash",Prompt,Image,
                      new CancellationToken(true),3000).GetAwaiter().GetResult(); }
                catch(OperationCanceledException) { cancelled=true; }
                assert(cancelled&&handler.Count==count,"explicit cancellation");
                handler.Stall=true;
                var timedOut=false;
                try { Submit(client,Official,Secret,100); }
                catch(TimeoutException) { timedOut=true; }
                assert(timedOut,"request deadline without retries");
            }
        }
    }
}
