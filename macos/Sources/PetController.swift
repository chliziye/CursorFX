import Cocoa
import QuartzCore

// MARK: - Passive Autonomous Duck Behaviors & Soft Emotes

enum PetBehavior {
    case idle
    case walk
    case run
    case happy
    case eat
    case roll
    case stretch
    case bark
    case curious
    case yawn
    case sleep
    case drag
    case fall

    var chineseDescription: String {
        switch self {
        case .idle:    return "站在屏幕底边毛茸茸地发呆"
        case .walk:    return "摇摇摆摆地迈小碎步散步"
        case .run:     return "扑腾小翅膀撒欢飞奔"
        case .happy:   return "开心地原地蹦跶"
        case .eat:     return "低头在小饭盆里吧唧吧唧干饭"
        case .roll:    return "翻起毛茸茸小肚皮四脚朝天打滚"
        case .stretch: return "踮脚举起小翅膀伸大懒腰"
        case .bark:    return "举起小翅膀叽叽嘎嘎打招呼"
        case .curious: return "歪着毛茸茸小脑袋圆眼偷瞄"
        case .yawn:    return "犯困张大小粉嘴打哈欠"
        case .sleep:   return "蜷成一团蒲公英黄毛球打盹"
        case .drag:    return "正被主人拎在半空扑腾小翅膀"
        case .fall:    return "正从半空轻盈落回地面"
        }
    }
}

// MARK: - Non-Activating Transparent Pet Panel

private final class PetPanel: NSPanel {
    override var canBecomeKey: Bool { false }
    override var canBecomeMain: Bool { false }
}

enum PetEmoteKind {
    case heart
    case zzz
    case star
    case note
    case question
}

struct PetEmote {
    var kind: PetEmoteKind
    var offsetX: CGFloat
    var offsetY: CGFloat
    var vx: CGFloat
    var vy: CGFloat
    var createdAt: CFTimeInterval
    var lifetime: CFTimeInterval
    var scale: CGFloat
}

// MARK: - Click-Through Soft Emotes & Occasional AI Speech Bubble Overlay

private final class PetEmoteOverlayView: NSView {
    var emotes: [PetEmote] = []
    var currentTime: CFTimeInterval = CACurrentMediaTime()
    var spriteSide: CGFloat = 74.0
    var bubbleText: String?
    var bubbleAlpha: CGFloat = 0.0
    var bubbleShiftX: CGFloat = 0.0

    override var isOpaque: Bool { false }
    override var isFlipped: Bool { true }
    override func hitTest(_ point: NSPoint) -> NSView? { nil }

    override func draw(_ dirtyRect: NSRect) {
        let hasBubble = (bubbleText != nil && bubbleAlpha > 0.02)
        guard !emotes.isEmpty || hasBubble else { return }
        guard let ctx = NSGraphicsContext.current?.cgContext else { return }
        let side = spriteSide
        let cx = bounds.midX
        let footY: CGFloat = bounds.height - 6.0

        for emote in emotes {
            let progress = CGFloat((currentTime - emote.createdAt) / emote.lifetime)
            if progress < 0 || progress >= 1 { continue }
            let fadeIn = min(1.0, progress / 0.20)
            let fadeOut = pow(1.0 - progress, 1.35)
            let alpha = fadeIn * fadeOut * 0.90
            let ex = cx + emote.offsetX
            let ey = footY - side * 0.86 - emote.offsetY

            switch emote.kind {
            case .heart:
                drawHeart(ctx: ctx, center: CGPoint(x: ex, y: ey), size: 5.2 * emote.scale, alpha: alpha)
            case .star:
                drawSparkStar(ctx: ctx, center: CGPoint(x: ex, y: ey), size: 4.8 * emote.scale, alpha: alpha)
            case .zzz:
                drawOutlinedGlyph(
                    text: "z",
                    center: CGPoint(x: ex, y: ey),
                    fontSize: 9.5 * emote.scale * (0.85 + 0.35 * progress),
                    color: NSColor(srgbRed: 0.44, green: 0.68, blue: 0.98, alpha: alpha),
                    alpha: alpha
                )
            case .note:
                drawOutlinedGlyph(
                    text: "♪",
                    center: CGPoint(x: ex, y: ey),
                    fontSize: 10.5 * emote.scale,
                    color: NSColor(srgbRed: 0.98, green: 0.48, blue: 0.56, alpha: alpha),
                    alpha: alpha
                )
            case .question:
                drawOutlinedGlyph(
                    text: "?",
                    center: CGPoint(x: ex, y: ey),
                    fontSize: 10.5 * emote.scale,
                    color: NSColor(srgbRed: 0.95, green: 0.55, blue: 0.22, alpha: alpha),
                    alpha: alpha
                )
            }
        }

        if let text = bubbleText, bubbleAlpha > 0.02 {
            drawSpeechBubble(ctx: ctx, text: text, cx: cx, shiftX: bubbleShiftX, bottomY: footY - side - 8.0, alpha: bubbleAlpha)
        }
    }

    private func drawOutlinedGlyph(text: String, center: CGPoint, fontSize: CGFloat, color: NSColor, alpha: CGFloat) {
        let font = NSFont.systemFont(ofSize: fontSize, weight: .bold)
        let str = NSAttributedString(string: text, attributes: [.font: font, .foregroundColor: color])
        let sz = str.size()
        let haloAttrs: [NSAttributedString.Key: Any] = [
            .font: font,
            .foregroundColor: NSColor(white: 1.0, alpha: alpha * 0.92),
            .strokeWidth: 4.5,
            .strokeColor: NSColor(white: 1.0, alpha: alpha * 0.92)
        ]
        let origin = NSPoint(x: center.x - sz.width * 0.5, y: center.y - sz.height * 0.5)
        NSAttributedString(string: text, attributes: haloAttrs).draw(at: origin)
        str.draw(at: origin)
    }

