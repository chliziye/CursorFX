import Cocoa

final class AppController: NSObject, NSApplicationDelegate, NSMenuDelegate {
    private var statusItem: NSStatusItem!
    private var agentConfigMenuItem: NSMenuItem?
    private var overlayWindows: [NSWindow] = []
    private var overlayViews: [OverlayView] = []
    private var petController: PetController!

    private let state = FXState()
    private var renderTimer: Timer?
    private var lastFrameTime: CFTimeInterval = CACurrentMediaTime()
    private var lastMousePosition: NSPoint = NSEvent.mouseLocation
    private var wasLeftDown: Bool = false
    private var wasRightDown: Bool = false
    private var lastLeftRippleTime: CFTimeInterval = 0
    private var lastRightRippleTime: CFTimeInterval = 0
    private var hadActiveFX: Bool = false

    private var globalMouseMonitor: Any?
    private var localMouseMonitor: Any?

    func applicationDidFinishLaunching(_ notification: Notification) {
        setupOverlays()
        setupPet()
        setupStatusBar()
        setupMouseMonitors()
        startRenderLoop()

        NotificationCenter.default.addObserver(
            self,
            selector: #selector(screensDidChange),
            name: NSApplication.didChangeScreenParametersNotification,
            object: nil
        )
    }

    func applicationWillTerminate(_ notification: Notification) {
        renderTimer?.invalidate()
        petController?.shutdown()
        if let m = globalMouseMonitor { NSEvent.removeMonitor(m) }
        if let m = localMouseMonitor { NSEvent.removeMonitor(m) }
    }

    private func setupPet() {
        petController = PetController()
    }

    // MARK: - Multi-Monitor Transparent Overlays

    @objc private func screensDidChange() {
        setupOverlays()
        petController?.handleScreensChanged()
    }

    private func setupOverlays() {
        for win in overlayWindows {
            win.orderOut(nil)
        }
        overlayWindows.removeAll()
        overlayViews.removeAll()

        for screen in NSScreen.screens {
            let frame = screen.frame
            let window = NSWindow(
                contentRect: frame,
                styleMask: [.borderless],
                backing: .buffered,
                defer: false
            )
            window.setFrame(frame, display: false)
            window.isOpaque = false
            window.backgroundColor = .clear
            window.hasShadow = false
            window.ignoresMouseEvents = true
            window.level = .screenSaver
            window.collectionBehavior = [
                .canJoinAllSpaces,
                .fullScreenAuxiliary,
                .stationary,
                .ignoresCycle
            ]

            let view = OverlayView(frame: NSRect(origin: .zero, size: frame.size))
            view.state = state
            view.screenOrigin = frame.origin
            window.contentView = view

            window.orderFrontRegardless()
            overlayWindows.append(window)
            overlayViews.append(view)
        }
    }

    // MARK: - Global Click Detection

    private func setupMouseMonitors() {
        globalMouseMonitor = NSEvent.addGlobalMonitorForEvents(matching: [.leftMouseDown, .rightMouseDown]) { [weak self] event in
            DispatchQueue.main.async {
                self?.handleClickEvent(isRight: event.type == .rightMouseDown)
            }
        }
        localMouseMonitor = NSEvent.addLocalMonitorForEvents(matching: [.leftMouseDown, .rightMouseDown]) { [weak self] event in
            self?.handleClickEvent(isRight: event.type == .rightMouseDown)
            return event
        }
    }

    private func handleClickEvent(isRight: Bool) {
        let settings = FXSettings.shared
        guard settings.enabled && settings.showRipples else { return }

        let now = CACurrentMediaTime()
        if isRight {
            if now - lastRightRippleTime < 0.06 { return }
            lastRightRippleTime = now
        } else {
            if now - lastLeftRippleTime < 0.06 { return }
            lastLeftRippleTime = now
        }

        let pos = NSEvent.mouseLocation
        let phase = CGFloat(now * 0.25)
        let ripple = ClickRipple(
            position: pos,
            createdAt: now,
            duration: isRight ? 0.50 : 0.44,
            kind: isRight ? .rightClick : .leftClick,
            colorPhase: phase
        )
        state.ripples.append(ripple)

        if settings.showParticles {
            spawnClickBurst(at: pos, now: now, basePhase: phase)
        }
    }

