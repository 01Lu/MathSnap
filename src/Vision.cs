using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace MathSnap
{
    // One screenshot, one non-streaming request. Credentials are scoped to that
    // request. Never follow a redirect or pass a provider's raw error to the UI.
    internal static class Vision
    {
        const int MaxPng = 12 * 1024 * 1024;
        const int MaxResponse = 512 * 1024;
        const int MaxText = 32768;
        const int TimeoutMs = 45000;
        static readonly HttpClient Client = new HttpClient(new HttpClientHandler {
            AllowAutoRedirect = false, UseCookies = false,
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
        }) { MaxResponseContentBufferSize = MaxResponse, Timeout = Timeout.InfiniteTimeSpan };

        internal static Uri Endpoint(string baseUrl)
        {
            string input = (baseUrl ?? "").Trim();
            Uri uri;
            if (input.Length > 2048 || input.IndexOfAny(new[] {'\\','?','#','\r','\n','\t',' '}) >= 0 ||
                !Uri.TryCreate(input, UriKind.Absolute, out uri) || string.IsNullOrEmpty(uri.Host) ||
                !string.IsNullOrEmpty(uri.UserInfo))
                throw new InvalidOperationException("请填写完整的接口地址，不要包含密钥、空格、查询参数或片段。");

            IPAddress ip;
            bool loopback = uri.Host.Equals("localhost",StringComparison.OrdinalIgnoreCase) ||
                (IPAddress.TryParse(uri.Host.Trim('[',']'),out ip) && IPAddress.IsLoopback(ip));
            if (uri.Scheme != Uri.UriSchemeHttps && !(uri.Scheme == Uri.UriSchemeHttp && loopback))
                throw new InvalidOperationException("远程服务请使用 HTTPS。仅本机回环地址可使用 HTTP。");

            string path = uri.GetLeftPart(UriPartial.Path).TrimEnd('/');
            if (!path.EndsWith("/chat/completions",StringComparison.OrdinalIgnoreCase))
                path += "/chat/completions";
            return new Uri(path);
        }

        internal static Task<string> RecognizeAsync(string baseUrl, string apiKey, string model,
            string prompt, byte[] png, CancellationToken token, Action<UsageSample> onUsage = null)
        {
            return SendAsync(Client, baseUrl, apiKey, model, prompt, png, token, TimeoutMs, onUsage);
        }

        static string BuildJson(bool deepSeek, string model, string prompt, byte[] png)
        {
            var image = new Dictionary<string,object> {{"url","data:image/png;base64," + Convert.ToBase64String(png)}};
            if (deepSeek) image["detail"] = "original";
            var content = new object[] {
                new { type="text", text=prompt },
                new { type="image_url", image_url=image }
            };
            var request = new Dictionary<string,object> {
                {"model",model}, {"stream",false}, {"messages",new[] {new {role="user",content=content}}}
            };
            if (deepSeek)
            {
                request["thinking"] = new {type="disabled"};
                request["max_tokens"] = 4096;
            }
            // The base64 field is larger than JavaScriptSerializer's default limit.
            return new JavaScriptSerializer {MaxJsonLength=20*1024*1024}.Serialize(request);
        }

        internal static async Task<string> SendAsync(HttpClient client, string baseUrl, string apiKey,
            string model, string prompt, byte[] png, CancellationToken token, int timeoutMs, Action<UsageSample> onUsage = null)
        {
            token.ThrowIfCancellationRequested();
            var uri = Endpoint(baseUrl);
            bool deepSeek = uri.Host.Equals("api.deepseek.com",StringComparison.OrdinalIgnoreCase);
            string key = (apiKey ?? "").Trim();
            if (deepSeek && key.Length == 0)
                throw new InvalidOperationException("请先在模型管理中填写 DeepSeek API Key。");
            foreach (char c in key)
                if (c <= 32 || c > 126) throw new InvalidOperationException("API Key 格式有误，请检查空格或换行。");
            if (string.IsNullOrWhiteSpace(model) || model.Length > 512)
                throw new InvalidOperationException("请填写有效的视觉模型名称。");
            if (string.IsNullOrWhiteSpace(prompt) || prompt.Length > 32768)
                throw new InvalidOperationException("请检查识别提示词，长度应在 1 至 32768 个字符之间。");
            if (png == null || png.Length == 0 || png.Length > MaxPng)
                throw new InvalidOperationException("图片为空或超过 12 MB，请缩小截图范围后重试。");

            using (var limit = CancellationTokenSource.CreateLinkedTokenSource(token))
            using (var request = new HttpRequestMessage(HttpMethod.Post,uri))
            {
                limit.CancelAfter(timeoutMs);
                try
                {
                    request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
                    if (key.Length != 0) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer",key);
                    request.Content = await Task.Run(() => new StringContent(
                        BuildJson(deepSeek,model.Trim(),prompt,png),Encoding.UTF8,"application/json"),
                        limit.Token).ConfigureAwait(false);
                    using (var response = await client.SendAsync(request,HttpCompletionOption.ResponseContentRead,
                        limit.Token).ConfigureAwait(false))
                    {
                        limit.Token.ThrowIfCancellationRequested();
                        if (!response.IsSuccessStatusCode)
                            throw new InvalidDataException(Status((int)response.StatusCode));
                        if (response.Content == null) throw new InvalidDataException("服务没有返回识别结果。");
                        var bytes = await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                        limit.Token.ThrowIfCancellationRequested();
                        if (bytes.Length > MaxResponse) throw new InvalidDataException("响应过大，请仅框选一个公式。");
                        object counts=null;
                        bool complete=false;
                        try
                        {
                            var result=Parse(Encoding.UTF8.GetString(bytes).TrimStart('\uFEFF'),out counts);
                            if (key.Length >= 6 && result.Contains(key))
                                throw new InvalidDataException("响应中包含敏感信息，已拦截。请核对接口地址。");
                            complete=true;
                            return result;
                        }
                        finally
                        {
                            // Providers can report billable tokens even for truncated responses.
                            if(onUsage!=null && (complete || counts!=null))
                            {
                                var id=key.Length>=6 && model.Contains(key) ? "未命名模型" : model.Trim();
                                try {
                                    var sample=UsageSample.Read(id,counts);
                                    if(complete || sample.Total.HasValue)onUsage(sample);
                                } catch(Exception) { /* Accounting must not discard a usable formula. */ }
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    token.ThrowIfCancellationRequested();
                    if (limit.IsCancellationRequested || ex is OperationCanceledException)
                        throw new TimeoutException("识别请求超时，请检查网络或稍后重试。");
                    if (ex is InvalidDataException) throw new InvalidOperationException(ex.Message);
                    if (ex is HttpRequestException || ex is IOException)
                        throw new InvalidOperationException("接口连接失败或响应过大，请检查网络、证书及 API 地址。");
                    throw new InvalidOperationException("无法读取识别结果，请确认服务支持 OpenAI Chat Completions 图片输入。");
                }
            }
        }

        static string Status(int code)
        {
            string reason;
            switch(code)
            {
                case 400: case 422: reason="请核对模型名称及图片输入支持情况。";break;
                case 401: case 403: reason="请检查 API Key、服务地址和模型访问权限。";break;
                case 402: reason="账户余额不足，请检查服务商账户。";break;
                case 404: case 405: reason="未找到接口或模型，请核对基址、版本路径和模型名称。";break;
                case 408: case 504: reason="服务处理超时，请稍后重试。";break;
                case 413: reason="图片过大，请缩小截图范围。";break;
                case 429: reason="调用频率或额度受限，请检查配额或稍后重试。";break;
                default: reason = code >= 300 && code < 400 ? "已阻止重定向，请直接填写最终接口地址。" :
                        "模型服务暂时不可用，请稍后重试。"; break;
            }
            return "HTTP " + code + "  " + reason;
        }

        static object Field(object obj,string name)
        {
            var values = obj as IDictionary<string,object>;
            object value;
            return values != null && values.TryGetValue(name,out value) ? value : null;
        }

        static string Parse(string json, out object counts)
        {
            object root;
            try { root = new JavaScriptSerializer { MaxJsonLength=MaxResponse, RecursionLimit=32 }.DeserializeObject(json); }
            catch (Exception) { throw new InvalidDataException("服务未返回有效 JSON，请核对接口地址和响应格式。"); }
            counts=Field(root,"usage");
            var choices = Field(root,"choices") as IList;
            if (Field(root,"error") != null || choices == null || choices.Count == 0)
                throw new InvalidDataException("服务未返回有效的 choices，请检查接口协议和模型配置。");
            var first = choices[0];
            string finish = Field(first,"finish_reason") as string;
            if (finish == "length") throw new InvalidDataException("公式输出被截断，请缩小截图范围或分段识别。");
            var message = Field(first,"message");
            if (finish == "content_filter" || !string.IsNullOrEmpty(Field(message,"refusal") as string))
                throw new InvalidDataException("服务拒绝了请求，请检查截图内容或更换模型。");
            if (!string.IsNullOrEmpty(finish) && finish != "stop" && finish != "end_turn")
                throw new InvalidDataException("模型未正常完成输出，已保留原有剪贴板内容。");
            object content = Field(message,"content");
            string result = content as string;
            var parts = content as IList;
            if (parts != null)
            {
                var text = new StringBuilder();
                foreach (var part in parts)
                {
                    string type = Field(part,"type") as string;
                    if (type == "text" || type == "output_text") text.Append(Field(part,"text") as string);
                }
                result = text.ToString();
            }
            if (string.IsNullOrWhiteSpace(result) || result.Length > MaxText || result.IndexOf('\0') >= 0)
                throw new InvalidDataException("模型返回空白或异常长的结果，请重新截取单条清晰公式。");
            return result;
        }
    }
}