    private func drawHeart(ctx: CGContext, center: CGPoint, size: CGFloat, alpha: CGFloat) {
        ctx.saveGState()
        ctx.translateBy(x: center.x, y: center.y)
        ctx.scaleBy(x: 1.0, y: -1.0)
        let s = size
        let path = CGMutablePath()
        path.move(to: CGPoint(x: 0, y: -s * 0.72))
        path.addCurve(to: CGPoint(x: -s, y: s * 0.25), control1: CGPoint(x: -s * 0.85, y: -s * 0.32), control2: CGPoint(x: -s, y: -s * 0.02))
        path.addCurve(to: CGPoint(x: 0, y: s * 0.35), control1: CGPoint(x: -s, y: s * 0.85), control2: CGPoint(x: -s * 0.2, y: s * 0.88))
        path.addCurve(to: CGPoint(x: s, y: s * 0.25), control1: CGPoint(x: s * 0.2, y: s * 0.88), control2: CGPoint(x: s, y: s * 0.85))
        path.addCurve(to: CGPoint(x: 0, y: -s * 0.72), control1: CGPoint(x: s, y: -s * 0.02), control2: CGPoint(x: s * 0.85, y: -s * 0.32))
        path.closeSubpath()

        ctx.setFillColor(NSColor(srgbRed: 1.0, green: 0.44, blue: 0.56, alpha: alpha).cgColor)
        ctx.addPath(path)
        ctx.fillPath()
        ctx.setStrokeColor(NSColor(white: 1.0, alpha: alpha * 0.85).cgColor)
        ctx.setLineWidth(1.0)
        ctx.addPath(path)
        ctx.strokePath()
        ctx.restoreGState()
    }

    private func drawSparkStar(ctx: CGContext, center: CGPoint, size: CGFloat, alpha: CGFloat) {
        ctx.saveGState()
        ctx.translateBy(x: center.x, y: center.y)
        let path = CGMutablePath()
        for i in 0..<8 {
            let angle = CGFloat(i) * .pi / 4.0
            let r: CGFloat = (i % 2 == 0) ? size : size * 0.30
            let pt = CGPoint(x: cos(angle) * r, y: sin(angle) * r)
            if i == 0 { path.move(to: pt) } else { path.addLine(to: pt) }
        }
        path.closeSubpath()
        ctx.setFillColor(NSColor(srgbRed: 1.0, green: 0.82, blue: 0.30, alpha: alpha).cgColor)
        ctx.addPath(path)
        ctx.fillPath()
        ctx.restoreGState()
    }

    private func drawSpeechBubble(ctx: CGContext, text: String, cx: CGFloat, shiftX: CGFloat, bottomY: CGFloat, alpha: CGFloat) {
        let paragraph = NSMutableParagraphStyle()
        paragraph.alignment = .center
        paragraph.lineBreakMode = .byCharWrapping
        paragraph.lineSpacing = 1.5

        let attrs: [NSAttributedString.Key: Any] = [
            .font: NSFont.systemFont(ofSize: 11.5, weight: .medium),
            .foregroundColor: NSColor(srgbRed: 0.24, green: 0.18, blue: 0.14, alpha: alpha),
            .paragraphStyle: paragraph
        ]

        let maxTextW = min(bounds.width - 28.0, 188.0)
        let attributed = NSAttributedString(string: text, attributes: attrs)
        let measured = attributed.boundingRect(
            with: NSSize(width: maxTextW, height: 54.0),
            options: [.usesLineFragmentOrigin, .usesFontLeading]
        )

        let padX: CGFloat = 10.0
        let padY: CGFloat = 6.0
        let bw = min(bounds.width - 8.0, ceil(measured.width) + padX * 2)
        let bh = min(56.0, ceil(measured.height) + padY * 2)
        let bx = max(4.0, min(bounds.width - bw - 4.0, cx + shiftX - bw * 0.5))
        let by = max(4.0, bottomY - bh)
        let rect = CGRect(x: bx, y: by, width: bw, height: bh)
        let radius = min(12.0, bh * 0.5)

        ctx.saveGState()
        let pill = CGPath(roundedRect: rect, cornerWidth: radius, cornerHeight: radius, transform: nil)
        ctx.setFillColor(NSColor(srgbRed: 1.0, green: 0.99, blue: 0.96, alpha: 0.96 * alpha).cgColor)
        ctx.addPath(pill)
        ctx.fillPath()

        ctx.setStrokeColor(NSColor(srgbRed: 0.45, green: 0.62, blue: 0.80, alpha: 0.48 * alpha).cgColor)
        ctx.setLineWidth(1.0)
        ctx.addPath(pill)
        ctx.strokePath()

        let tailX = max(bx + 12.0, min(bx + bw - 12.0, cx))
        let tri = CGMutablePath()
        tri.move(to: CGPoint(x: tailX - 4.5, y: by + bh - 0.5))
        tri.addLine(to: CGPoint(x: tailX + 4.5, y: by + bh - 0.5))
        tri.addLine(to: CGPoint(x: tailX, y: by + bh + 4.5))
        tri.closeSubpath()
        ctx.setFillColor(NSColor(srgbRed: 1.0, green: 0.99, blue: 0.96, alpha: 0.96 * alpha).cgColor)
        ctx.addPath(tri)
        ctx.fillPath()
        ctx.restoreGState()

        let textRect = NSRect(
            x: rect.minX + padX,
            y: rect.minY + (rect.height - measured.height) * 0.5,
            width: rect.width - padX * 2,
            height: ceil(measured.height) + 2.0
        )
        attributed.draw(with: textRect, options: [.usesLineFragmentOrigin, .usesFontLeading])
    }
}

// MARK: - GPU Layer-Backed Draggable Pet Canvas View (Bubble & Margins Stay Click-Through)

final class PetCanvasView: NSView {
    weak var controller: PetController?

    private let shadowLayer = CAShapeLayer()
    private let spriteLayer = CALayer()
    private let emoteOverlay = PetEmoteOverlayView(frame: .zero)
    private var lastSpriteKey: String = ""
    private var hadOverlayContent: Bool = false

    private var dragStartMouse: NSPoint = .zero
    private var dragStartOrigin: NSPoint = .zero
    private var lastDragMouse: NSPoint = .zero
    private var lastDragTime: CFTimeInterval = 0
    private var isDraggingPet: Bool = false

    var spriteSide: CGFloat = 74.0 {
        didSet {
            emoteOverlay.spriteSide = spriteSide
            updateBaseLayerGeometry()
        }
    }

    override var isOpaque: Bool { false }

    override func acceptsFirstMouse(for event: NSEvent?) -> Bool {
        true
    }

    private func duckHitRect() -> NSRect {
        let cx = bounds.midX
        let bottomPad: CGFloat = 4.0
        let w = spriteSide * 0.86
        let h = spriteSide * 0.96
        return NSRect(x: cx - w * 0.5, y: bottomPad, width: w, height: h)
    }

