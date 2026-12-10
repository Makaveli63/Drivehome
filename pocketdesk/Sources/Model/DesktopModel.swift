import SwiftUI
import UIKit

// MARK: - Applications

enum AppKind: String, Codable, CaseIterable, Identifiable {
    case browser, notes, photos, calculator, calendar, settings

    var id: String { rawValue }

    var name: String {
        switch self {
        case .browser: return "Navigateur"
        case .notes: return "Notes"
        case .photos: return "Photos"
        case .calculator: return "Calculatrice"
        case .calendar: return "Calendrier"
        case .settings: return "Réglages"
        }
    }

    var symbol: String {
        switch self {
        case .browser: return "safari"
        case .notes: return "note.text"
        case .photos: return "photo.on.rectangle"
        case .calculator: return "plus.forwardslash.minus"
        case .calendar: return "calendar"
        case .settings: return "gearshape.fill"
        }
    }

    var tint: Color {
        switch self {
        case .browser: return Color(red: 0.16, green: 0.47, blue: 0.96)
        case .notes: return Color(red: 0.98, green: 0.76, blue: 0.18)
        case .photos: return Color(red: 0.93, green: 0.33, blue: 0.45)
        case .calculator: return Color(red: 0.30, green: 0.30, blue: 0.33)
        case .calendar: return Color(red: 0.92, green: 0.27, blue: 0.23)
        case .settings: return Color(red: 0.45, green: 0.47, blue: 0.52)
        }
    }

    var defaultSize: CGSize {
        switch self {
        case .browser: return CGSize(width: 1100, height: 720)
        case .notes: return CGSize(width: 760, height: 520)
        case .photos: return CGSize(width: 900, height: 620)
        case .calculator: return CGSize(width: 300, height: 430)
        case .calendar: return CGSize(width: 440, height: 420)
        case .settings: return CGSize(width: 620, height: 520)
        }
    }

    /// Une seule fenêtre à la fois pour ces applis.
    var singleWindow: Bool { self != .browser && self != .notes }
}

/// Site web épinglé dans le dock comme une appli.
struct WebShortcut: Identifiable {
    let id: String
    let name: String
    let url: String
    let symbol: String
    let tint: Color

    static let all: [WebShortcut] = [
        WebShortcut(id: "youtube", name: "YouTube", url: "https://www.youtube.com", symbol: "play.rectangle.fill", tint: Color(red: 0.93, green: 0.12, blue: 0.12)),
        WebShortcut(id: "instagram", name: "Instagram", url: "https://www.instagram.com", symbol: "camera.fill", tint: Color(red: 0.84, green: 0.22, blue: 0.53)),
    ]
}

struct DeskWindow: Identifiable {
    let id = UUID()
    var app: AppKind
    var title: String
    var frame: CGRect
    var minimized = false
    var maximized = false
    var restoreFrame: CGRect?
}

struct ContextMenu {
    struct Item: Identifiable {
        let id = UUID()
        let title: String
        let symbol: String
        let action: () -> Void
    }
    var origin: CGPoint
    var items: [Item]
}

