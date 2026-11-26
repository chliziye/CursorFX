import Cocoa
import QuartzCore

final class OverlayView: NSView {
    weak var state: FXState?
    var screenOrigin: NSPoint = .zero

    // MARK: - Iridescent Silk Trail (14 finely tapered buckets)
    private let trailBuckets = 14
    private var trailGlowLayers: [CAShapeLayer] = []
    private var trailMidLayers: [CAShapeLayer] = []
    private var trailCoreLayers: [CAShapeLayer] = []

    // MARK: - Iridescent Stardust Pool
    private let maxParticles = 40
    private var particleGlowLayers: [CAShapeLayer] = []
    private var particleCoreLayers: [CAShapeLayer] = []
    private var starPath: CGPath!
    private var orbPath: CGPath!

    // MARK: - Glass Ripple Pool
    private let maxRipples = 10
    private var rippleGlowLayers: [CAShapeLayer] = []
    private var rippleMainLayers: [CAShapeLayer] = []
    private var rippleEchoLayers: [CAShapeLayer] = []

    override var isOpaque: Bool { false }
    override var isFlipped: Bool { false }

    override init(frame frameRect: NSRect) {
        super.init(frame: frameRect)
        wantsLayer = true
        let root = CALayer()
        root.backgroundColor = NSColor.clear.cgColor
        root.frame = NSRect(origin: .zero, size: frameRect.size)
        self.layer = root

        buildUnitPaths()
        buildLayers(in: root)
    }

    required init?(coder: NSCoder) {
        fatalError("init(coder:) has not been implemented")
    }

    private func buildUnitPaths() {
        let star = CGMutablePath()
        for idx in 0..<8 {
            let angle = CGFloat(idx) * .pi / 4.0
            let rad: CGFloat = (idx % 2 == 0) ? 2.15 : 0.34
            let pt = CGPoint(x: cos(angle) * rad, y: sin(angle) * rad)
            if idx == 0 { star.move(to: pt) } else { star.addLine(to: pt) }
        }
        star.closeSubpath()
        starPath = star

        orbPath = CGPath(ellipseIn: CGRect(x: -1, y: -1, width: 2, height: 2), transform: nil)
    }

    private func makeStrokeLayer() -> CAShapeLayer {
        let l = CAShapeLayer()
        l.fillColor = nil
        l.lineCap = .round
        l.lineJoin = .round
        l.actions = [
            "path": NSNull(), "strokeColor": NSNull(), "fillColor": NSNull(),
            "lineWidth": NSNull(), "opacity": NSNull(), "hidden": NSNull(),
            "position": NSNull(), "transform": NSNull()
        ]
        return l
    }

    private func buildLayers(in root: CALayer) {
        // 1. Iridescent Silk Trail
        for _ in 0..<trailBuckets {
            let glow = makeStrokeLayer()
            let mid = makeStrokeLayer()
            let core = makeStrokeLayer()
            glow.isHidden = true
            mid.isHidden = true
            core.isHidden = true
            root.addSublayer(glow)
            root.addSublayer(mid)
            root.addSublayer(core)
            trailGlowLayers.append(glow)
            trailMidLayers.append(mid)
            trailCoreLayers.append(core)
        }

        // 2. Stardust Particles
        for _ in 0..<maxParticles {
            let glow = CAShapeLayer()
            glow.path = orbPath
            glow.strokeColor = nil
            glow.isHidden = true
            root.addSublayer(glow)
            particleGlowLayers.append(glow)

            let core = CAShapeLayer()
            core.path = orbPath
            core.strokeColor = nil
            core.isHidden = true
            root.addSublayer(core)
            particleCoreLayers.append(core)
        }

        // 3. Glass Click Ripples
        for _ in 0..<maxRipples {
            let glow = makeStrokeLayer()
            let main = makeStrokeLayer()
            let echo = makeStrokeLayer()
            glow.isHidden = true
            main.isHidden = true
            echo.isHidden = true
            root.addSublayer(glow)
            root.addSublayer(main)
            root.addSublayer(echo)
            rippleGlowLayers.append(glow)
            rippleMainLayers.append(main)
            rippleEchoLayers.append(echo)
        }
    }

    private func toLocal(_ globalPoint: NSPoint) -> NSPoint {
        NSPoint(x: globalPoint.x - screenOrigin.x, y: globalPoint.y - screenOrigin.y)
    }

    // MARK: - GPU Frame Sync