    override func hitTest(_ point: NSPoint) -> NSView? {
        let local = convert(point, from: superview)
        return duckHitRect().contains(local) ? self : nil
    }

    override func mouseDown(with event: NSEvent) {
        dragStartMouse = NSEvent.mouseLocation
        lastDragMouse = dragStartMouse
        lastDragTime = CACurrentMediaTime()
        dragStartOrigin = window?.frame.origin ?? .zero
        isDraggingPet = false
    }

    override func mouseDragged(with event: NSEvent) {
        let mouse = NSEvent.mouseLocation
        let dx = mouse.x - dragStartMouse.x
        let dy = mouse.y - dragStartMouse.y

        if !isDraggingPet && hypot(dx, dy) > 3.0 {
            isDraggingPet = true
            controller?.beginDrag()
        }

        if isDraggingPet {
            let now = CACurrentMediaTime()
            let dt = max(now - lastDragTime, 0.008)
            let vx = (mouse.x - lastDragMouse.x) / CGFloat(dt)
            lastDragMouse = mouse
            lastDragTime = now

            let newOrigin = NSPoint(x: dragStartOrigin.x + dx, y: dragStartOrigin.y + dy)
            controller?.updateDrag(origin: newOrigin, velocityX: vx)
        }
    }

    override func mouseUp(with event: NSEvent) {
        if isDraggingPet {
            isDraggingPet = false
            controller?.endDrag()
        }
    }

    override init(frame frameRect: NSRect) {
        super.init(frame: frameRect)
        wantsLayer = true
        let root = CALayer()
        root.backgroundColor = NSColor.clear.cgColor
        root.frame = NSRect(origin: .zero, size: frameRect.size)
        self.layer = root

        let noActions: [String: CAAction] = [
            "contents": NSNull(), "bounds": NSNull(), "position": NSNull(),
            "transform": NSNull(), "opacity": NSNull(), "hidden": NSNull(),
            "path": NSNull(), "fillColor": NSNull()
        ]

        shadowLayer.actions = noActions
        shadowLayer.fillColor = NSColor(srgbRed: 0.14, green: 0.08, blue: 0.08, alpha: 0.20).cgColor
        shadowLayer.anchorPoint = CGPoint(x: 0.5, y: 0.5)
        root.addSublayer(shadowLayer)

        spriteLayer.actions = noActions
        spriteLayer.anchorPoint = CGPoint(x: 0.5, y: 0.0)
        spriteLayer.contentsGravity = .resizeAspect
        spriteLayer.minificationFilter = .trilinear
        spriteLayer.magnificationFilter = .linear
        spriteLayer.contentsScale = NSScreen.main?.backingScaleFactor ?? 2.0
        root.addSublayer(spriteLayer)

        emoteOverlay.frame = NSRect(origin: .zero, size: frameRect.size)
        emoteOverlay.autoresizingMask = [.width, .height]
        emoteOverlay.isHidden = true
        addSubview(emoteOverlay)

        updateBaseLayerGeometry()
    }

    required init?(coder: NSCoder) {
        fatalError("init(coder:) has not been implemented")
    }

    override func setFrameSize(_ newSize: NSSize) {
        super.setFrameSize(newSize)
        emoteOverlay.frame = NSRect(origin: .zero, size: newSize)
        updateBaseLayerGeometry()
    }

    private func updateBaseLayerGeometry() {
        let side = spriteSide
        let sw = side * 0.52
        let sh = side * 0.11
        CATransaction.begin()
        CATransaction.setDisableActions(true)
        shadowLayer.bounds = CGRect(x: 0, y: 0, width: sw, height: sh)
        shadowLayer.path = CGPath(ellipseIn: shadowLayer.bounds, transform: nil)
        shadowLayer.position = CGPoint(x: bounds.midX, y: 6.0 + sh * 0.15)
        spriteLayer.bounds = CGRect(x: 0, y: 0, width: side, height: side)
        CATransaction.commit()
    }

    func syncVisuals(
        spriteKey: String,
        spriteImage: CGImage?,
        facingRight: Bool,
        scaleX: CGFloat,
        scaleY: CGFloat,
        offsetY: CGFloat,
        rotationDeg: CGFloat,
        shadowScale: CGFloat,
        emotes: [PetEmote],
        now: CFTimeInterval,
        bubbleText: String?,
        bubbleAlpha: CGFloat,
        bubbleShiftX: CGFloat
    ) {
        let cx = bounds.midX
        let footY: CGFloat = 6.0

        CATransaction.begin()
        CATransaction.setDisableActions(true)

        if spriteKey != lastSpriteKey {
            lastSpriteKey = spriteKey
            spriteLayer.contents = spriteImage
        }

        if shadowScale <= 0.05 {
            shadowLayer.isHidden = true
        } else {
            shadowLayer.isHidden = false
            shadowLayer.position = CGPoint(x: cx, y: footY + spriteSide * 0.02)
            shadowLayer.opacity = Float(shadowScale)
            shadowLayer.transform = CATransform3DMakeScale(shadowScale, shadowScale, 1.0)
        }

        spriteLayer.position = CGPoint(x: cx, y: footY + offsetY)
        var t = CATransform3DIdentity
        if abs(rotationDeg) > 0.05 {
            t = CATransform3DRotate(t, rotationDeg * .pi / 180.0, 0, 0, 1)
        }
        let flipX: CGFloat = facingRight ? 1.0 : -1.0
        t = CATransform3DScale(t, flipX * scaleX, scaleY, 1.0)
        spriteLayer.transform = t

        CATransaction.commit()

        let hasOverlay = !emotes.isEmpty || (bubbleText != nil && bubbleAlpha > 0.02)
        if hasOverlay {
            emoteOverlay.isHidden = false
            emoteOverlay.emotes = emotes
            emoteOverlay.currentTime = now
            emoteOverlay.bubbleText = bubbleText
            emoteOverlay.bubbleAlpha = bubbleAlpha
            emoteOverlay.bubbleShiftX = bubbleShiftX
            emoteOverlay.needsDisplay = true
            hadOverlayContent = true
        } else if hadOverlayContent {
            emoteOverlay.emotes = []
            emoteOverlay.bubbleText = nil
            emoteOverlay.bubbleAlpha = 0
            emoteOverlay.isHidden = true
            hadOverlayContent = false
        }
    }
}