enum Wallpaper: String, CaseIterable, Identifiable {
    case aube, ocean, foret, nuit, sable, aurore
    var id: String { rawValue }
    var name: String {
        switch self {
        case .aube: return "Aube"
        case .ocean: return "Océan"
        case .foret: return "Forêt"
        case .nuit: return "Nuit"
        case .sable: return "Sable"
        case .aurore: return "Aurore"
        }
    }
    var colors: [Color] {
        switch self {
        case .aube: return [Color(red: 0.98, green: 0.63, blue: 0.48), Color(red: 0.55, green: 0.42, blue: 0.85), Color(red: 0.20, green: 0.25, blue: 0.55)]
        case .ocean: return [Color(red: 0.36, green: 0.85, blue: 0.86), Color(red: 0.07, green: 0.55, blue: 0.80), Color(red: 0.04, green: 0.20, blue: 0.45)]
        case .foret: return [Color(red: 0.72, green: 0.86, blue: 0.55), Color(red: 0.23, green: 0.55, blue: 0.36), Color(red: 0.07, green: 0.25, blue: 0.20)]
        case .nuit: return [Color(red: 0.20, green: 0.22, blue: 0.38), Color(red: 0.09, green: 0.10, blue: 0.20), Color(red: 0.02, green: 0.02, blue: 0.06)]
        case .sable: return [Color(red: 0.99, green: 0.93, blue: 0.80), Color(red: 0.93, green: 0.76, blue: 0.56), Color(red: 0.70, green: 0.48, blue: 0.36)]
        case .aurore: return [Color(red: 0.36, green: 0.95, blue: 0.70), Color(red: 0.20, green: 0.45, blue: 0.80), Color(red: 0.30, green: 0.10, blue: 0.40)]
        }
    }
}

// MARK: - Saisie de texte

/// Ce qui reçoit les frappes du clavier (champ de texte, page web...).
protocol TextSink: AnyObject {
    func insert(_ text: String)
    func backspace()
    func enter()
}

final class ClosureSink: TextSink {
    let onInsert: (String) -> Void
    let onBackspace: () -> Void
    let onEnter: () -> Void
    init(insert: @escaping (String) -> Void, backspace: @escaping () -> Void, enter: @escaping () -> Void) {
        onInsert = insert; onBackspace = backspace; onEnter = enter
    }
    func insert(_ text: String) { onInsert(text) }
    func backspace() { onBackspace() }
    func enter() { onEnter() }
}

// MARK: - Zones cliquables

enum DragPhase { case began, changed, ended }

/// Élément du bureau qui réagit au curseur. Le bureau affiché sur l'écran externe ne reçoit
/// aucun toucher : c'est le modèle qui retrouve l'élément sous le curseur et appelle ses actions.
struct HitTarget {
    var frame: CGRect = .zero
    var layer: Int = 0
    var windowID: UUID?
    var onClick: ((CGPoint) -> Void)?
    var onDoubleClick: ((CGPoint) -> Void)?
    var onRightClick: ((CGPoint) -> Void)?
    var onDrag: ((DragPhase, CGPoint, CGSize) -> Void)?
    var onScroll: ((CGPoint, CGSize) -> Void)?
}

enum Layer {
    static let wallpaper = 0
    static let windows = 100
    static let chrome = 10_000
    static let popover = 15_000
    static let launcher = 20_000
    static let menu = 30_000
}

// MARK: - Modèle

final class DesktopModel: ObservableObject {
    static let shared = DesktopModel()

    // Écran
    @Published var externalConnected = false
    @Published var desktopSize = CGSize(width: 1280, height: 720)

    // Fenêtres (la dernière est au premier plan)
    @Published var windows: [DeskWindow] = []
    @Published var launcherOpen = false
    @Published var launcherQuery = ""
    @Published var calendarOpen = false
    @Published var contextMenu: ContextMenu?

    // Curseur et texte
    @Published var cursor = CGPoint(x: 640, y: 360)
    @Published var focusID: String?
    private(set) var textSink: TextSink?

    // Réglages
    @Published var wallpaper: Wallpaper { didSet { defaults.set(wallpaper.rawValue, forKey: "wallpaper") } }
    @Published var cursorSpeed: Double { didSet { defaults.set(cursorSpeed, forKey: "cursorSpeed") } }
    @Published var naturalScroll: Bool { didSet { defaults.set(naturalScroll, forKey: "naturalScroll") } }

    // Données des applis
    var browsers: [UUID: BrowserController] = [:]
    let notes = NotesStore()
    lazy var photos = PhotoLibrary()

    static let menuBarHeight: CGFloat = 30
    static let dockHeight: CGFloat = 84

