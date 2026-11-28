using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;

namespace CursorFX
{
    internal sealed class PetAgentConfig
    {
        public bool Enabled = true;
        public string BaseUrl = "https://dashscope.aliyuncs.com/compatible-mode/v1";
        public string ApiKey = "";
        public string Model = "qwen-turbo";
        public string Persona = "你是一只毛茸茸、有着粉嫩小嘴、头顶带一撮小黑斑的真实感奶萌小黄鸭宝宝桌宠。性格天真软萌又有点爱吃爱撒娇，说话简短有趣（10～22个字），像贴心的小鸭宝，可自然带一个「嘎」或「叽」等小鸭语气词，但不要每句重复。";
    }

    /// <summary>
    /// Lightweight Alibaba Cloud Bailian (DashScope OpenAI-compatible) client.
    /// Zero external NuGet dependencies; works identically on .NET 8 and built-in .NET Framework 4.x.
    /// </summary>
    internal sealed class PetAgentClient
    {
        public static readonly PetAgentClient Shared = new PetAgentClient();

        private readonly string _configPath;
        private readonly List<string> _recentLines = new List<string>(10);
        private readonly Random _rng = new Random();
        private readonly object _lock = new object();
        private volatile bool _inFlight;
        private string _lastApiOutcome;

        static PetAgentClient()
        {
            try
            {
                // Ensure TLS 1.2 is enabled on .NET Framework 4.x
                ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
            }
            catch
            {
                // Ignore on platforms where managed automatically
            }
        }

        private PetAgentClient()
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string dir = Path.Combine(appData, "CursorFX");
            _configPath = Path.Combine(dir, "pet_agent.json");
            EnsureConfigFileExists();
        }

        public string GetStatusBadgeText()
        {
            PetAgentConfig cfg = LoadConfig();
            if (!cfg.Enabled) return "（已禁用）";
            if (string.IsNullOrEmpty(ResolveApiKey(cfg))) return "（填入 Key 启用 AI）";
            string outcome;
            lock (_lock) { outcome = _lastApiOutcome; }
            if (!string.IsNullOrEmpty(outcome)) return "（已配 Key · " + outcome + "）";
            return "（已配 Key）";
        }

        public void EnsureConfigFileExists()
        {
            try
            {
                string dir = Path.GetDirectoryName(_configPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }
                if (!File.Exists(_configPath))
                {
                    PetAgentConfig def = new PetAgentConfig();
                    string json =
                        "{\r\n" +
                        "  \"enabled\": true,\r\n" +
                        "  \"base_url\": \"" + JsonEscape(def.BaseUrl) + "\",\r\n" +
                        "  \"api_key\": \"\",\r\n" +
                        "  \"model\": \"" + JsonEscape(def.Model) + "\",\r\n" +
                        "  \"persona\": \"" + JsonEscape(def.Persona) + "\"\r\n" +
                        "}\r\n";
                    File.WriteAllText(_configPath, json, new UTF8Encoding(false));
                }
            }
            catch
            {
                // Ignore IO errors
            }
        }

        public void OpenConfigInEditor()
        {
            EnsureConfigFileExists();
            try
            {
                Process.Start(new ProcessStartInfo("notepad.exe", "\"" + _configPath + "\"") { UseShellExecute = true });
            }
            catch
            {
                try { Process.Start(new ProcessStartInfo(_configPath) { UseShellExecute = true }); } catch { }
            }
        }

        public PetAgentConfig LoadConfig()
        {
            EnsureConfigFileExists();
            PetAgentConfig cfg = new PetAgentConfig();
            try
            {
                if (!File.Exists(_configPath)) return cfg;
                string raw = File.ReadAllText(_configPath, Encoding.UTF8);

                bool enabledVal;
                if (TryExtractJsonBool(raw, "enabled", out enabledVal)) cfg.Enabled = enabledVal;

                string val;
                if (TryExtractJsonString(raw, "base_url", out val) && !string.IsNullOrEmpty(val)) cfg.BaseUrl = val;
                if (TryExtractJsonString(raw, "api_key", out val)) cfg.ApiKey = val;
                if (TryExtractJsonString(raw, "model", out val) && !string.IsNullOrEmpty(val)) cfg.Model = val;
                if (TryExtractJsonString(raw, "persona", out val) && !string.IsNullOrEmpty(val)) cfg.Persona = val;
            }
            catch
            {
                // Fallback to defaults on malformed JSON
            }
            return cfg;
        }