// MARK: - 100% Click-Through Autonomous Duck Pet + Occasional Bailian AI Remarks

final class PetController: NSObject {
    private var window: PetPanel?
    private var canvasView: PetCanvasView?
    private var sprites: [String: CGImage] = [:]

    private var behavior: PetBehavior = .idle
    private var stateStartTime: CFTimeInterval = CACurrentMediaTime()
    private var stateDuration: CFTimeInterval = 2.0
    private var nextDecisionTime: CFTimeInterval = CACurrentMediaTime() + 2.4
    private var lastActivityTime: CFTimeInterval = CACurrentMediaTime()
    private var lastZzzTime: CFTimeInterval = 0
    private var lastCuriousTime: CFTimeInterval = -20
    private var lastEatSparkTime: CFTimeInterval = 0
    private var lastRenderTime: CFTimeInterval = 0

    // Drag & gravity bounce physics
    private var fallVelocityY: CGFloat = 0
    private var landSquashStart: CFTimeInterval = -10
    private var dragTiltDeg: CGFloat = 0
    private var targetDragTiltDeg: CGFloat = 0

    // Occasional Bailian AI Speech scheduling & user activity tracking
    private var nextChatTime: CFTimeInterval = 0
    private var lastUserMousePos: NSPoint = NSEvent.mouseLocation
    private var lastUserMoveTime: CFTimeInterval = CACurrentMediaTime()
    private var activeSessionStart: CFTimeInterval = CACurrentMediaTime()
    private var bubbleText: String?
    private var bubbleStartTime: CFTimeInterval = -20
    private var bubbleDuration: CFTimeInterval = 5.6

    // World coordinates of the duck's bottom-center foot point
    private var posX: CGFloat = 0
    private var posY: CGFloat = 0
    private var targetX: CGFloat = 0
    private var facingRight: Bool = true
    private var emotes: [PetEmote] = []

    private var windowWidth: CGFloat { max(224.0, FXSettings.shared.petSize.spriteSide + 56.0) }
    private var windowHeight: CGFloat { FXSettings.shared.petSize.spriteSide + 70.0 }

    override init() {
        super.init()
        PetAgentClient.shared.ensureConfigFileExists()
        loadSprites()
        resetToDefaultFloorPosition()
        setupWindow()
        scheduleInitialChat()
        applyVisibility()
    }

    func shutdown() {
        window?.orderOut(nil)
        window = nil
        canvasView = nil
    }

    // MARK: - Asset Loading (12 Hatted Yellow Duck Poses)

    private func loadCGImage(from url: URL) -> CGImage? {
        guard let nsImg = NSImage(contentsOf: url) else { return nil }
        return nsImg.cgImage(forProposedRect: nil, context: nil, hints: nil)
    }

    private func loadSprites() {
        let names = [
            "idle", "walk1", "walk2", "run",
            "happy", "eat", "roll", "stretch",
            "bark", "curious", "yawn", "sleep"
        ]
        for name in names {
            if let url = Bundle.main.url(forResource: name, withExtension: "png", subdirectory: "Pet"),
               let cg = loadCGImage(from: url) {
                sprites[name] = cg
            }
        }
    }

    // MARK: - 100% Click-Through Window Setup

    private func setupWindow() {
        let rect = frameForFootPoint(x: posX, y: posY)
        let win = PetPanel(
            contentRect: rect,
            styleMask: [.borderless, .nonactivatingPanel],
            backing: .buffered,
            defer: false
        )
        win.isOpaque = false
        win.backgroundColor = .clear
        win.hasShadow = false
        win.hidesOnDeactivate = false
        win.ignoresMouseEvents = false
        win.level = .floating
        win.collectionBehavior = [
            .canJoinAllSpaces,
            .fullScreenAuxiliary,
            .ignoresCycle
        ]

        let view = PetCanvasView(frame: NSRect(origin: .zero, size: rect.size))
        view.controller = self
        view.spriteSide = FXSettings.shared.petSize.spriteSide
        win.contentView = view

        window = win
        canvasView = view
    }

    private func frameForFootPoint(x: CGFloat, y: CGFloat) -> NSRect {
        let w = windowWidth
        let h = windowHeight
        return NSRect(x: round(x - w * 0.5), y: round(y - 6.0), width: w, height: h)
    }

    private func currentScreen(near point: NSPoint? = nil) -> NSScreen {
        let pt = point ?? NSPoint(x: posX, y: posY + 20.0)
        for screen in NSScreen.screens {
            if screen.frame.contains(pt) {
                return screen
            }
        }
        return NSScreen.main ?? NSScreen.screens.first!
    }

    private func activeHorizontalBounds(in vf: NSRect, margin: CGFloat) -> (minX: CGFloat, maxX: CGFloat) {
        let minX = vf.minX + margin
        let maxX = max(minX, vf.midX - margin)
        return (minX, maxX)
    }

    func resetToDefaultFloorPosition() {
        let settings = FXSettings.shared
        let side = settings.petSize.spriteSide
        if settings.petMode == .stay && settings.hasSavedPetPos {
            let saved = NSPoint(x: CGFloat(settings.savedPetX), y: CGFloat(settings.savedPetY))
            let screen = currentScreen(near: saved)
            let vf = screen.visibleFrame
            let bounds = activeHorizontalBounds(in: vf, margin: side * 0.45)
            posX = min(max(saved.x, bounds.minX), bounds.maxX)
            posY = min(max(saved.y, vf.minY), vf.maxY - side)
        } else {
            let screen = NSScreen.main ?? NSScreen.screens.first!
            let vf = screen.visibleFrame
            let bounds = activeHorizontalBounds(in: vf, margin: side * 0.55)
            posX = min(max(vf.minX + max(130.0, side * 1.7), bounds.minX), bounds.maxX)
            posY = vf.minY
        }
        targetX = posX
        behavior = .idle
        stateStartTime = CACurrentMediaTime()
        lastActivityTime = stateStartTime
        nextDecisionTime = stateStartTime + 2.4
        updateWindowFrame()
    }

    func handleScreensChanged() {
        let screen = currentScreen()
        let vf = screen.visibleFrame
        let bounds = activeHorizontalBounds(in: vf, margin: FXSettings.shared.petSize.spriteSide * 0.55)
        posX = min(max(posX, bounds.minX), bounds.maxX)
        if FXSettings.shared.petMode != .stay {
            posY = vf.minY
        } else {
            posY = min(max(posY, vf.minY), vf.maxY - FXSettings.shared.petSize.spriteSide)
        }
        updateWindowFrame()
    }