    private let defaults = UserDefaults.standard
    private var targets: [String: HitTarget] = [:]
    private var pressTarget: HitTarget?
    private var pressPoint: CGPoint = .zero
    private var pressed = false
    private var dragging = false
    private var lastClick: (time: Date, point: CGPoint) = (.distantPast, .zero)

    init() {
        wallpaper = Wallpaper(rawValue: defaults.string(forKey: "wallpaper") ?? "") ?? .ocean
        cursorSpeed = defaults.object(forKey: "cursorSpeed") as? Double ?? 1.0
        naturalScroll = defaults.object(forKey: "naturalScroll") as? Bool ?? true
    }

    /// Zone utile pour les fenêtres (sous la barre de menus, au-dessus du dock).
    var workArea: CGRect {
        CGRect(x: 0, y: Self.menuBarHeight, width: desktopSize.width,
               height: desktopSize.height - Self.menuBarHeight - Self.dockHeight + 8)
    }

    // MARK: Écran externe

    func screenConnected(size: CGSize) {
        desktopSize = size
        externalConnected = true
        cursor = CGPoint(x: size.width / 2, y: size.height / 2)
        for i in windows.indices { windows[i].frame = fit(windows[i].frame) }
        UIApplication.shared.isIdleTimerDisabled = true
    }

    func screenDisconnected() {
        externalConnected = false
        desktopSize = CGSize(width: 1280, height: 720)
        cursor = CGPoint(x: 640, y: 360)
        for i in windows.indices { windows[i].frame = fit(windows[i].frame) }
        UIApplication.shared.isIdleTimerDisabled = false
    }

    // MARK: Fenêtres

    @discardableResult
    func open(_ app: AppKind, url: String? = nil, title: String? = nil) -> UUID {
        closeOverlays()
        if app.singleWindow, let existing = windows.first(where: { $0.app == app }) {
            restore(existing.id)
            return existing.id
        }
        let size = app.defaultSize
        let area = workArea
        let w = min(size.width, area.width - 40), h = min(size.height, area.height - 30)
        let offset = CGFloat(windows.count % 6) * 30
        let frame = CGRect(x: area.midX - w / 2 + offset - 60, y: area.minY + max(10, (area.height - h) / 2 - 40) + offset, width: w, height: h)
        var win = DeskWindow(app: app, title: title ?? app.name, frame: fit(frame))
        if app == .browser {
            let controller = BrowserController(start: url ?? "https://www.google.com")
            browsers[win.id] = controller
            if let title { win.title = title }
        }
        withAnimation(.spring(response: 0.3, dampingFraction: 0.85)) { windows.append(win) }
        return win.id
    }

    func openWeb(_ shortcut: WebShortcut) {
        open(.browser, url: shortcut.url, title: shortcut.name)
    }

    func close(_ id: UUID) {
        if focusID?.hasPrefix(id.uuidString) == true { unfocusText() }
        if let b = browsers.removeValue(forKey: id) { b.tearDown() }
        withAnimation(.easeOut(duration: 0.18)) { windows.removeAll { $0.id == id } }
    }

    func bringToFront(_ id: UUID) {
        guard let i = windows.firstIndex(where: { $0.id == id }), i != windows.count - 1 else { return }
        let w = windows.remove(at: i)
        windows.append(w)
    }

    func minimize(_ id: UUID) {
        guard let i = windows.firstIndex(where: { $0.id == id }) else { return }
        withAnimation(.easeInOut(duration: 0.22)) { windows[i].minimized = true }
    }

    func restore(_ id: UUID) {
        guard let i = windows.firstIndex(where: { $0.id == id }) else { return }
        withAnimation(.easeInOut(duration: 0.22)) { windows[i].minimized = false }
        bringToFront(id)
    }

