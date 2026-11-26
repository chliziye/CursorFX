import Cocoa

// MARK: - Color Themes

enum FXTheme: String, CaseIterable {
    case prismAurora = "prism_aurora"
    case cyberNebula = "cyber_nebula"
    case sunsetMirage = "sunset_mirage"
    case auroraIce = "aurora_ice"
    case obsidianViolet = "obsidian_violet"
    case sakuraMist = "sakura_mist"

    var displayName: String {
        switch self {
        case .prismAurora:    return "幻彩极光 · Apple 流动棱镜"
        case .cyberNebula:    return "赛博星云 · 动态渐变"
        case .sunsetMirage:   return "落日流金 · 动态渐变"
        case .auroraIce:      return "极光冰蓝"
        case .obsidianViolet: return "曜石暮紫"
        case .sakuraMist:     return "樱落微粉"
        }
    }

    var palette: [NSColor] {
        switch self {
        case .prismAurora:
            return [
                NSColor(srgbRed: 0.22, green: 0.84, blue: 1.00, alpha: 1.0),
                NSColor(srgbRed: 0.56, green: 0.44, blue: 1.00, alpha: 1.0),
                NSColor(srgbRed: 1.00, green: 0.36, blue: 0.72, alpha: 1.0),
                NSColor(srgbRed: 1.00, green: 0.66, blue: 0.32, alpha: 1.0),
                NSColor(srgbRed: 0.24, green: 0.90, blue: 0.78, alpha: 1.0),
            ]
        case .cyberNebula:
            return [
                NSColor(srgbRed: 0.05, green: 0.96, blue: 0.78, alpha: 1.0),
                NSColor(srgbRed: 0.14, green: 0.72, blue: 1.00, alpha: 1.0),
                NSColor(srgbRed: 0.58, green: 0.32, blue: 1.00, alpha: 1.0),
                NSColor(srgbRed: 0.98, green: 0.24, blue: 0.68, alpha: 1.0),
            ]
        case .sunsetMirage:
            return [
                NSColor(srgbRed: 1.00, green: 0.76, blue: 0.30, alpha: 1.0),
                NSColor(srgbRed: 1.00, green: 0.46, blue: 0.42, alpha: 1.0),
                NSColor(srgbRed: 0.92, green: 0.36, blue: 0.76, alpha: 1.0),
                NSColor(srgbRed: 0.56, green: 0.44, blue: 0.98, alpha: 1.0),
            ]
        case .auroraIce:
            return [
                NSColor(srgbRed: 0.22, green: 0.78, blue: 0.98, alpha: 1.0),
                NSColor(srgbRed: 0.36, green: 0.52, blue: 0.98, alpha: 1.0),
                NSColor(srgbRed: 0.54, green: 0.88, blue: 1.00, alpha: 1.0),
            ]
        case .obsidianViolet:
            return [
                NSColor(srgbRed: 0.62, green: 0.44, blue: 0.98, alpha: 1.0),
                NSColor(srgbRed: 0.28, green: 0.78, blue: 0.94, alpha: 1.0),
                NSColor(srgbRed: 0.84, green: 0.50, blue: 0.98, alpha: 1.0),
            ]
        case .sakuraMist:
            return [
                NSColor(srgbRed: 0.98, green: 0.56, blue: 0.74, alpha: 1.0),
                NSColor(srgbRed: 0.76, green: 0.58, blue: 0.96, alpha: 1.0),
                NSColor(srgbRed: 1.00, green: 0.76, blue: 0.84, alpha: 1.0),
            ]
        }
    }

    /// Samples a smoothly interpolated color along the cyclic palette for phase in [0, 1).
    func sampleColor(at phase: CGFloat) -> NSColor {
        let colors = palette
        guard colors.count > 1 else { return colors.first ?? .white }
        let wrapped = phase - floor(phase)
        let scaled = wrapped * CGFloat(colors.count)
        let idx0 = Int(scaled) % colors.count
        let idx1 = (idx0 + 1) % colors.count
        let frac = scaled - floor(scaled)
        return colors[idx0].blended(withFraction: frac, of: colors[idx1]) ?? colors[idx0]
    }

    var coreHighlightColor: NSColor {
        NSColor(srgbRed: 0.97, green: 0.98, blue: 1.00, alpha: 1.0)
    }

    var rightClickColor: NSColor {
        switch self {
        case .prismAurora:    return NSColor(srgbRed: 1.00, green: 0.62, blue: 0.24, alpha: 1.0)
        case .cyberNebula:    return NSColor(srgbRed: 1.00, green: 0.82, blue: 0.20, alpha: 1.0)
        case .sunsetMirage:   return NSColor(srgbRed: 0.24, green: 0.86, blue: 0.98, alpha: 1.0)
        case .auroraIce:      return NSColor(srgbRed: 0.96, green: 0.44, blue: 0.68, alpha: 1.0)
        case .obsidianViolet: return NSColor(srgbRed: 0.96, green: 0.52, blue: 0.58, alpha: 1.0)
        case .sakuraMist:     return NSColor(srgbRed: 0.36, green: 0.76, blue: 0.98, alpha: 1.0)
        }
    }
}