    func applyVisibility() {
        guard let window = window else { return }
        if FXSettings.shared.showPet {
            updateWindowFrame()
            window.orderFrontRegardless()
            lastRenderTime = 0
        } else {
            window.orderOut(nil)
            bubbleText = nil
        }
    }

    func applySizeChange() {
        canvasView?.spriteSide = FXSettings.shared.petSize.spriteSide
        updateWindowFrame()
        lastRenderTime = 0
    }

    func applyModeChange() {
        let now = CACurrentMediaTime()
        lastActivityTime = now
        if behavior == .sleep && FXSettings.shared.petMode == .follow {
            startStretch(now: now)
        } else {
            nextDecisionTime = now + 0.8
        }
        if FXSettings.shared.petMode != .stay {
            let floorY = currentScreen().visibleFrame.minY
            if posY > floorY + 2.0 {
                behavior = .fall
                fallVelocityY = 0
                stateStartTime = now
            }
        }
        lastRenderTime = 0
    }

    // MARK: - Smooth Drag Support

    func beginDrag() {
        let now = CACurrentMediaTime()
        behavior = .drag
        stateStartTime = now
        lastActivityTime = now
        dragTiltDeg = 0
        targetDragTiltDeg = 0
        lastRenderTime = 0
    }

    func updateDrag(origin: NSPoint, velocityX: CGFloat) {
        posX = origin.x + windowWidth * 0.5
        posY = origin.y + 6.0
        targetDragTiltDeg = max(-18.0, min(18.0, -velocityX * 0.015))
        if abs(velocityX) > 45.0 {
            facingRight = velocityX > 0
        }
        updateWindowFrame()
    }

    func endDrag() {
        let now = CACurrentMediaTime()
        lastActivityTime = now
        let screen = currentScreen()
        let vf = screen.visibleFrame
        let bounds = activeHorizontalBounds(in: vf, margin: FXSettings.shared.petSize.spriteSide * 0.45)
        posX = min(max(posX, bounds.minX), bounds.maxX)

        if FXSettings.shared.petMode == .stay {
            posY = min(max(posY, vf.minY), vf.maxY - FXSettings.shared.petSize.spriteSide)
            FXSettings.shared.hasSavedPetPos = true
            FXSettings.shared.savedPetX = Double(posX)
            FXSettings.shared.savedPetY = Double(posY)
            behavior = .idle
            stateStartTime = now
            landSquashStart = now
            nextDecisionTime = now + Double.random(in: 2.5...5.0)
            updateWindowFrame()
        } else if posY > vf.minY + 3.0 {
            behavior = .fall
            fallVelocityY = 0
            stateStartTime = now
        } else {
            posY = vf.minY
            behavior = .idle
            stateStartTime = now
            landSquashStart = now
            nextDecisionTime = now + Double.random(in: 2.0...4.0)
            updateWindowFrame()
        }
        lastRenderTime = 0
    }

    func applyChatFreqChange() {
        let now = CACurrentMediaTime()
        let freq = FXSettings.shared.petChatFreq
        if freq == .off {
            nextChatTime = 0
            bubbleText = nil
        } else {
            nextChatTime = now + freq.nextIntervalSeconds()
        }
        lastRenderTime = 0
    }

    private func scheduleInitialChat() {
        let freq = FXSettings.shared.petChatFreq
        if freq == .off {
            nextChatTime = 0
        } else {
            // Gentle first remark ~40s after launch, then low-frequency interval
            nextChatTime = CACurrentMediaTime() + 40.0
        }
    }

    func speakNowFromMenu() {
        let now = CACurrentMediaTime()
        triggerAgentRemark(now: now, force: true)
    }

    private func triggerAgentRemark(now: CFTimeInterval, force: Bool) {
        let freq = FXSettings.shared.petChatFreq
        if !force && freq == .off { return }

        if freq != .off {
            nextChatTime = now + freq.nextIntervalSeconds()
        }

        let activeMins = max(1, Int((now - activeSessionStart) / 60.0))
        let stateDesc = behavior.chineseDescription

        PetAgentClient.shared.generateRemark(duckState: stateDesc, activeMinutes: activeMins) { [weak self] line in
            guard let self = self, FXSettings.shared.showPet else { return }
            let t = CACurrentMediaTime()
            self.bubbleText = line
            self.bubbleStartTime = t
            self.bubbleDuration = 6.5
            if self.behavior == .idle {
                if Bool.random() {
                    self.startBark(now: t)
                } else {
                    self.startCurious(now: t)
                }
            }
            self.lastRenderTime = 0
        }
    }

    private func updateWindowFrame() {
        guard let window = window else { return }
        let rect = frameForFootPoint(x: posX, y: posY)
        window.setFrame(rect, display: false)
        canvasView?.frame = NSRect(origin: .zero, size: rect.size)
    }

    // MARK: - Autonomous Duck Actions

    private func startHappy(now: CFTimeInterval) {
        behavior = .happy
        stateStartTime = now
        stateDuration = 1.65
        lastActivityTime = now
        spawnEmotes(kind: .heart, count: 3, now: now)
    }

    private func startEat(now: CFTimeInterval) {
        behavior = .eat
        stateStartTime = now
        stateDuration = 3.4
        lastActivityTime = now
        lastEatSparkTime = now - 0.3
        spawnEmotes(kind: .star, count: 2, now: now)
    }

    private func startRoll(now: CFTimeInterval) {
        behavior = .roll
        stateStartTime = now
        stateDuration = 2.8
        lastActivityTime = now
        spawnEmotes(kind: .heart, count: 2, now: now)
    }

    private func startStretch(now: CFTimeInterval) {
        behavior = .stretch
        stateStartTime = now
        stateDuration = 2.2
        lastActivityTime = now
    }

    private func startBark(now: CFTimeInterval) {
        behavior = .bark
        stateStartTime = now
        stateDuration = 2.0
        lastActivityTime = now
        spawnEmotes(kind: .note, count: 2, now: now)
    }

    private func startCurious(now: CFTimeInterval) {
        behavior = .curious
        stateStartTime = now
        stateDuration = 2.1
        lastCuriousTime = now
        emotes.append(PetEmote(
            kind: .question,
            offsetX: facingRight ? 10.0 : -10.0,
            offsetY: 0.0,
            vx: facingRight ? 5.0 : -5.0,
            vy: 20.0,
            createdAt: now,
            lifetime: 1.25,
            scale: 1.0
        ))
    }