    func toggleMaximize(_ id: UUID) {
        guard let i = windows.firstIndex(where: { $0.id == id }) else { return }
        withAnimation(.spring(response: 0.3, dampingFraction: 0.9)) {
            if windows[i].maximized, let r = windows[i].restoreFrame {
                windows[i].frame = r
                windows[i].maximized = false
            } else {
                windows[i].restoreFrame = windows[i].frame
                windows[i].frame = workArea
                windows[i].maximized = true
            }
        }
    }

    func setFrame(_ id: UUID, _ frame: CGRect, animated: Bool = false) {
        guard let i = windows.firstIndex(where: { $0.id == id }) else { return }
        if animated {
            withAnimation(.spring(response: 0.28, dampingFraction: 0.9)) { windows[i].frame = frame }
        } else {
            windows[i].frame = frame
        }
    }

    func window(_ id: UUID) -> DeskWindow? { windows.first { $0.id == id } }

    var frontWindow: DeskWindow? { windows.last { !$0.minimized } }

    /// Clic sur une icône du dock : ouvre, ramène ou réduit.
    func dockActivate(_ app: AppKind) {
        let mine = windows.filter { $0.app == app }
        guard let last = mine.last else { open(app); return }
        if let front = frontWindow, front.app == app, !front.minimized { minimize(front.id); return }
        restore(last.id)
    }

    func dockActivate(_ web: WebShortcut) {
        if let win = windows.last(where: { $0.app == .browser && $0.title == web.name }) {
            if frontWindow?.id == win.id { minimize(win.id) } else { restore(win.id) }
        } else {
            openWeb(web)
        }
    }

    func isRunning(_ app: AppKind) -> Bool { windows.contains { $0.app == app } }
    func isRunning(_ web: WebShortcut) -> Bool { windows.contains { $0.app == .browser && $0.title == web.name } }

    func fit(_ r: CGRect) -> CGRect {
        let area = workArea
        var f = r
        f.size.width = min(max(f.width, 260), area.width)
        f.size.height = min(max(f.height, 180), area.height)
        f.origin.x = min(max(f.minX, area.minX - f.width + 120), area.maxX - 120)
        f.origin.y = min(max(f.minY, area.minY), area.maxY - 60)
        return f
    }

    // MARK: Surcouches

    func toggleLauncher() {
        let open = !launcherOpen
        closeOverlays()
        launcherQuery = ""
        withAnimation(.easeOut(duration: 0.2)) { launcherOpen = open }
        if open {
            focus("launcher-search", sink: ClosureSink(
                insert: { [weak self] in self?.launcherQuery += $0 },
                backspace: { [weak self] in _ = self?.launcherQuery.popLast() },
                enter: { [weak self] in self?.launchFirstResult() }))
        }
    }

    func closeOverlays() {
        if launcherOpen { withAnimation(.easeOut(duration: 0.15)) { launcherOpen = false } }
        calendarOpen = false
        contextMenu = nil
        if focusID == "launcher-search" { unfocusText() }
    }

    struct LaunchItem: Identifiable {
        let id: String
        let name: String
        let symbol: String
        let tint: Color
        let action: () -> Void
    }

    var launchItems: [LaunchItem] {
        let apps = AppKind.allCases.map { app in
            LaunchItem(id: app.rawValue, name: app.name, symbol: app.symbol, tint: app.tint) { [weak self] in self?.open(app) }
        }
        let webs = WebShortcut.all.map { web in
            LaunchItem(id: web.id, name: web.name, symbol: web.symbol, tint: web.tint) { [weak self] in self?.openWeb(web) }
        }
        let all = apps + webs
        let q = launcherQuery.trimmingCharacters(in: .whitespaces)
        guard !q.isEmpty else { return all }
        var found = all.filter { $0.name.localizedCaseInsensitiveContains(q) }
        found.append(LaunchItem(id: "web-search", name: "Rechercher « \(q) »", symbol: "magnifyingglass", tint: .gray) { [weak self] in
            self?.open(.browser, url: q)
        })
        return found
    }

