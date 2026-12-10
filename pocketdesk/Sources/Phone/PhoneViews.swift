import SwiftUI
import UIKit

struct PhoneRootView: View {
    @EnvironmentObject private var model: DesktopModel

    var body: some View {
        ZStack {
            if model.externalConnected {
                TrackpadScreen()
            } else {
                DemoScreen()
            }
            // reçoit le clavier (celui de l'iPhone ou un clavier Bluetooth) et le transmet au bureau
            KeySink(model: model)
                .frame(width: 1, height: 1)
                .opacity(0.01)
        }
        .preferredColorScheme(.dark)
    }
}

// MARK: - Pavé tactile

struct TrackpadScreen: View {
    @EnvironmentObject private var model: DesktopModel

    var body: some View {
        VStack(spacing: 0) {
            HStack {
                Label("Connecté à l'écran", systemImage: "display")
                    .font(.system(size: 14, weight: .semibold))
                    .foregroundColor(.green)
                Spacer()
            }
            .padding(.horizontal, 20)
            .padding(.top, 8)

            TrackpadSurface(model: model)
                .background(
                    RoundedRectangle(cornerRadius: 26, style: .continuous)
                        .fill(Color(white: 0.11))
                        .overlay(RoundedRectangle(cornerRadius: 26, style: .continuous).stroke(Color.white.opacity(0.08)))
                )
                .overlay(
                    VStack(spacing: 6) {
                        Image(systemName: "hand.point.up.left").font(.system(size: 30)).foregroundColor(.white.opacity(0.18))
                        Text("1 doigt : déplacer · toucher : clic\n2 doigts : défiler · toucher à 2 doigts : clic droit\ndouble-toucher et glisser : déplacer une fenêtre")
                            .font(.system(size: 12))
                            .multilineTextAlignment(.center)
                            .foregroundColor(.white.opacity(0.25))
                    }
                    .allowsHitTesting(false)
                )
                .padding(14)

            HStack(spacing: 10) {
                PadButton(symbol: "square.grid.3x3.fill", title: "Applis") { model.toggleLauncher() }
                PadButton(symbol: "keyboard", title: "Clavier") {
                    NotificationCenter.default.post(name: .toggleSoftKeyboard, object: nil)
                }
                PadButton(symbol: "escape", title: "Échap") { model.escape() }
                PadButton(symbol: "safari", title: "Web") { model.open(.browser) }
            }
            .padding(.horizontal, 14)
            .padding(.bottom, 12)
        }
        .background(Color.black.ignoresSafeArea())
    }
}

struct PadButton: View {
    let symbol: String
    let title: String
    let action: () -> Void
    var body: some View {
        Button(action: action) {
            VStack(spacing: 4) {
                Image(systemName: symbol).font(.system(size: 18, weight: .semibold))
                Text(title).font(.system(size: 11, weight: .medium))
            }
            .foregroundColor(.white)
            .frame(maxWidth: .infinity)
            .frame(height: 58)
            .background(RoundedRectangle(cornerRadius: 16).fill(Color(white: 0.16)))
        }
    }
}

struct TrackpadSurface: UIViewRepresentable {
    let model: DesktopModel
    func makeUIView(context: Context) -> TrackpadView { TrackpadView(model: model) }
    func updateUIView(_ uiView: TrackpadView, context: Context) {}
}

/// Pavé tactile : traduit les gestes en mouvements du curseur, clics et défilement.
final class TrackpadView: UIView {
    private let model: DesktopModel
    private var active = Set<UITouch>()
    private var lastCentroid: CGPoint?
    private var lastTime: TimeInterval = 0
    private var startTime: TimeInterval = 0
    private var moved: CGFloat = 0
    private var maxTouches = 0
    private var lastTapEnd: TimeInterval = 0
    private var dragging = false
    private var scrollVelocity = CGPoint.zero
    private var inertia: CADisplayLink?

    init(model: DesktopModel) {
        self.model = model
        super.init(frame: .zero)
        isMultipleTouchEnabled = true
        backgroundColor = .clear
    }

    required init?(coder: NSCoder) { fatalError() }