    private func startYawnBeforeSleep(now: CFTimeInterval) {
        behavior = .yawn
        stateStartTime = now
        stateDuration = 2.0
    }

    private func startSleep(now: CFTimeInterval) {
        behavior = .sleep
        stateStartTime = now
        stateDuration = Double.random(in: 14.0...24.0)
        lastZzzTime = now - 0.6
    }

    private func startZoomies(now: CFTimeInterval, vf: NSRect, margin: CGFloat) {
        let bounds = activeHorizontalBounds(in: vf, margin: margin)
        let midX = (bounds.minX + bounds.maxX) * 0.5
        let span = max(30.0, (bounds.maxX - bounds.minX) * 0.36)
        if posX > midX {
            targetX = min(max(bounds.minX + CGFloat.random(in: 12...span), bounds.minX), bounds.maxX)
        } else {
            targetX = min(max(bounds.maxX - CGFloat.random(in: 12...span), bounds.minX), bounds.maxX)
        }
        behavior = .run
        stateStartTime = now
        lastActivityTime = now
        spawnEmotes(kind: .star, count: 2, now: now)
    }

    private func spawnEmotes(kind: PetEmoteKind, count: Int, now: CFTimeInterval) {
        for i in 0..<count {
            emotes.append(PetEmote(
                kind: kind,
                offsetX: CGFloat.random(in: -15...15),
                offsetY: CGFloat.random(in: -4...6),
                vx: CGFloat.random(in: -10...10),
                vy: CGFloat.random(in: 18...32),
                createdAt: now + Double(i) * 0.11,
                lifetime: Double.random(in: 0.85...1.2),
                scale: CGFloat.random(in: 0.85...1.10)
            ))
        }
    }

    // MARK: - 60 FPS Simulation & GPU-Accelerated Render Tick