    func launchFirstResult() {
        guard let item = launchItems.first else { return }
        closeOverlays()
        item.action()
    }

    func showDesktopMenu(at p: CGPoint) {
        contextMenu = ContextMenu(origin: p, items: [
            .init(title: "Nouvelle fenêtre du navigateur", symbol: "safari") { [weak self] in self?.open(.browser) },
            .init(title: "Nouvelle note", symbol: "square.and.pencil") { [weak self] in
                guard let self else { return }
                self.notes.create()
                self.open(.notes)
            },
            .init(title: "Changer de fond d'écran", symbol: "photo") { [weak self] in
                guard let self else { return }
                let all = Wallpaper.allCases
                let i = all.firstIndex(of: self.wallpaper) ?? 0
                withAnimation(.easeInOut(duration: 0.6)) { self.wallpaper = all[(i + 1) % all.count] }
            },
            .init(title: "Réglages", symbol: "gearshape") { [weak self] in self?.open(.settings) },
        ])
    }

    // MARK: Texte

    func focus(_ id: String, sink: TextSink) {
        focusID = id
        textSink = sink
    }

    func unfocusText() {
        focusID = nil
        textSink = nil
    }

    func typeText(_ text: String) {
        for ch in text {
            if ch == "\n" || ch == "\r" { textSink?.enter() } else { textSink?.insert(String(ch)) }
        }
    }

    func backspace() { textSink?.backspace() }

    func escape() {
        if contextMenu != nil || launcherOpen || calendarOpen { closeOverlays() } else { unfocusText() }
    }

    // MARK: Zones cliquables

    func register(_ key: String, _ target: HitTarget) { targets[key] = target }

    func updateFrame(_ key: String, _ frame: CGRect) { targets[key]?.frame = frame }

    func unregister(_ key: String) { targets.removeValue(forKey: key) }

    /// Centre d'une zone cliquable dont la clé se termine par `suffix` (tests automatiques).
    func targetCenter(_ suffix: String) -> CGPoint? {
        guard let t = targets.first(where: { $0.key.hasSuffix(suffix) })?.value else { return nil }
        return CGPoint(x: t.frame.midX, y: t.frame.midY)
    }

    private func effectiveLayer(_ t: HitTarget) -> Int? {
        guard let wid = t.windowID else { return t.layer }
        guard let i = windows.firstIndex(where: { $0.id == wid }), !windows[i].minimized else { return nil }
        return Layer.windows + i * 10 + t.layer
    }

    func hitTest(_ p: CGPoint, require: (HitTarget) -> Bool = { _ in true }) -> HitTarget? {
        var best: HitTarget?
        var bestLayer = Int.min
        var bestArea = CGFloat.greatestFiniteMagnitude
        for t in targets.values where t.frame.contains(p) {
            guard let layer = effectiveLayer(t) else { continue }
            if let wid = t.windowID, let w = window(wid), !w.frame.insetBy(dx: -8, dy: -8).contains(p) { continue }
            let area = t.frame.width * t.frame.height
            if layer > bestLayer || (layer == bestLayer && area < bestArea) {
                best = t; bestLayer = layer; bestArea = area
            }
        }
        guard let hit = best, require(hit) else {
            // pour le défilement : chercher la zone défilante la plus haute sous le curseur
            if best != nil {
                return targets.values
                    .filter { $0.frame.contains(p) && require($0) && effectiveLayer($0) != nil }
                    .max { (effectiveLayer($0) ?? 0, -$0.frame.width * $0.frame.height) < (effectiveLayer($1) ?? 0, -$1.frame.width * $1.frame.height) }
            }
            return nil
        }
        return hit
    }

    private func local(_ t: HitTarget, _ p: CGPoint) -> CGPoint {
        CGPoint(x: p.x - t.frame.minX, y: p.y - t.frame.minY)
    }

    // MARK: Curseur