    // MARK: - Render Loop (near-0% CPU when idle!)

    private func startRenderLoop() {
        renderTimer?.invalidate()
        lastFrameTime = CACurrentMediaTime()
        lastMousePosition = NSEvent.mouseLocation

        let timer = Timer(timeInterval: 1.0 / 60.0, repeats: true) { [weak self] _ in
            self?.tick()
        }
        RunLoop.main.add(timer, forMode: .common)
        renderTimer = timer
    }

    private func tick() {
        let now = CACurrentMediaTime()
        let dt = min(max(now - lastFrameTime, 0.001), 0.05)
        lastFrameTime = now
        state.currentTime = now

        let settings = FXSettings.shared
        let currentPos = NSEvent.mouseLocation
        petController?.tick(now: now, dt: dt, mousePos: currentPos)

        if !settings.enabled {
            if hadActiveFX || !state.trail.isEmpty || !state.particles.isEmpty || !state.ripples.isEmpty {
                state.trail.removeAll()
                state.particles.removeAll()
                state.ripples.removeAll()
                hadActiveFX = false
                redrawAll()
            }
            return
        }

        let dx = currentPos.x - lastMousePosition.x
        let dy = currentPos.y - lastMousePosition.y
        let distance = hypot(dx, dy)

        let leftDown = CGEventSource.buttonState(.combinedSessionState, button: .left)
        let rightDown = CGEventSource.buttonState(.combinedSessionState, button: .right)

        if leftDown && !wasLeftDown {
            handleClickEvent(isRight: false)
        }
        if rightDown && !wasRightDown {
            handleClickEvent(isRight: true)
        }
        wasLeftDown = leftDown
        wasRightDown = rightDown

        if distance > 0.6 {
            if settings.showTrail {
                if let last = state.trail.last {
                    let segDist = hypot(currentPos.x - last.position.x, currentPos.y - last.position.y)
                    if segDist > 10.0 {
                        let steps = min(Int(segDist / 5.0), 7)
                        for s in 1...steps {
                            let frac = CGFloat(s) / CGFloat(steps)
                            let pt = NSPoint(
                                x: last.position.x + (currentPos.x - last.position.x) * frac,
                                y: last.position.y + (currentPos.y - last.position.y) * frac
                            )
                            state.trail.append(TrailPoint(position: pt, createdAt: now))
                        }
                    } else if segDist > 1.0 {
                        state.trail.append(TrailPoint(position: currentPos, createdAt: now))
                    }
                } else {
                    state.trail.append(TrailPoint(position: currentPos, createdAt: now))
                }
            }

            if settings.showParticles && distance > 7.0 && state.particles.count < 36 {
                let angle = CGFloat.random(in: 0..<(2 * .pi))
                let driftSpeed = CGFloat.random(in: 12...42)
                let vx = cos(angle) * driftSpeed - dx * 0.22
                let vy = sin(angle) * driftSpeed - dy * 0.22
                let p = SparkParticle(
                    position: NSPoint(
                        x: currentPos.x + CGFloat.random(in: -4...4),
                        y: currentPos.y + CGFloat.random(in: -4...4)
                    ),
                    velocity: CGVector(dx: vx, dy: vy),
                    createdAt: now,
                    lifetime: Double.random(in: 0.38...0.68),
                    radius: CGFloat.random(in: 1.5...2.6),
                    colorPhase: CGFloat(now * 0.32) + CGFloat.random(in: -0.12...0.12),
                    isStar: Double.random(in: 0...1) < 0.38
                )
                state.particles.append(p)
            }
        }
        lastMousePosition = currentPos

        let maxTrailAge: CFTimeInterval = 0.24
        state.trail.removeAll { now - $0.createdAt > maxTrailAge }
        if state.trail.count > 48 {
            state.trail.removeFirst(state.trail.count - 48)
        }

        let damping = pow(0.10, dt)
        for i in state.particles.indices {
            state.particles[i].position.x += state.particles[i].velocity.dx * CGFloat(dt)
            state.particles[i].position.y += state.particles[i].velocity.dy * CGFloat(dt)
            state.particles[i].velocity.dx *= CGFloat(damping)
            state.particles[i].velocity.dy *= CGFloat(damping)
        }
        state.particles.removeAll { now - $0.createdAt >= $0.lifetime }
        state.ripples.removeAll { now - $0.createdAt >= $0.duration }

        let hasActiveNow = !state.trail.isEmpty || !state.particles.isEmpty || !state.ripples.isEmpty
        if hasActiveNow || hadActiveFX {
            redrawAll()
            hadActiveFX = hasActiveNow
        }
    }