    func syncFrame() {
        guard let state = state else { return }
        let settings = FXSettings.shared
        let now = state.currentTime
        let theme = settings.theme
        let scale = settings.scale.multiplier

        CATransaction.begin()
        CATransaction.setDisableActions(true)

        if !settings.enabled {
            hideAll()
            CATransaction.commit()
            return
        }

        syncTrail(state: state, now: now, theme: theme, scale: scale, enabled: settings.showTrail)
        syncParticles(state: state, now: now, theme: theme, scale: scale, enabled: settings.showParticles)
        syncRipples(state: state, now: now, theme: theme, scale: scale, enabled: settings.showRipples)

        CATransaction.commit()
    }

    private func hideAll() {
        for i in 0..<trailBuckets {
            trailGlowLayers[i].isHidden = true
            trailMidLayers[i].isHidden = true
            trailCoreLayers[i].isHidden = true
        }
        for i in 0..<maxParticles {
            particleGlowLayers[i].isHidden = true
            particleCoreLayers[i].isHidden = true
        }
        for i in 0..<maxRipples {
            rippleGlowLayers[i].isHidden = true
            rippleMainLayers[i].isHidden = true
            rippleEchoLayers[i].isHidden = true
        }
    }

    // MARK: - Iridescent Silk Trail Sync

    private func syncTrail(state: FXState, now: CFTimeInterval, theme: FXTheme, scale: CGFloat, enabled: Bool) {
        let points = state.trail
        guard enabled && points.count >= 2 else {
            for i in 0..<trailBuckets {
                if !trailGlowLayers[i].isHidden {
                    trailGlowLayers[i].isHidden = true
                    trailMidLayers[i].isHidden = true
                    trailCoreLayers[i].isHidden = true
                }
            }
            return
        }

        let maxAge: CFTimeInterval = 0.24
        let segCount = points.count - 1
        let core = theme.coreHighlightColor
        let viewBounds = bounds.insetBy(dx: -80, dy: -80)
        let timePhase = CGFloat(now * 0.32)

        for b in 0..<trailBuckets {
            let startIdx = (b * segCount) / trailBuckets
            let endIdx = max(startIdx, ((b + 1) * segCount) / trailBuckets)

            if startIdx >= segCount || endIdx <= startIdx {
                trailGlowLayers[b].isHidden = true
                trailMidLayers[b].isHidden = true
                trailCoreLayers[b].isHidden = true
                continue
            }

            let path = CGMutablePath()
            var hasVisible = false

            for i in startIdx..<endIdx {
                let p0 = toLocal(points[i].position)
                let p1 = toLocal(points[i + 1].position)
                if viewBounds.contains(p0) || viewBounds.contains(p1) {
                    path.move(to: p0)
                    path.addLine(to: p1)
                    hasVisible = true
                }
            }

            if !hasVisible {
                trailGlowLayers[b].isHidden = true
                trailMidLayers[b].isHidden = true
                trailCoreLayers[b].isHidden = true
                continue
            }

            let midIdx = min(points.count - 1, (startIdx + endIdx) / 2)
            let age = now - points[midIdx].createdAt
            let life = max(0.0, min(1.0, 1.0 - age / maxAge))
            let t = CGFloat(b + 1) / CGFloat(trailBuckets)
            let weight = CGFloat(pow(life, 1.2)) * pow(t, 1.3)

            if weight <= 0.02 {
                trailGlowLayers[b].isHidden = true
                trailMidLayers[b].isHidden = true
                trailCoreLayers[b].isHidden = true
                continue
            }

            let segColor = theme.sampleColor(at: timePhase + (1.0 - t) * 0.65)

            let glow = trailGlowLayers[b]
            glow.isHidden = false
            glow.path = path
            glow.strokeColor = segColor.withAlphaComponent(0.22 * weight).cgColor
            glow.lineWidth = (8.0 * weight + 0.9) * scale

            let mid = trailMidLayers[b]
            mid.isHidden = false
            mid.path = path
            mid.strokeColor = segColor.withAlphaComponent(0.64 * weight).cgColor
            mid.lineWidth = (2.8 * weight + 0.5) * scale

            let coreLayer = trailCoreLayers[b]
            coreLayer.isHidden = false
            coreLayer.path = path
            coreLayer.strokeColor = core.withAlphaComponent(0.84 * weight).cgColor
            coreLayer.lineWidth = (1.05 * weight + 0.25) * scale
        }
    }

    // MARK: - Iridescent Stardust Sync