    private func centroid() -> CGPoint {
        let pts = active.map { $0.location(in: self) }
        guard !pts.isEmpty else { return .zero }
        return CGPoint(x: pts.map(\.x).reduce(0, +) / CGFloat(pts.count), y: pts.map(\.y).reduce(0, +) / CGFloat(pts.count))
    }

    override func touchesBegan(_ touches: Set<UITouch>, with event: UIEvent?) {
        stopInertia()
        let now = event?.timestamp ?? CACurrentMediaTime()
        if active.isEmpty {
            startTime = now
            moved = 0
            maxTouches = 0
            // toucher juste après un toucher : on maintient le clic pour glisser
            if now - lastTapEnd < 0.28 {
                dragging = true
                model.mouseDown()
            }
        }
        active.formUnion(touches)
        maxTouches = max(maxTouches, active.count)
        lastCentroid = centroid()
        lastTime = now
    }

    override func touchesMoved(_ touches: Set<UITouch>, with event: UIEvent?) {
        let now = event?.timestamp ?? CACurrentMediaTime()
        let c = centroid()
        guard let last = lastCentroid else { lastCentroid = c; return }
        let dx = c.x - last.x, dy = c.y - last.y
        let dt = max(now - lastTime, 1.0 / 240)
        moved += hypot(dx, dy)
        if active.count >= 2 && !dragging {
            let sign: CGFloat = model.naturalScroll ? -1 : 1
            let s = CGPoint(x: dx * sign * 2.2, y: dy * sign * 2.2)
            model.scroll(dx: s.x, dy: s.y)
            scrollVelocity = CGPoint(x: s.x / CGFloat(dt), y: s.y / CGFloat(dt))
        } else {
            // accélération : plus le doigt va vite, plus le curseur va loin
            let speed = hypot(dx, dy) / CGFloat(dt)
            let gain = CGFloat(model.cursorSpeed) * (1.6 + min(speed / 500, 2.6))
            model.moveCursor(dx: dx * gain, dy: dy * gain)
        }
        lastCentroid = c
        lastTime = now
    }

    override func touchesEnded(_ touches: Set<UITouch>, with event: UIEvent?) {
        active.subtract(touches)
        lastCentroid = active.isEmpty ? nil : centroid()
        guard active.isEmpty else { return }
        let now = event?.timestamp ?? CACurrentMediaTime()
        let quick = now - startTime < 0.25 && moved < 12
        if dragging {
            dragging = false
            model.mouseUp()
            lastTapEnd = 0
            return
        }
        if quick && maxTouches == 1 {
            model.click()
            lastTapEnd = now
        } else if quick && maxTouches == 2 {
            model.rightClick()
        } else if maxTouches >= 2, hypot(scrollVelocity.x, scrollVelocity.y) > 120 {
            startInertia()
        }
    }

    override func touchesCancelled(_ touches: Set<UITouch>, with event: UIEvent?) {
        active.subtract(touches)
        if active.isEmpty, dragging { dragging = false; model.mouseUp() }
        lastCentroid = nil
    }

    // Défilement qui continue sur sa lancée
    private func startInertia() {
        let link = CADisplayLink(target: self, selector: #selector(stepInertia))
        link.add(to: .main, forMode: .common)
        inertia = link
    }

    @objc private func stepInertia(_ link: CADisplayLink) {
        let dt = CGFloat(link.targetTimestamp - link.timestamp)
        scrollVelocity.x *= 0.94
        scrollVelocity.y *= 0.94
        model.scroll(dx: scrollVelocity.x * dt, dy: scrollVelocity.y * dt)
        if hypot(scrollVelocity.x, scrollVelocity.y) < 20 { stopInertia() }
    }

    private func stopInertia() {
        inertia?.invalidate()
        inertia = nil
    }
}

// MARK: - Démo sans écran

/// Sans écran branché : le bureau s'affiche en miniature sur l'iPhone et se pilote au doigt.
struct DemoScreen: View {
    @EnvironmentObject private var model: DesktopModel