        private string ResolveApiKey(PetAgentConfig cfg)
        {
            if (cfg != null && !string.IsNullOrEmpty(cfg.ApiKey) && cfg.ApiKey.Trim().Length > 0)
            {
                return cfg.ApiKey.Trim();
            }
            string env1 = Environment.GetEnvironmentVariable("DASHSCOPE_API_KEY");
            if (!string.IsNullOrEmpty(env1) && env1.Trim().Length > 0) return env1.Trim();

            string env2 = Environment.GetEnvironmentVariable("BAILIAN_API_KEY");
            if (!string.IsNullOrEmpty(env2) && env2.Trim().Length > 0) return env2.Trim();

            return "";
        }

        public void GenerateRemarkAsync(string duckState, int activeMinutes, Action<string> onResult)
        {
            if (_inFlight || onResult == null) return;
            _inFlight = true;

            string frontApp = GetForegroundAppName();
            DateTime now = DateTime.Now;
            string timeStr = now.ToString("HH:mm");
            string period = GetTimePeriod(now.Hour);

            ThreadPool.QueueUserWorkItem(delegate
            {
                string chosen = null;
                string outcome = null;
                try
                {
                    PetAgentConfig cfg = LoadConfig();
                    string apiKey = ResolveApiKey(cfg);

                    if (cfg.Enabled && !string.IsNullOrEmpty(apiKey))
                    {
                        chosen = CallBailianApi(cfg, apiKey, timeStr, period, frontApp, duckState, activeMinutes, out outcome);
                    }
                }
                catch (WebException wex)
                {
                    chosen = null;
                    HttpWebResponse errResp = wex.Response as HttpWebResponse;
                    if (errResp != null)
                    {
                        outcome = "失败 HTTP " + (int)errResp.StatusCode;
                        errResp.Close();
                    }
                    else
                    {
                        outcome = "连接超时/网络异常";
                    }
                }
                catch
                {
                    chosen = null;
                    outcome = "网络异常";
                }

                if (outcome != null)
                {
                    lock (_lock) { _lastApiOutcome = outcome; }
                }

                if (string.IsNullOrEmpty(chosen))
                {
                    chosen = PickFallbackLine(period, frontApp, duckState, activeMinutes);
                }

                RecordLine(chosen);
                _inFlight = false;

                try
                {
                    onResult(chosen);
                }
                catch
                {
                    // Ignore UI dispatch errors during shutdown
                }
            });
        }

        private string CallBailianApi(
            PetAgentConfig cfg,
            string apiKey,
            string timeStr,
            string period,
            string frontApp,
            string duckState,
            int activeMinutes,
            out string outcome)
        {
            outcome = "解析异常";
            string baseUrl = (cfg.BaseUrl ?? "https://dashscope.aliyuncs.com/compatible-mode/v1").Trim().TrimEnd('/');
            string endpoint = baseUrl + "/chat/completions";

            string recentText = GetRecentLinesJoined();
            string systemPrompt = cfg.Persona +
                "\n严格要求：\n1. 只输出一句简体中文短话，长度控制在 10 到 22 个字之间。\n2. 不要加引号、不要加前缀、不要换行、不要解释。\n3. 不要与最近说过的句子雷同。";
            string userPrompt =
                "当前时间：" + timeStr + "（" + period + "）\n" +
                "用户前台软件：" + frontApp + "\n" +
                "连续活跃时长：约 " + activeMinutes + " 分钟\n" +
                "你此刻的动作：" + duckState + "\n" +
                "你最近说过：" + recentText + "\n" +
                "请自然地冒出一句有趣的短话。";

            string model = string.IsNullOrEmpty(cfg.Model) ? "qwen-turbo" : cfg.Model;
            string payload =
                "{\"model\":\"" + JsonEscape(model) + "\"," +
                "\"messages\":[" +
                "{\"role\":\"system\",\"content\":\"" + JsonEscape(systemPrompt) + "\"}," +
                "{\"role\":\"user\",\"content\":\"" + JsonEscape(userPrompt) + "\"}" +
                "]," +
                "\"max_tokens\":64,\"temperature\":0.92}";

            byte[] bytes = Encoding.UTF8.GetBytes(payload);
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(endpoint);
            req.Method = "POST";
            req.ContentType = "application/json; charset=utf-8";
            req.Headers["Authorization"] = "Bearer " + apiKey;
            req.Timeout = 8500;
            req.ReadWriteTimeout = 8500;
            req.ContentLength = bytes.Length;

            using (Stream reqStream = req.GetRequestStream())
            {
                reqStream.Write(bytes, 0, bytes.Length);
            }

            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            using (Stream respStream = resp.GetResponseStream())
            using (StreamReader reader = new StreamReader(respStream, Encoding.UTF8))
            {
                string body = reader.ReadToEnd();
                string content;
                if (TryExtractAssistantContent(body, out content))
                {
                    string clean = SanitizeLine(content);
                    if (!string.IsNullOrEmpty(clean))
                    {
                        outcome = "正常";
                        return clean;
                    }
                }
            }
            return null;
        }