    func moveCursor(dx: CGFloat, dy: CGFloat) {
        setCursor(CGPoint(x: cursor.x + dx, y: cursor.y + dy))
    }

    func setCursor(_ p: CGPoint) {
        cursor = CGPoint(x: min(max(p.x, 0), desktopSize.width - 1), y: min(max(p.y, 0), desktopSize.height - 1))
        guard pressed, let t = pressTarget, let drag = t.onDrag else { return }
        let tr = CGSize(width: cursor.x - pressPoint.x, height: cursor.y - pressPoint.y)
        if !dragging && hypot(tr.width, tr.height) > 3 {
            dragging = true
            drag(.began, local(t, pressPoint), .zero)
        }
        if dragging { drag(.changed, local(t, pressPoint), tr) }
    }

    func mouseDown() {
        pressed = true
        dragging = false
        pressPoint = cursor
        pressTarget = hitTest(cursor)
        if let wid = pressTarget?.windowID { bringToFront(wid) }
    }

    func mouseUp() {
        guard pressed else { return }
        pressed = false
        if dragging, let t = pressTarget {
            dragging = false
            let tr = CGSize(width: cursor.x - pressPoint.x, height: cursor.y - pressPoint.y)
            t.onDrag?(.ended, local(t, pressPoint), tr)
        } else {
            performClick(on: pressTarget)
        }
        pressTarget = nil
    }

    func click() {
        mouseDown()
        mouseUp()
    }

    private func performClick(on target: HitTarget?) {
        if contextMenu != nil, (target?.layer ?? 0) < Layer.menu || target?.windowID != nil {
            contextMenu = nil
            return
        }
        if calendarOpen, (target?.layer ?? 0) < Layer.popover || target?.windowID != nil { calendarOpen = false }
        guard let t = target else { return }
        let now = Date()
        let isDouble = now.timeIntervalSince(lastClick.time) < 0.4 && hypot(cursor.x - lastClick.point.x, cursor.y - lastClick.point.y) < 6
        lastClick = isDouble ? (.distantPast, .zero) : (now, cursor)
        let previousFocus = focusID
        let p = local(t, cursor)
        if isDouble, let dbl = t.onDoubleClick {
            dbl(p)
        } else {
            unfocusTextIfNeeded(previousFocus)
            t.onClick?(p)
        }
    }

    /// Un clic ailleurs fait perdre le focus au champ de texte (le nouvel élément le reprend s'il en a besoin).
    private func unfocusTextIfNeeded(_ previous: String?) {
        if previous != nil { unfocusText() }
    }

    func rightClick() {
        if contextMenu != nil { contextMenu = nil; return }
        guard let t = hitTest(cursor) else { return }
        if let wid = t.windowID { bringToFront(wid) }
        if let r = t.onRightClick { r(local(t, cursor)) }
    }

    func scroll(dx: CGFloat, dy: CGFloat) {
        guard let t = hitTest(cursor, require: { $0.onScroll != nil }), let s = t.onScroll else { return }
        s(local(t, cursor), CGSize(width: dx, height: dy))
    }

    // MARK: Raccourcis clavier

    enum Key { case escape, up, down, left, right, tab }

    func special(_ key: Key) {
        switch key {
        case .escape: escape()
        case .up: scroll(dx: 0, dy: -60)
        case .down: scroll(dx: 0, dy: 60)
        case .left, .right, .tab: break
        }
    }

    /// Cmd/Ctrl + lettre. Renvoie vrai si le raccourci est utilisé.
    func shortcut(_ letter: String) -> Bool {
        switch letter.lowercased() {
        case " ": toggleLauncher()
        case "w": if let w = frontWindow { close(w.id) }
        case "t", "n": open(.browser)
        case "m": if let w = frontWindow { minimize(w.id) }
        case "r": if let w = frontWindow, let b = browsers[w.id] { b.reload() }
        default: return false
        }
        return true
    }
}