    private func spawnClickBurst(at pos: NSPoint, now: CFTimeInterval, basePhase: CGFloat) {
        let count = 6
        for i in 0..<count {
            let baseAngle = (CGFloat(i) / CGFloat(count)) * 2 * .pi + CGFloat.random(in: -0.28...0.28)
            let speed = CGFloat.random(in: 45...95)
            let p = SparkParticle(
                position: pos,
                velocity: CGVector(dx: cos(baseAngle) * speed, dy: sin(baseAngle) * speed),
                createdAt: now,
                lifetime: Double.random(in: 0.32...0.52),
                radius: CGFloat.random(in: 1.6...2.5),
                colorPhase: basePhase + CGFloat(i) / CGFloat(count),
                isStar: i % 2 == 0
            )
            state.particles.append(p)
        }
    }

    private func redrawAll() {
        for view in overlayViews {
            view.syncFrame()
        }
    }

    // MARK: - Menu Bar UI

    private func setupStatusBar() {
        statusItem = NSStatusBar.system.statusItem(withLength: NSStatusItem.variableLength)
        updateStatusIcon()
        rebuildMenu()
    }

    private func updateStatusIcon() {
        guard let button = statusItem.button else { return }
        let enabled = FXSettings.shared.enabled
        let symbolName = enabled ? "sparkles" : "sparkle"
        if let image = NSImage(systemSymbolName: symbolName, accessibilityDescription: "CursorFX") {
            image.isTemplate = true
            button.image = image
            button.alphaValue = enabled ? 1.0 : 0.45
        } else {
            button.title = enabled ? "✦" : "✧"
        }
    }

    func menuWillOpen(_ menu: NSMenu) {
        agentConfigMenuItem?.title = "配置百炼 API…\(PetAgentClient.shared.statusBadgeText)"
    }