        private static string SanitizeLine(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return null;
            string s = raw.Replace("\r", " ").Replace("\n", " ").Trim();
            s = s.Trim('"', '\'', '“', '”', '‘', '’', '「', '」', '『', '』', ' ');
            if (s.Length == 0) return null;
            if (s.Length > 28) s = s.Substring(0, 27) + "…";
            return s;
        }

        private void RecordLine(string line)
        {
            lock (_lock)
            {
                _recentLines.Add(line);
                if (_recentLines.Count > 8) _recentLines.RemoveAt(0);
            }
        }

        private string GetRecentLinesJoined()
        {
            lock (_lock)
            {
                if (_recentLines.Count == 0) return "无";
                int start = Math.Max(0, _recentLines.Count - 4);
                StringBuilder sb = new StringBuilder();
                for (int i = start; i < _recentLines.Count; i++)
                {
                    if (i > start) sb.Append(" / ");
                    sb.Append(_recentLines[i]);
                }
                return sb.ToString();
            }
        }

        private static string GetForegroundAppName()
        {
            try
            {
                IntPtr hwnd = NativeMethods.GetForegroundWindow();
                if (hwnd == IntPtr.Zero) return "桌面";
                uint pid;
                NativeMethods.GetWindowThreadProcessId(hwnd, out pid);
                if (pid == 0) return "桌面";
                using (Process proc = Process.GetProcessById((int)pid))
                {
                    return string.IsNullOrEmpty(proc.ProcessName) ? "桌面" : proc.ProcessName;
                }
            }
            catch
            {
                return "桌面";
            }
        }

        private static string GetTimePeriod(int hour)
        {
            if (hour < 5) return "凌晨";
            if (hour < 9) return "清晨";
            if (hour < 11) return "上午";
            if (hour < 14) return "午饭时间";
            if (hour < 17) return "下午";
            if (hour < 19) return "傍晚";
            if (hour < 23) return "晚上";
            return "深夜";
        }

        private string PickFallbackLine(string period, string frontApp, string duckState, int activeMinutes)
        {
            List<string> pool = new List<string>();
            string appLower = (frontApp ?? "").ToLowerInvariant();

            if (duckState.Contains("干饭") || duckState.Contains("吃"))
            {
                pool.Add("小饭盆真香！你也记得按时吃饭嘎～");
                pool.Add("吧唧吧唧干饭中，能量满满叽！");
            }
            else if (duckState.Contains("打滚") || duckState.Contains("肚皮"))
            {
                pool.Add("翻个毛茸茸肚皮，今天也要开心嘎～");
                pool.Add("滚一圈歇会儿，摸摸我头顶小黑点吗？");
            }
            else if (duckState.Contains("哈欠") || duckState.Contains("睡"))
            {
                pool.Add("困得毛毛都要炸成蒲公英啦…");
                pool.Add("呼——蜷成小黄毛团眯一会儿嘎。");
            }

            if (period == "深夜" || period == "凌晨")
            {
                pool.Add("这么晚还不睡，小鸭宝陪你打哈欠嘎。");
                pool.Add("夜深了，记得早点歇歇眼睛呀。");
            }
            else if (period == "午饭时间")
            {
                pool.Add("到饭点了嘎！今天吃点啥好吃的？");
                pool.Add("干饭不积极，小鸭宝会饿扁的哦～");
            }
            else if (period == "下午")
            {
                pool.Add("下午茶时间到，喝口水提提神嘎。");
                pool.Add("小豆眼盯——是不是有点犯困啦？");
            }

            if (activeMinutes >= 40)
            {
                pool.Add("连忙好久啦，起来活动一下肩膀嘎！");
                pool.Add("眨眨眼喝口水，效率会更高哦～");
            }

            if (appLower.Contains("code") || appLower.Contains("devenv") || appLower.Contains("terminal") || appLower.Contains("powershell") || appLower.Contains("cmd") || appLower.Contains("cursor") || appLower.Contains("antigravity"))
            {
                pool.Add("歪头盯——这行 bug 看着挺顽固嘎。");
                pool.Add("代码写累了就看看我毛茸茸的小粉嘴。");
            }
            else if (appLower.Contains("chrome") || appLower.Contains("msedge") || appLower.Contains("firefox"))
            {
                pool.Add("偷偷歪头：是在查资料还是在摸鱼？");
                pool.Add("逛网页也记得歇歇手腕嘎～");
            }

            pool.Add("今天我头顶的小黑点也很精神吧嘎？");
            pool.Add("小豆眼暗中观察，你今天表现超棒哦。");
            pool.Add("没事，就是想扑棱着小翅膀打个招呼～");
            pool.Add("毛茸茸小鸭宝在这里默默陪你加油嘎！");

            lock (_lock)
            {
                List<string> fresh = new List<string>();
                for (int i = 0; i < pool.Count; i++)
                {
                    if (!_recentLines.Contains(pool[i])) fresh.Add(pool[i]);
                }
                List<string> src = fresh.Count > 0 ? fresh : pool;
                return src[_rng.Next(src.Count)];
            }
        }