// MARK: - Presets & Scale

enum FXPreset: String, CaseIterable {
    case silkAndStars = "silk_and_stars"
    case silkOnly = "silk_only"
    case starsOnly = "stars_only"

    var displayName: String {
        switch self {
        case .silkAndStars: return "丝绸拖尾 + 微光星尘 + 点击涟漪"
        case .silkOnly:     return "极简丝绸拖尾 + 点击涟漪"
        case .starsOnly:    return "纯微光星尘 + 点击涟漪"
        }
    }
}

enum FXScale: String, CaseIterable {
    case compact = "compact"
    case balanced = "balanced"
    case bold = "bold"

    var displayName: String {
        switch self {
        case .compact:  return "精致小巧"
        case .balanced: return "标准平衡"
        case .bold:     return "醒目大屏"
        }
    }

    var multiplier: CGFloat {
        switch self {
        case .compact:  return 0.80
        case .balanced: return 1.00
        case .bold:     return 1.28
        }
    }
}

// MARK: - Settings Persistence

final class FXSettings {
    static let shared = FXSettings()

    private enum Keys {
        static let initialized   = "cursorfx.initialized"
        static let enabled       = "cursorfx.enabled"
        static let showTrail     = "cursorfx.showTrail"
        static let showParticles = "cursorfx.showParticles"
        static let showRipples   = "cursorfx.showRipples"
        static let theme         = "cursorfx.theme"
        static let scale         = "cursorfx.scale"
    }

    private let defaults = UserDefaults.standard

    var enabled: Bool { didSet { save() } }
    var showTrail: Bool { didSet { save() } }
    var showParticles: Bool { didSet { save() } }
    var showRipples: Bool { didSet { save() } }
    var theme: FXTheme { didSet { save() } }
    var scale: FXScale { didSet { save() } }

    private init() {
        if defaults.object(forKey: Keys.initialized) == nil {
            self.enabled = true
            self.showTrail = true
            self.showParticles = true
            self.showRipples = true
            self.theme = .prismAurora
            self.scale = .balanced
            defaults.set(true, forKey: Keys.initialized)
            save()
        } else {
            self.enabled = defaults.bool(forKey: Keys.enabled)
            self.showTrail = defaults.bool(forKey: Keys.showTrail)
            self.showParticles = defaults.bool(forKey: Keys.showParticles)
            self.showRipples = defaults.bool(forKey: Keys.showRipples)
            self.theme = FXTheme(rawValue: defaults.string(forKey: Keys.theme) ?? "") ?? .prismAurora
            self.scale = FXScale(rawValue: defaults.string(forKey: Keys.scale) ?? "") ?? .balanced
        }
    }

    func applyPreset(_ preset: FXPreset) {
        switch preset {
        case .silkAndStars:
            showTrail = true
            showParticles = true
            showRipples = true
        case .silkOnly:
            showTrail = true
            showParticles = false
            showRipples = true
        case .starsOnly:
            showTrail = false
            showParticles = true
            showRipples = true
        }
    }

    var currentPreset: FXPreset? {
        switch (showTrail, showParticles, showRipples) {
        case (true, true, true):  return .silkAndStars
        case (true, false, true): return .silkOnly
        case (false, true, true): return .starsOnly
        default: return nil
        }
    }

    private func save() {
        defaults.set(enabled, forKey: Keys.enabled)
        defaults.set(showTrail, forKey: Keys.showTrail)
        defaults.set(showParticles, forKey: Keys.showParticles)
        defaults.set(showRipples, forKey: Keys.showRipples)
        defaults.set(theme.rawValue, forKey: Keys.theme)
        defaults.set(scale.rawValue, forKey: Keys.scale)
    }
}

// MARK: - Simulation Entities

struct TrailPoint {
    var position: NSPoint
    var createdAt: CFTimeInterval
}

struct SparkParticle {
    var position: NSPoint
    var velocity: CGVector
    var createdAt: CFTimeInterval
    var lifetime: CFTimeInterval
    var radius: CGFloat
    var colorPhase: CGFloat
    var isStar: Bool
}

enum RippleKind {
    case leftClick
    case rightClick
}

struct ClickRipple {
    var position: NSPoint
    var createdAt: CFTimeInterval
    var duration: CFTimeInterval
    var kind: RippleKind
    var colorPhase: CGFloat
}

// MARK: - Shared FX State

final class FXState {
    var trail: [TrailPoint] = []
    var particles: [SparkParticle] = []
    var ripples: [ClickRipple] = []
    var currentTime: CFTimeInterval = CACurrentMediaTime()
}