    func tick(now: CFTimeInterval, dt: CFTimeInterval, mousePos: NSPoint) {
        guard FXSettings.shared.showPet, let view = canvasView else { return }

        // Track user activity (AFK guard for low-frequency AI remarks)
        if hypot(mousePos.x - lastUserMousePos.x, mousePos.y - lastUserMousePos.y) > 4.0 {
            if now - lastUserMoveTime > 300.0 {
                activeSessionStart = now
            }
            lastUserMoveTime = now
            lastUserMousePos = mousePos
        }

        let settings = FXSettings.shared
        let side = settings.petSize.spriteSide
        let speedFactor = max(0.75, side / 74.0)
        let screen = currentScreen()
        let vf = screen.visibleFrame
        let margin = side * 0.55

        // Occasional Bailian AI remark trigger (only when user is active and duck isn't deep asleep)
        if settings.petChatFreq != .off && nextChatTime > 0 && now >= nextChatTime {
            let userRecentlyActive = (now - lastUserMoveTime) < 180.0
            if userRecentlyActive && behavior != .sleep {
                triggerAgentRemark(now: now, force: false)
            } else {
                // Retry calmly in 45s once user returns or duck wakes up
                nextChatTime = now + 45.0
            }
        }

        var movedWindow = false

        switch behavior {
        case .drag:
            dragTiltDeg += (targetDragTiltDeg - dragTiltDeg) * min(1.0, CGFloat(dt) * 14.0)
            targetDragTiltDeg *= pow(0.05, CGFloat(dt))

        case .fall:
            let floorY = vf.minY
            fallVelocityY += 1650.0 * CGFloat(dt)
            posY -= fallVelocityY * CGFloat(dt)
            if posY <= floorY {
                posY = floorY
                fallVelocityY = 0
                behavior = .idle
                stateStartTime = now
                landSquashStart = now
                nextDecisionTime = now + Double.random(in: 2.0...4.2)
            }
            movedWindow = true

        case .happy, .roll, .stretch, .bark, .curious:
            if now - stateStartTime >= stateDuration {
                behavior = .idle
                stateStartTime = now
                nextDecisionTime = now + Double.random(in: 2.0...4.5)
            }

        case .yawn:
            if now - stateStartTime >= stateDuration {
                startSleep(now: now)
            }

        case .eat:
            if now - lastEatSparkTime >= 0.85 {
                lastEatSparkTime = now
                emotes.append(PetEmote(
                    kind: .star,
                    offsetX: (facingRight ? 9.0 : -9.0) + CGFloat.random(in: -6...6),
                    offsetY: -6.0,
                    vx: CGFloat.random(in: -8...8),
                    vy: CGFloat.random(in: 16...28),
                    createdAt: now,
                    lifetime: 0.80,
                    scale: 0.72
                ))
            }
            if now - stateStartTime >= stateDuration {
                behavior = .idle
                stateStartTime = now
                nextDecisionTime = now + Double.random(in: 2.2...4.5)
            }

        case .sleep:
            if now - lastZzzTime >= 1.25 {
                lastZzzTime = now
                emotes.append(PetEmote(
                    kind: .zzz,
                    offsetX: facingRight ? 12.0 : -12.0,
                    offsetY: -8.0,
                    vx: facingRight ? 8.0 : -8.0,
                    vy: 16.0,
                    createdAt: now,
                    lifetime: 1.55,
                    scale: CGFloat.random(in: 0.85...1.1)
                ))
            }
            if settings.petMode == .follow || (now - stateStartTime >= stateDuration) {
                startStretch(now: now)
            }

        case .idle:
            let dxMouse = mousePos.x - posX
            let dyMouse = mousePos.y - (posY + side * 0.5)
            let distMouse = hypot(dxMouse, dyMouse)
            if distMouse < 340.0 && abs(dxMouse) > 20.0 {
                facingRight = dxMouse > 0
            }

            if distMouse > side * 0.45 && distMouse < side * 1.8 && (now - lastCuriousTime) > 14.0 && settings.petMode != .follow {
                startCurious(now: now)
                break
            }

            if settings.petMode == .follow {
                let mouseScreen = currentScreen(near: mousePos)
                let targetScreenVf = mouseScreen.visibleFrame
                let bounds = activeHorizontalBounds(in: targetScreenVf, margin: margin)
                let clampedMouseX = min(max(mousePos.x, bounds.minX), bounds.maxX)
                let delta = abs(clampedMouseX - posX)
                if delta > 210.0 {
                    targetX = clampedMouseX
                    behavior = .run
                    stateStartTime = now
                    lastActivityTime = now
                } else if delta > 70.0 {
                    targetX = clampedMouseX
                    behavior = .walk
                    stateStartTime = now
                    lastActivityTime = now
                } else if now >= nextDecisionTime {
                    let r = Double.random(in: 0...1)
                    if r < 0.25 { startEat(now: now) }
                    else if r < 0.45 { startBark(now: now) }
                    else if r < 0.62 { startRoll(now: now) }
                    else { nextDecisionTime = now + Double.random(in: 4.0...7.0) }
                }
            } else if settings.petMode == .roam {
                if now >= nextDecisionTime {
                    pickNextRoamBehavior(now: now, vf: vf, margin: margin)
                }
            } else {
                if now >= nextDecisionTime {
                    if now - lastActivityTime > 30.0 {
                        startYawnBeforeSleep(now: now)
                    } else {
                        let r = Double.random(in: 0...1)
                        if r < 0.20 { startEat(now: now) }
                        else if r < 0.36 { startStretch(now: now) }
                        else if r < 0.52 { startRoll(now: now) }
                        else if r < 0.66 { startHappy(now: now) }
                        else if r < 0.78 { startBark(now: now) }
                        else if r < 0.88 { startCurious(now: now) }
                        else { nextDecisionTime = now + Double.random(in: 3.5...6.0) }
                    }
                }
            }

        case .walk, .run:
            let isRunning = (behavior == .run)
            if settings.petMode == .follow {
                let mouseScreen = currentScreen(near: mousePos)
                let mvf = mouseScreen.visibleFrame
                let bounds = activeHorizontalBounds(in: mvf, margin: margin)
                let desiredX = min(max(mousePos.x, bounds.minX), bounds.maxX)
                let dist = desiredX - posX
                let absDist = abs(dist)
                if absDist <= 62.0 {
                    facingRight = (mousePos.x >= posX)
                    if isRunning && Double.random(in: 0...1) < 0.50 {
                        startHappy(now: now)
                    } else {
                        behavior = .idle
                        stateStartTime = now
                        nextDecisionTime = now + Double.random(in: 3.5...6.5)
                    }
                } else {
                    if !isRunning && absDist > 230.0 {
                        behavior = .run
                        stateStartTime = now
                    } else if isRunning && absDist < 115.0 {
                        behavior = .walk
                        stateStartTime = now
                    }
                    facingRight = dist > 0
                    let baseSpeed: CGFloat = (behavior == .run) ? 190.0 : 102.0
                    let step = min(absDist - 56.0, baseSpeed * speedFactor * CGFloat(dt))
                    posX += (dist > 0 ? step : -step)
                    let curFloor = currentScreen().visibleFrame.minY
                    posY += (curFloor - posY) * min(1.0, CGFloat(dt) * 10.0)
                    movedWindow = true
                    lastActivityTime = now
                }
            } else if settings.petMode == .roam {
                let dist = targetX - posX
                if abs(dist) <= 4.0 {
                    posX = targetX
                    if isRunning {
                        let r = Double.random(in: 0...1)
                        if r < 0.45 { startRoll(now: now) }
                        else if r < 0.80 { startHappy(now: now) }
                        else {
                            behavior = .idle
                            stateStartTime = now
                            nextDecisionTime = now + Double.random(in: 2.2...4.5)
                        }
                    } else {
                        behavior = .idle
                        stateStartTime = now
                        nextDecisionTime = now + Double.random(in: 2.0...4.5)
                    }
                    movedWindow = true
                } else {
                    facingRight = dist > 0
                    let baseSpeed: CGFloat = isRunning ? 172.0 : 66.0
                    let step = min(abs(dist), baseSpeed * speedFactor * CGFloat(dt))
                    posX += (dist > 0 ? step : -step)
                    posY = vf.minY
                    movedWindow = true
                }
            } else {
                behavior = .idle
                stateStartTime = now
            }
        }

        if movedWindow {
            updateWindowFrame()
        }

        for i in emotes.indices {
            if now >= emotes[i].createdAt {
                emotes[i].offsetX += emotes[i].vx * CGFloat(dt)
                emotes[i].offsetY += emotes[i].vy * CGFloat(dt)
                emotes[i].vx *= pow(0.35, CGFloat(dt))
            }
        }
        emotes.removeAll { now - $0.createdAt >= $0.lifetime }

        // Speech bubble fade alpha
        var bAlpha: CGFloat = 0.0
        if bubbleText != nil {
            let age = now - bubbleStartTime
            if age < 0 || age >= bubbleDuration {
                bubbleText = nil
            } else {
                let fadeIn = min(1.0, age / 0.22)
                let fadeOut = min(1.0, (bubbleDuration - age) / 0.50)
                bAlpha = CGFloat(min(fadeIn, fadeOut))
            }
        }

        let isCalm = (behavior == .idle || behavior == .sleep) && !movedWindow && bAlpha == 0 && (now - landSquashStart > 0.30)
        if isCalm && (now - lastRenderTime) < (1.0 / 20.0) {
            return
        }
        lastRenderTime = now

        var spriteKey = "idle"
        var scaleX: CGFloat = 1.0
        var scaleY: CGFloat = 1.0
        var offsetY: CGFloat = 0.0
        var rotDeg: CGFloat = 0.0
        var shadow: CGFloat = 1.0

        switch behavior {
        case .idle:
            spriteKey = "idle"
            let breath = sin(CGFloat(now) * 2.5)
            scaleY = 1.0 + 0.024 * breath
            scaleX = 1.0 - 0.015 * breath

        case .walk:
            let stepPhase = (now - stateStartTime) / 0.19
            let stepIdx = Int(stepPhase) % 3
            spriteKey = (stepIdx == 2) ? "walk2" : "walk1"
            let bounce = abs(sin(CGFloat(stepPhase) * .pi))
            offsetY = bounce * 4.0 * speedFactor
            scaleY = 1.0 + 0.028 * bounce
            scaleX = 1.0 - 0.018 * bounce
            rotDeg = (facingRight ? -1.0 : 1.0) * sin(CGFloat(stepPhase) * .pi) * 3.2
            shadow = 1.0 - 0.14 * bounce

        case .run:
            let gallopPhase = (now - stateStartTime) / 0.12
            spriteKey = (Int(gallopPhase) % 2 == 0) ? "run" : "walk2"
            let bounce = abs(sin(CGFloat(gallopPhase) * .pi))
            offsetY = bounce * 6.5 * speedFactor
            scaleX = 1.04 + 0.03 * bounce
            scaleY = 0.96 - 0.02 * bounce
            rotDeg = (facingRight ? -1.0 : 1.0) * (3.5 + sin(CGFloat(gallopPhase) * .pi) * 3.5)
            shadow = 1.0 - 0.24 * bounce

        case .happy:
            spriteKey = "happy"
            let elapsed = CGFloat(now - stateStartTime)
            let hop1 = elapsed < 0.55 ? sin((elapsed / 0.55) * .pi) : 0.0
            let hop2 = (elapsed >= 0.60 && elapsed < 1.05) ? sin(((elapsed - 0.60) / 0.45) * .pi) * 0.65 : 0.0
            let hop = max(hop1, hop2)
            offsetY = hop * 11.0 * speedFactor
            scaleY = 1.0 + 0.06 * hop
            scaleX = 1.0 - 0.035 * hop
            shadow = max(0.48, 1.0 - 0.34 * hop)

        case .eat:
            spriteKey = "eat"
            let chomp = sin(CGFloat(now - stateStartTime) * 9.5)
            scaleY = 1.0 + 0.040 * chomp
            scaleX = 1.0 - 0.022 * chomp
            rotDeg = (facingRight ? -1.0 : 1.0) * chomp * 2.2

        case .roll:
            spriteKey = "roll"
            let wiggle = sin(CGFloat(now - stateStartTime) * 5.8)
            rotDeg = wiggle * 8.5
            offsetY = abs(wiggle) * 2.2
            shadow = 1.06

        case .stretch:
            spriteKey = "stretch"
            let p = CGFloat(min(1.0, (now - stateStartTime) / max(0.1, stateDuration)))
            let ext = sin(p * .pi)
            scaleY = 1.0 + 0.09 * ext
            scaleX = 1.0 - 0.04 * ext
            shadow = 0.96 - 0.06 * ext

        case .bark:
            spriteKey = "bark"
            let t = CGFloat(now - stateStartTime)
            let bob = abs(sin(t * 7.0))
            offsetY = bob * 4.0 * speedFactor
            rotDeg = (facingRight ? 1.0 : -1.0) * sin(t * 8.5) * 4.0
            shadow = 1.0 - 0.14 * bob

        case .curious:
            spriteKey = "curious"
            let tilt = sin(CGFloat(now - stateStartTime) * 2.3)
            rotDeg = tilt * 4.5
            scaleY = 1.0 + 0.018 * abs(tilt)

        case .yawn:
            spriteKey = "yawn"
            let p = CGFloat(min(1.0, (now - stateStartTime) / max(0.1, stateDuration)))
            let stretch = sin(p * .pi)
            scaleY = 1.0 + 0.065 * stretch
            scaleX = 1.0 - 0.035 * stretch
            rotDeg = sin(p * .pi * 2.0) * 2.8

        case .sleep:
            spriteKey = "sleep"
            let breath = sin(CGFloat(now) * 1.4)
            scaleY = 1.0 + 0.030 * breath
            scaleX = 1.0 - 0.016 * breath
            shadow = 1.08

        case .drag:
            let flap = Int((now - stateStartTime) / 0.14) % 2
            spriteKey = (flap == 0) ? "run" : "happy"
            let sway = sin(CGFloat(now) * 5.2) * 3.0
            rotDeg = dragTiltDeg + sway
            offsetY = 3.0
            shadow = 0.16

        case .fall:
            spriteKey = "run"
            scaleY = 1.06
            scaleX = 0.94
            shadow = max(0.14, 1.0 - min(1.0, (posY - vf.minY) / 260.0) * 0.86)
        }

        let sinceLand = now - landSquashStart
        if sinceLand >= 0 && sinceLand < 0.26 {
            let p = CGFloat(sinceLand / 0.26)
            let squash = sin(p * .pi) * (1.0 - p)
            scaleY *= (1.0 - 0.18 * squash)
            scaleX *= (1.0 + 0.16 * squash)
        }

        // Gently shift speech bubble inward if duck is near the left/right screen edge
        let halfW = windowWidth * 0.5
        var bubbleShift: CGFloat = 0.0
        if posX - halfW < vf.minX + 6.0 {
            bubbleShift = (vf.minX + 6.0) - (posX - halfW)
        } else if posX + halfW > vf.maxX - 6.0 {
            bubbleShift = (vf.maxX - 6.0) - (posX + halfW)
        }

        view.syncVisuals(
            spriteKey: spriteKey,
            spriteImage: sprites[spriteKey] ?? sprites["idle"],
            facingRight: facingRight,
            scaleX: scaleX,
            scaleY: scaleY,
            offsetY: offsetY,
            rotationDeg: rotDeg,
            shadowScale: shadow,
            emotes: emotes,
            now: now,
            bubbleText: bubbleText,
            bubbleAlpha: bAlpha,
            bubbleShiftX: bubbleShift
        )
    }

