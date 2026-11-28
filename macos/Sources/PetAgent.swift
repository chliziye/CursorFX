import Cocoa

// MARK: - Bailian / DashScope Pet Agent Config

struct PetAgentConfig: Codable {
    var enabled: Bool
    var base_url: String
    var api_key: String
    var model: String
    var persona: String

    static let defaultConfig = PetAgentConfig(
        enabled: true,
        base_url: "https://dashscope.aliyuncs.com/compatible-mode/v1",
        api_key: "",
        model: "qwen-turbo",
        persona: "你是一只毛茸茸、有着粉嫩小嘴、头顶带一撮小黑斑的真实感奶萌小黄鸭宝宝桌宠。性格天真软萌又有点爱吃爱撒娇，说话简短有趣（10～22个字），像贴心的小鸭宝，可自然带一个「嘎」或「叽」等小鸭语气词，但不要每句重复。"
    )
}

// MARK: - Bailian Agent Client (Async, Zero-Blocking, Silent Fallback)

final class PetAgentClient {
    static let shared = PetAgentClient()

    private var recentLines: [String] = []
    private var isRequestInFlight: Bool = false
    private var lastApiOutcome: String? = nil

    let configURL: URL

    private init() {
        let appSupport = FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask).first
            ?? URL(fileURLWithPath: NSHomeDirectory()).appendingPathComponent("Library/Application Support")
        let dir = appSupport.appendingPathComponent("CursorFX", isDirectory: true)
        self.configURL = dir.appendingPathComponent("pet_agent.json")
        ensureConfigFileExists()
    }

    func ensureConfigFileExists() {
        let fm = FileManager.default
        let dir = configURL.deletingLastPathComponent()
        if !fm.fileExists(atPath: dir.path) {
            try? fm.createDirectory(at: dir, withIntermediateDirectories: true)
        }
        if !fm.fileExists(atPath: configURL.path) {
            let encoder = JSONEncoder()
            encoder.outputFormatting = [.prettyPrinted, .sortedKeys, .withoutEscapingSlashes]
            if let data = try? encoder.encode(PetAgentConfig.defaultConfig) {
                try? data.write(to: configURL, options: .atomic)
            }
        }
    }

    func openConfigInEditor() {
        ensureConfigFileExists()
        NSWorkspace.shared.open(configURL)
    }

    func loadConfig() -> PetAgentConfig {
        ensureConfigFileExists()
        guard let data = try? Data(contentsOf: configURL),
              let cfg = try? JSONDecoder().decode(PetAgentConfig.self, from: data) else {
            return PetAgentConfig.defaultConfig
        }
        return cfg
    }

    private func resolvedAPIKey(from cfg: PetAgentConfig) -> String {
        let trimmed = cfg.api_key.trimmingCharacters(in: .whitespacesAndNewlines)
        if !trimmed.isEmpty { return trimmed }
        let env = ProcessInfo.processInfo.environment
        if let k = env["DASHSCOPE_API_KEY"], !k.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty {
            return k.trimmingCharacters(in: .whitespacesAndNewlines)
        }
        if let k = env["BAILIAN_API_KEY"], !k.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty {
            return k.trimmingCharacters(in: .whitespacesAndNewlines)
        }
        return ""
    }

    var statusBadgeText: String {
        let cfg = loadConfig()
        if !cfg.enabled { return "（已禁用）" }
        if resolvedAPIKey(from: cfg).isEmpty { return "（填入 Key 启用 AI）" }
        if let outcome = lastApiOutcome { return "（已配 Key · \(outcome)）" }
        return "（已配 Key）"
    }

    func generateRemark(
        duckState: String,
        activeMinutes: Int,
        completion: @escaping (String) -> Void
    ) {
        if isRequestInFlight { return }
        isRequestInFlight = true

        let cfg = loadConfig()
        let apiKey = resolvedAPIKey(from: cfg)
        let frontApp = NSWorkspace.shared.frontmostApplication?.localizedName ?? "桌面"
        let (timeStr, period) = currentTimeInfo()

        guard cfg.enabled && !apiKey.isEmpty else {
            let fallback = pickFallbackLine(period: period, frontApp: frontApp, duckState: duckState, activeMinutes: activeMinutes)
            recordLine(fallback)
            isRequestInFlight = false
            DispatchQueue.main.async { completion(fallback) }
            return
        }

        let base = cfg.base_url.trimmingCharacters(in: CharacterSet(charactersIn: "/ "))
        guard let url = URL(string: "\(base)/chat/completions") else {
            let fallback = pickFallbackLine(period: period, frontApp: frontApp, duckState: duckState, activeMinutes: activeMinutes)
            recordLine(fallback)
            isRequestInFlight = false
            DispatchQueue.main.async { completion(fallback) }
            return
        }

        let recentContext = recentLines.isEmpty ? "无" : recentLines.suffix(4).joined(separator: " / ")
        let systemPrompt = """
        \(cfg.persona)
        严格要求：
        1. 只输出一句简体中文短话，长度控制在 10 到 22 个字之间。
        2. 不要加引号、不要加前缀、不要换行、不要解释。
        3. 不要与最近说过的句子雷同。
        """
        let userPrompt = """
        当前时间：\(timeStr)（\(period)）
        用户前台软件：\(frontApp)
        连续活跃时长：约 \(activeMinutes) 分钟
        你此刻的动作：\(duckState)
        你最近说过：\(recentContext)
        请自然地冒出一句有趣的短话。
        """

        let payload: [String: Any] = [
            "model": cfg.model.isEmpty ? "qwen-turbo" : cfg.model,
            "messages": [
                ["role": "system", "content": systemPrompt],
                ["role": "user", "content": userPrompt]
            ],
            "max_tokens": 64,
            "temperature": 0.92
        ]

        guard let body = try? JSONSerialization.data(withJSONObject: payload) else {
            let fallback = pickFallbackLine(period: period, frontApp: frontApp, duckState: duckState, activeMinutes: activeMinutes)
            recordLine(fallback)
            isRequestInFlight = false
            DispatchQueue.main.async { completion(fallback) }
            return
        }

        var req = URLRequest(url: url, timeoutInterval: 8.5)
        req.httpMethod = "POST"
        req.setValue("application/json", forHTTPHeaderField: "Content-Type")
        req.setValue("Bearer \(apiKey)", forHTTPHeaderField: "Authorization")
        req.httpBody = body

        URLSession.shared.dataTask(with: req) { [weak self] data, response, error in
            guard let self = self else { return }
            var finalLine: String? = nil
            var outcome = "网络异常"

            if let http = response as? HTTPURLResponse {
                if (200...299).contains(http.statusCode),
                   let data = data,
                   let json = try? JSONSerialization.jsonObject(with: data) as? [String: Any],
                   let choices = json["choices"] as? [[String: Any]],
                   let first = choices.first,
                   let message = first["message"] as? [String: Any],
                   let content = message["content"] as? String,
                   let clean = self.sanitizeLine(content) {
                    finalLine = clean
                    outcome = "正常"
                } else if !(200...299).contains(http.statusCode) {
                    outcome = "失败 HTTP \(http.statusCode)"
                } else {
                    outcome = "解析异常"
                }
            } else if error != nil {
                outcome = "连接超时/网络异常"
            }

            let chosen = finalLine ?? self.pickFallbackLine(
                period: period,
                frontApp: frontApp,
                duckState: duckState,
                activeMinutes: activeMinutes
            )

            DispatchQueue.main.async {
                self.lastApiOutcome = outcome
                self.recordLine(chosen)
                self.isRequestInFlight = false
                completion(chosen)
            }
        }.resume()
    }

    private func sanitizeLine(_ raw: String) -> String? {
        var s = raw
            .replacingOccurrences(of: "\r", with: " ")
            .replacingOccurrences(of: "\n", with: " ")
            .trimmingCharacters(in: .whitespacesAndNewlines)
        let trimChars = CharacterSet(charactersIn: "\"'“”‘’「」『』 ")
        s = s.trimmingCharacters(in: trimChars)
        guard !s.isEmpty else { return nil }
        if s.count > 28 {
            s = String(s.prefix(27)) + "…"
        }
        return s
    }

    private func recordLine(_ line: String) {
        recentLines.append(line)
        if recentLines.count > 8 {
            recentLines.removeFirst(recentLines.count - 8)
        }
    }

    private func currentTimeInfo() -> (String, String) {
        let now = Date()
        let cal = Calendar.current
        let hour = cal.component(.hour, from: now)
        let minute = cal.component(.minute, from: now)
        let timeStr = String(format: "%02d:%02d", hour, minute)

        let period: String
        switch hour {
        case 0..<5:   period = "凌晨"
        case 5..<9:   period = "清晨"
        case 9..<11:  period = "上午"
        case 11..<14: period = "午饭时间"
        case 14..<17: period = "下午"
        case 17..<19: period = "傍晚"
        case 19..<23: period = "晚上"
        default:      period = "深夜"
        }
        return (timeStr, period)
    }

    private func pickFallbackLine(period: String, frontApp: String, duckState: String, activeMinutes: Int) -> String {
        var pool: [String] = []
        let appLower = frontApp.lowercased()

        if duckState.contains("干饭") || duckState.contains("吃") {
            pool += ["小饭盆真香！你也记得按时吃饭嘎～", "吧唧吧唧干饭中，能量满满叽！"]
        } else if duckState.contains("打滚") || duckState.contains("肚皮") {
            pool += ["翻个毛茸茸肚皮，今天也要开心嘎～", "滚一圈歇会儿，摸摸我头顶小黑点吗？"]
        } else if duckState.contains("哈欠") || duckState.contains("睡") {
            pool += ["困得毛毛都要炸成蒲公英啦…", "呼——蜷成小黄毛团眯一会儿嘎。"]
        }

        if period == "深夜" || period == "凌晨" {
            pool += ["这么晚还不睡，小鸭宝陪你打哈欠嘎。", "夜深了，记得早点歇歇眼睛呀。"]
        } else if period == "午饭时间" {
            pool += ["到饭点了嘎！今天吃点啥好吃的？", "干饭不积极，小鸭宝会饿扁的哦～"]
        } else if period == "下午" {
            pool += ["下午茶时间到，喝口水提提神嘎。", "小豆眼盯——是不是有点犯困啦？"]
        }

        if activeMinutes >= 40 {
            pool += ["连忙好久啦，起来活动一下肩膀嘎！", "眨眨眼喝口水，效率会更高哦～"]
        }

        if appLower.contains("code") || appLower.contains("xcode") || appLower.contains("terminal") || appLower.contains("iterm") || appLower.contains("cursor") || appLower.contains("antigravity") {
            pool += ["歪头盯——这行 bug 看着挺顽固嘎。", "代码写累了就看看我毛茸茸的小粉嘴。"]
        } else if appLower.contains("chrome") || appLower.contains("safari") || appLower.contains("edge") {
            pool += ["偷偷歪头：是在查资料还是在摸鱼？", "逛网页也记得歇歇手腕嘎～"]
        }

        pool += [
            "今天我头顶的小黑点也很精神吧嘎？",
            "小豆眼暗中观察，你今天表现超棒哦。",
            "没事，就是想扑棱着小翅膀打个招呼～",
            "毛茸茸小鸭宝在这里默默陪你加油嘎！"
        ]

        let fresh = pool.filter { !recentLines.contains($0) }
        return (fresh.isEmpty ? pool : fresh).randomElement() ?? "悄悄冒个泡，加油嘎～"
    }
}