        // --- Minimal Dependency-Free JSON Helpers (C# 5 Compatible) ---

        private static string JsonEscape(string s)
        {
            if (s == null) return "";
            StringBuilder sb = new StringBuilder(s.Length + 16);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '\\') sb.Append("\\\\");
                else if (c == '"') sb.Append("\\\"");
                else if (c == '\n') sb.Append("\\n");
                else if (c == '\r') sb.Append("\\r");
                else if (c == '\t') sb.Append("\\t");
                else sb.Append(c);
            }
            return sb.ToString();
        }

        private static bool TryExtractJsonBool(string json, string key, out bool result)
        {
            result = true;
            string token = "\"" + key + "\"";
            int idx = json.IndexOf(token, StringComparison.Ordinal);
            if (idx < 0) return false;
            int colon = json.IndexOf(':', idx + token.Length);
            if (colon < 0) return false;
            int p = colon + 1;
            while (p < json.Length && char.IsWhiteSpace(json[p])) p++;
            if (p + 4 <= json.Length && json.Substring(p, 4) == "true") { result = true; return true; }
            if (p + 5 <= json.Length && json.Substring(p, 5) == "false") { result = false; return true; }
            return false;
        }

        private static bool TryExtractJsonString(string json, string key, out string result)
        {
            result = null;
            string token = "\"" + key + "\"";
            int idx = json.IndexOf(token, StringComparison.Ordinal);
            if (idx < 0) return false;
            return TryReadStringAfterKey(json, idx + token.Length, out result);
        }

        private static bool TryExtractAssistantContent(string json, out string result)
        {
            result = null;
            int msgIdx = json.IndexOf("\"message\"", StringComparison.Ordinal);
            int searchFrom = msgIdx >= 0 ? msgIdx : 0;
            int contentIdx = json.IndexOf("\"content\"", searchFrom, StringComparison.Ordinal);
            if (contentIdx < 0) return false;
            return TryReadStringAfterKey(json, contentIdx + 9, out result);
        }

        private static bool TryReadStringAfterKey(string json, int afterKeyIdx, out string result)
        {
            result = null;
            int colon = json.IndexOf(':', afterKeyIdx);
            if (colon < 0) return false;
            int p = colon + 1;
            while (p < json.Length && char.IsWhiteSpace(json[p])) p++;
            if (p >= json.Length || json[p] != '"') return false;
            p++; // skip opening quote

            StringBuilder sb = new StringBuilder();
            while (p < json.Length)
            {
                char c = json[p++];
                if (c == '"')
                {
                    result = sb.ToString();
                    return true;
                }
                if (c == '\\' && p < json.Length)
                {
                    char esc = json[p++];
                    if (esc == '"') sb.Append('"');
                    else if (esc == '\\') sb.Append('\\');
                    else if (esc == '/') sb.Append('/');
                    else if (esc == 'n') sb.Append('\n');
                    else if (esc == 'r') sb.Append('\r');
                    else if (esc == 't') sb.Append('\t');
                    else if (esc == 'u' && p + 4 <= json.Length)
                    {
                        string hex = json.Substring(p, 4);
                        int code;
                        if (int.TryParse(hex, System.Globalization.NumberStyles.HexNumber, null, out code))
                        {
                            sb.Append((char)code);
                        }
                        p += 4;
                    }
                    else
                    {
                        sb.Append(esc);
                    }
                }
                else
                {
                    sb.Append(c);
                }
            }
            return false;
        }
    }
}