    private func pickNextRoamBehavior(now: CFTimeInterval, vf: NSRect, margin: CGFloat) {
        if now - lastActivityTime > 30.0 && Double.random(in: 0...1) < 0.42 {
            startYawnBeforeSleep(now: now)
            return
        }

        let r = Double.random(in: 0...1)
        if r < 0.34 {
            let bounds = activeHorizontalBounds(in: vf, margin: margin)
            let span = max(30.0, bounds.maxX - bounds.minX)
            var candidate = posX + CGFloat.random(in: -220...220)
            if candidate < bounds.minX || candidate > bounds.maxX {
                candidate = bounds.minX + CGFloat.random(in: 0...span)
            }
            targetX = min(max(candidate, bounds.minX), bounds.maxX)
            if abs(targetX - posX) > 28.0 {
                behavior = .walk
                stateStartTime = now
            } else {
                nextDecisionTime = now + Double.random(in: 1.8...3.5)
            }
        } else if r < 0.46 {
            startZoomies(now: now, vf: vf, margin: margin)
        } else if r < 0.62 {
            startEat(now: now)
        } else if r < 0.74 {
            startRoll(now: now)
        } else if r < 0.84 {
            startHappy(now: now)
        } else if r < 0.92 {
            startStretch(now: now)
        } else {
            startBark(now: now)
        }
    }
}