    var body: some View {
        GeometryReader { geo in
            let landscape = geo.size.width > geo.size.height
            VStack(spacing: 14) {
                if !landscape {
                    VStack(spacing: 8) {
                        Image(systemName: "display.and.arrow.down").font(.system(size: 38)).foregroundColor(.accentColor)
                        Text("Branche ton iPhone à un écran")
                            .font(.system(size: 22, weight: .bold))
                        Text("Câble USB-C, adaptateur HDMI ou AirPlay depuis le Centre de contrôle. Le bureau s'affiche sur l'écran et ton iPhone devient le pavé tactile.\n\nEn attendant, essaie-le ici (tourne l'iPhone pour l'agrandir).")
                            .font(.system(size: 14))
                            .foregroundColor(.secondary)
                            .multilineTextAlignment(.center)
                    }
                    .padding(.horizontal, 24)
                    .padding(.top, 30)
                }
                let avail = CGSize(width: geo.size.width - (landscape ? 0 : 24), height: geo.size.height * (landscape ? 1 : 0.5))
                let scale = min(avail.width / model.desktopSize.width, avail.height / model.desktopSize.height)
                DesktopView()
                    .scaleEffect(scale, anchor: .topLeading)
                    .frame(width: model.desktopSize.width * scale, height: model.desktopSize.height * scale, alignment: .topLeading)
                    .overlay(DirectTouch(model: model, scale: scale))
                    .clipShape(RoundedRectangle(cornerRadius: landscape ? 0 : 12))
                if !landscape { Spacer() }
            }
            .frame(width: geo.size.width, height: geo.size.height, alignment: .top)
        }
        .background(Color.black.ignoresSafeArea())
    }
}

struct DirectTouch: UIViewRepresentable {
    let model: DesktopModel
    let scale: CGFloat
    func makeUIView(context: Context) -> DirectTouchView { DirectTouchView(model: model) }
    func updateUIView(_ v: DirectTouchView, context: Context) { v.scale = scale }
}

/// Dans la démo, le doigt place le curseur et clique directement.
final class DirectTouchView: UIView {
    private let model: DesktopModel
    var scale: CGFloat = 1
    private var start: CGPoint = .zero
    private var startTime: TimeInterval = 0
    private var pressed = false
    private var twoFinger = false
    private var lastTwo: CGPoint?
    private var longPress: DispatchWorkItem?

    init(model: DesktopModel) {
        self.model = model
        super.init(frame: .zero)
        isMultipleTouchEnabled = true
        backgroundColor = .clear
    }

    required init?(coder: NSCoder) { fatalError() }

    private func desk(_ p: CGPoint) -> CGPoint { CGPoint(x: p.x / scale, y: p.y / scale) }

    override func touchesBegan(_ touches: Set<UITouch>, with event: UIEvent?) {
        let all = event?.allTouches?.filter { $0.view === self } ?? touches
        if all.count >= 2 {
            longPress?.cancel()
            twoFinger = true
            if pressed { pressed = false; model.mouseUp() }
            lastTwo = mid(all)
            return
        }
        guard let t = touches.first else { return }
        start = t.location(in: self)
        startTime = event?.timestamp ?? CACurrentMediaTime()
        model.setCursor(desk(start))
        model.mouseDown()
        pressed = true
        let work = DispatchWorkItem { [weak self] in
            guard let self, self.pressed else { return }
            self.pressed = false
            self.model.mouseUp()
            self.model.rightClick()
        }
        longPress = work
        DispatchQueue.main.asyncAfter(deadline: .now() + 0.55, execute: work)
    }

    override func touchesMoved(_ touches: Set<UITouch>, with event: UIEvent?) {
        let all = event?.allTouches?.filter { $0.view === self } ?? touches
        if twoFinger, all.count >= 2, let last = lastTwo {
            let m = mid(all)
            model.scroll(dx: -(m.x - last.x) / scale, dy: -(m.y - last.y) / scale)
            lastTwo = m
            return
        }
        guard pressed, let t = touches.first else { return }
        let p = t.location(in: self)
        if hypot(p.x - start.x, p.y - start.y) > 6 { longPress?.cancel() }
        model.setCursor(desk(p))
    }