    private func syncParticles(state: FXState, now: CFTimeInterval, theme: FXTheme, scale: CGFloat, enabled: Bool) {
        let particles = enabled ? state.particles : []
        let viewBounds = bounds.insetBy(dx: -30, dy: -30)
        var used = 0

        for p in particles {
            if used >= maxParticles { break }
            let local = toLocal(p.position)
            if !viewBounds.contains(local) { continue }

            let progress = CGFloat((now - p.createdAt) / p.lifetime)
            if progress < 0 || progress >= 1 { continue }

            let fadeIn = min(1.0, progress / 0.12)
            let alpha = Float(fadeIn * pow(1.0 - progress, 1.65))
            let r = p.radius * scale * (1.0 - 0.45 * progress)
            let color = theme.sampleColor(at: p.colorPhase)

            let glow = particleGlowLayers[used]
            glow.isHidden = false
            glow.position = local
            glow.transform = CATransform3DMakeScale(r * 2.6, r * 2.6, 1)
            glow.fillColor = color.cgColor
            glow.opacity = 0.34 * alpha

            let core = particleCoreLayers[used]
            core.isHidden = false
            core.path = p.isStar ? starPath : orbPath
            core.position = local
            core.transform = CATransform3DMakeScale(r * 0.85, r * 0.85, 1)
            core.fillColor = theme.coreHighlightColor.cgColor
            core.opacity = 0.90 * alpha

            used += 1
        }

        for i in used..<maxParticles {
            if !particleGlowLayers[i].isHidden {
                particleGlowLayers[i].isHidden = true
                particleCoreLayers[i].isHidden = true
            }
        }
    }

    // MARK: - Prism Glass Ripple Sync

    private func syncRipples(state: FXState, now: CFTimeInterval, theme: FXTheme, scale: CGFloat, enabled: Bool) {
        let ripples = enabled ? state.ripples : []
        let viewBounds = bounds.insetBy(dx: -120, dy: -120)
        var used = 0

        for ripple in ripples {
            if used >= maxRipples { break }
            let local = toLocal(ripple.position)
            if !viewBounds.contains(local) { continue }

            let progress = CGFloat((now - ripple.createdAt) / ripple.duration)
            if progress < 0 || progress >= 1 { continue }

            let eased = 1.0 - pow(1.0 - progress, 3.2)
            let fade = pow(1.0 - progress, 1.55)

            let color = (ripple.kind == .rightClick)
                ? theme.rightClickColor
                : theme.sampleColor(at: ripple.colorPhase + progress * 0.25)
            let echoColor = theme.sampleColor(at: ripple.colorPhase + 0.45)

            let maxRadius: CGFloat = (ripple.kind == .rightClick ? 44.0 : 40.0) * scale
            let radius = (5.0 * scale) + eased * maxRadius
            let circlePath = CGPath(ellipseIn: CGRect(x: -radius, y: -radius, width: radius * 2, height: radius * 2), transform: nil)

            let glow = rippleGlowLayers[used]
            glow.isHidden = false
            glow.position = local
            glow.path = circlePath
            glow.strokeColor = color.withAlphaComponent(0.28 * fade).cgColor
            glow.lineWidth = (6.0 * (1.0 - 0.5 * progress)) * scale

            let main = rippleMainLayers[used]
            main.isHidden = false
            main.position = local
            main.path = circlePath
            main.strokeColor = color.withAlphaComponent(0.88 * fade).cgColor
            main.lineWidth = (1.75 * (1.0 - 0.45 * progress)) * scale

            let echo = rippleEchoLayers[used]
            if progress < 0.74 {
                let ip = progress / 0.74
                let ie = 1.0 - pow(1.0 - ip, 2.6)
                let ifa = pow(1.0 - ip, 1.8)
                let ir = (3.0 * scale) + ie * (maxRadius * 0.60)
                echo.isHidden = false
                echo.position = local
                echo.path = CGPath(ellipseIn: CGRect(x: -ir, y: -ir, width: ir * 2, height: ir * 2), transform: nil)
                echo.strokeColor = echoColor.withAlphaComponent(0.75 * ifa).cgColor
                echo.lineWidth = 1.15 * scale
            } else {
                echo.isHidden = true
            }

            used += 1
        }

        for i in used..<maxRipples {
            if !rippleGlowLayers[i].isHidden {
                rippleGlowLayers[i].isHidden = true
                rippleMainLayers[i].isHidden = true
                rippleEchoLayers[i].isHidden = true
            }
        }
    }
}