    private func rebuildMenu() {
        let settings = FXSettings.shared
        let menu = NSMenu()
        menu.delegate = self

        let header = NSMenuItem(title: "CursorFX 幻彩鼠标特效", action: nil, keyEquivalent: "")
        header.isEnabled = false
        menu.addItem(header)

        let toggleTitle = settings.enabled ? "暂停特效" : "开启特效"
        let toggleItem = NSMenuItem(title: toggleTitle, action: #selector(toggleEnabled), keyEquivalent: "p")
        toggleItem.target = self
        menu.addItem(toggleItem)

        menu.addItem(.separator())

        // Theme submenu
        let themeSubmenu = NSMenu()
        for theme in FXTheme.allCases {
            let item = NSMenuItem(title: theme.displayName, action: #selector(selectTheme(_:)), keyEquivalent: "")
            item.target = self
            item.representedObject = theme.rawValue
            item.state = (settings.theme == theme) ? .on : .off
            themeSubmenu.addItem(item)
        }
        let themeMenuItem = NSMenuItem(title: "动态配色：\(settings.theme.displayName)", action: nil, keyEquivalent: "")
        themeMenuItem.submenu = themeSubmenu
        menu.addItem(themeMenuItem)

        menu.addItem(.separator())

        // Presets submenu (compact)
        let activePreset = settings.currentPreset
        let presetSubmenu = NSMenu()
        for preset in FXPreset.allCases {
            let item = NSMenuItem(title: preset.displayName, action: #selector(selectPreset(_:)), keyEquivalent: "")
            item.target = self
            item.representedObject = preset.rawValue
            item.state = (activePreset == preset) ? .on : .off
            presetSubmenu.addItem(item)
        }
        let presetTitle = activePreset.map { "快捷风格：\($0.displayName)" } ?? "快捷风格：自定义"
        let presetMenuItem = NSMenuItem(title: presetTitle, action: nil, keyEquivalent: "")
        presetMenuItem.submenu = presetSubmenu
        menu.addItem(presetMenuItem)

        menu.addItem(makeToggleItem(title: "幻彩丝绸拖尾", isOn: settings.showTrail, action: #selector(toggleTrail)))
        menu.addItem(makeToggleItem(title: "幻彩星尘粒子", isOn: settings.showParticles, action: #selector(toggleParticles)))
        menu.addItem(makeToggleItem(title: "玻璃点击涟漪", isOn: settings.showRipples, action: #selector(toggleRipples)))

        // Scale submenu
        let scaleSubmenu = NSMenu()
        for scale in FXScale.allCases {
            let item = NSMenuItem(title: scale.displayName, action: #selector(selectScale(_:)), keyEquivalent: "")
            item.target = self
            item.representedObject = scale.rawValue
            item.state = (settings.scale == scale) ? .on : .off
            scaleSubmenu.addItem(item)
        }
        let scaleMenuItem = NSMenuItem(title: "特效尺寸：\(settings.scale.displayName)", action: nil, keyEquivalent: "")
        scaleMenuItem.submenu = scaleSubmenu
        menu.addItem(scaleMenuItem)

        menu.addItem(.separator())

        // Desktop Pet section
        let petHeader = NSMenuItem(title: "桌面宠物 · 小黄鸭", action: nil, keyEquivalent: "")
        petHeader.isEnabled = false
        menu.addItem(petHeader)

        menu.addItem(makeToggleItem(title: "显示小黄鸭桌宠", isOn: settings.showPet, action: #selector(togglePet)))

        let petModeSubmenu = NSMenu()
        for mode in PetMode.allCases {
            let item = NSMenuItem(title: mode.displayName, action: #selector(selectPetMode(_:)), keyEquivalent: "")
            item.target = self
            item.representedObject = mode.rawValue
            item.state = (settings.petMode == mode) ? .on : .off
            petModeSubmenu.addItem(item)
        }
        let petModeMenuItem = NSMenuItem(title: "宠物模式：\(settings.petMode.displayName)", action: nil, keyEquivalent: "")
        petModeMenuItem.submenu = petModeSubmenu
        menu.addItem(petModeMenuItem)

        let petSizeSubmenu = NSMenu()
        for size in PetSize.allCases {
            let item = NSMenuItem(title: size.displayName, action: #selector(selectPetSize(_:)), keyEquivalent: "")
            item.target = self
            item.representedObject = size.rawValue
            item.state = (settings.petSize == size) ? .on : .off
            petSizeSubmenu.addItem(item)
        }
        let petSizeMenuItem = NSMenuItem(title: "宠物大小：\(settings.petSize.displayName)", action: nil, keyEquivalent: "")
        petSizeMenuItem.submenu = petSizeSubmenu
        menu.addItem(petSizeMenuItem)

        let chatFreqSubmenu = NSMenu()
        for freq in PetChatFrequency.allCases {
            let item = NSMenuItem(title: freq.displayName, action: #selector(selectPetChatFreq(_:)), keyEquivalent: "")
            item.target = self
            item.representedObject = freq.rawValue
            item.state = (settings.petChatFreq == freq) ? .on : .off
            chatFreqSubmenu.addItem(item)
        }
        let chatFreqItem = NSMenuItem(title: "百炼偶尔说话：\(settings.petChatFreq.displayName)", action: nil, keyEquivalent: "")
        chatFreqItem.submenu = chatFreqSubmenu
        menu.addItem(chatFreqItem)

        let speakNowItem = NSMenuItem(title: "让小鸭现在说一句", action: #selector(speakNowFromMenu), keyEquivalent: "")
        speakNowItem.target = self
        menu.addItem(speakNowItem)

        let openAgentCfgItem = NSMenuItem(title: "配置百炼 API…\(PetAgentClient.shared.statusBadgeText)", action: #selector(openPetAgentConfig), keyEquivalent: "")
        openAgentCfgItem.target = self
        agentConfigMenuItem = openAgentCfgItem
        menu.addItem(openAgentCfgItem)

        menu.addItem(.separator())

        let sysPointerItem = NSMenuItem(title: "打开系统指针外观设置…", action: #selector(openPointerSettings), keyEquivalent: "")
        sysPointerItem.target = self
        menu.addItem(sysPointerItem)

        menu.addItem(.separator())

        let quitItem = NSMenuItem(title: "退出 CursorFX", action: #selector(quitApp), keyEquivalent: "q")
        quitItem.target = self
        menu.addItem(quitItem)

        statusItem.menu = menu
    }

    private func makeToggleItem(title: String, isOn: Bool, action: Selector) -> NSMenuItem {
        let item = NSMenuItem(title: title, action: action, keyEquivalent: "")
        item.target = self
        item.state = isOn ? .on : .off
        return item
    }

    // MARK: - Menu Actions

    @objc private func toggleEnabled() {
        FXSettings.shared.enabled.toggle()
        updateStatusIcon()
        rebuildMenu()
        redrawAll()
    }

    @objc private func selectPreset(_ sender: NSMenuItem) {
        guard let raw = sender.representedObject as? String,
              let preset = FXPreset(rawValue: raw) else { return }
        FXSettings.shared.enabled = true
        FXSettings.shared.applyPreset(preset)
        updateStatusIcon()
        rebuildMenu()
        redrawAll()
    }

    @objc private func toggleTrail() {
        FXSettings.shared.showTrail.toggle()
        if !FXSettings.shared.showTrail { state.trail.removeAll() }
        rebuildMenu()
        redrawAll()
    }

    @objc private func toggleParticles() {
        FXSettings.shared.showParticles.toggle()
        if !FXSettings.shared.showParticles { state.particles.removeAll() }
        rebuildMenu()
        redrawAll()
    }

    @objc private func toggleRipples() {
        FXSettings.shared.showRipples.toggle()
        if !FXSettings.shared.showRipples { state.ripples.removeAll() }
        rebuildMenu()
        redrawAll()
    }

    @objc private func selectTheme(_ sender: NSMenuItem) {
        guard let raw = sender.representedObject as? String,
              let theme = FXTheme(rawValue: raw) else { return }
        FXSettings.shared.theme = theme
        rebuildMenu()
        redrawAll()
    }

    @objc private func selectScale(_ sender: NSMenuItem) {
        guard let raw = sender.representedObject as? String,
              let scale = FXScale(rawValue: raw) else { return }
        FXSettings.shared.scale = scale
        rebuildMenu()
        redrawAll()
    }

    @objc private func togglePet() {
        FXSettings.shared.showPet.toggle()
        petController?.applyVisibility()
        rebuildMenu()
    }

    @objc private func selectPetMode(_ sender: NSMenuItem) {
        guard let raw = sender.representedObject as? String,
              let mode = PetMode(rawValue: raw) else { return }
        FXSettings.shared.showPet = true
        FXSettings.shared.petMode = mode
        petController?.applyVisibility()
        petController?.applyModeChange()
        rebuildMenu()
    }

    @objc private func selectPetSize(_ sender: NSMenuItem) {
        guard let raw = sender.representedObject as? String,
              let size = PetSize(rawValue: raw) else { return }
        FXSettings.shared.petSize = size
        petController?.applySizeChange()
        rebuildMenu()
    }

    @objc private func selectPetChatFreq(_ sender: NSMenuItem) {
        guard let raw = sender.representedObject as? String,
              let freq = PetChatFrequency(rawValue: raw) else { return }
        FXSettings.shared.petChatFreq = freq
        petController?.applyChatFreqChange()
        rebuildMenu()
    }

    @objc private func speakNowFromMenu() {
        if !FXSettings.shared.showPet {
            FXSettings.shared.showPet = true
            petController?.applyVisibility()
            rebuildMenu()
        }
        petController?.speakNowFromMenu()
    }

    @objc private func openPetAgentConfig() {
        PetAgentClient.shared.openConfigInEditor()
    }

    @objc private func openPointerSettings() {
        if let url = URL(string: "x-apple.systempreferences:com.apple.Accessibility-Settings.extension?Seeing_Display") {
            NSWorkspace.shared.open(url)
        }
    }

    @objc private func quitApp() {
        NSApp.terminate(nil)
    }
}