    override func touchesEnded(_ touches: Set<UITouch>, with event: UIEvent?) {
        longPress?.cancel()
        let remaining = (event?.allTouches?.filter { $0.view === self && $0.phase != .ended && $0.phase != .cancelled }.count) ?? 0
        if remaining == 0 { twoFinger = false; lastTwo = nil }
        if pressed { pressed = false; model.mouseUp() }
    }

    override func touchesCancelled(_ touches: Set<UITouch>, with event: UIEvent?) {
        touchesEnded(touches, with: event)
    }

    private func mid(_ ts: Set<UITouch>) -> CGPoint {
        let pts = ts.map { $0.location(in: self) }
        return CGPoint(x: pts.map(\.x).reduce(0, +) / CGFloat(pts.count), y: pts.map(\.y).reduce(0, +) / CGFloat(pts.count))
    }
}

// MARK: - Clavier

extension Notification.Name {
    static let toggleSoftKeyboard = Notification.Name("PocketDesk.toggleSoftKeyboard")
}

struct KeySink: UIViewRepresentable {
    let model: DesktopModel
    func makeUIView(context: Context) -> KeySinkView { KeySinkView(model: model) }
    func updateUIView(_ uiView: KeySinkView, context: Context) { uiView.ensureFocus() }
}

/// Reste « premier répondeur » pour capter le clavier : un clavier Bluetooth tape directement sur le bureau,
/// et le bouton Clavier fait apparaître celui de l'iPhone.
final class KeySinkView: UIView, UIKeyInput {
    private let model: DesktopModel
    private var softKeyboard = false
    private let noKeyboard = UIView(frame: .zero)

    var autocorrectionType: UITextAutocorrectionType = .no
    var autocapitalizationType: UITextAutocapitalizationType = .none
    var spellCheckingType: UITextSpellCheckingType = .no
    var smartQuotesType: UITextSmartQuotesType = .no
    var smartDashesType: UITextSmartDashesType = .no
    var smartInsertDeleteType: UITextSmartInsertDeleteType = .no
    var keyboardType: UIKeyboardType = .default
    var returnKeyType: UIReturnKeyType = .default

    init(model: DesktopModel) {
        self.model = model
        super.init(frame: .zero)
        NotificationCenter.default.addObserver(self, selector: #selector(toggle), name: .toggleSoftKeyboard, object: nil)
        NotificationCenter.default.addObserver(self, selector: #selector(refocus), name: UIApplication.didBecomeActiveNotification, object: nil)
    }

    required init?(coder: NSCoder) { fatalError() }

    override var canBecomeFirstResponder: Bool { true }
    override var inputView: UIView? { softKeyboard ? nil : noKeyboard }

    override func didMoveToWindow() {
        super.didMoveToWindow()
        ensureFocus()
    }

    func ensureFocus() {
        DispatchQueue.main.async { [weak self] in
            guard let self, self.window != nil, !self.isFirstResponder else { return }
            self.becomeFirstResponder()
        }
    }

    @objc private func refocus() { ensureFocus() }

    @objc private func toggle() {
        softKeyboard.toggle()
        if !isFirstResponder { becomeFirstResponder() }
        reloadInputViews()
    }

    var hasText: Bool { true }
    func insertText(_ text: String) { model.typeText(text) }
    func deleteBackward() { model.backspace() }

    override func pressesBegan(_ presses: Set<UIPress>, with event: UIPressesEvent?) {
        var handled = false
        for press in presses {
            guard let key = press.key else { continue }
            let mods = key.modifierFlags
            if mods.contains(.command) || mods.contains(.control) {
                if model.shortcut(key.charactersIgnoringModifiers) { handled = true; continue }
            }
            switch key.keyCode {
            case .keyboardEscape: model.special(.escape); handled = true
            case .keyboardUpArrow: model.special(.up); handled = true
            case .keyboardDownArrow: model.special(.down); handled = true
            case .keyboardPageUp: model.scroll(dx: 0, dy: -500); handled = true
            case .keyboardPageDown: model.scroll(dx: 0, dy: 500); handled = true
            default: break
            }
        }
        if !handled { super.pressesBegan(presses, with: event) }
    }
}
