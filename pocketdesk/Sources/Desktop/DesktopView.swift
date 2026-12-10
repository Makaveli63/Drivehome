import SwiftUI
import UIKit

/// Le bureau complet : fond d'écran, fenêtres, barre de menus, dock, lanceur et curseur.
struct DesktopView: View {
    @EnvironmentObject private var model: DesktopModel

    var body: some View {
        ZStack(alignment: .topLeading) {
            WallpaperView(wallpaper: model.wallpaper)
                .hit("wallpaper", layer: Layer.wallpaper,
                     click: { _ in model.closeOverlays() },
                     rightClick: { _ in model.showDesktopMenu(at: model.cursor) })

            ForEach(model.windows) { win in
                WindowView(window: win)
                    .environment(\.deskWindowID, win.id)
                    .zIndex(Double(model.windows.firstIndex { $0.id == win.id } ?? 0))
            }

            MenuBarView()
                .zIndex(10_000)

            DockView()
                .frame(width: model.desktopSize.width, height: model.desktopSize.height, alignment: .bottom)
                .zIndex(10_001)

            if model.calendarOpen {
                CalendarPopover()
                    .zIndex(15_000)
            }

            if model.launcherOpen {
                LauncherView()
                    .transition(.opacity.combined(with: .scale(scale: 1.04)))
                    .zIndex(20_000)
            }

            if let menu = model.contextMenu {
                ContextMenuView(menu: menu)
                    .zIndex(30_000)
            }

            CursorView()
                .position(x: model.cursor.x + 9, y: model.cursor.y + 12)
                .allowsHitTesting(false)
                .zIndex(40_000)
        }
        .frame(width: model.desktopSize.width, height: model.desktopSize.height, alignment: .topLeading)
        .coordinateSpace(name: deskSpace)
        .clipped()
        .environment(\.colorScheme, .light)
    }
}

// MARK: - Fond d'écran

struct WallpaperView: View {
    let wallpaper: Wallpaper
    var body: some View {
        ZStack {
            LinearGradient(colors: wallpaper.colors, startPoint: .topLeading, endPoint: .bottomTrailing)
            RadialGradient(colors: [Color.white.opacity(0.35), .clear], center: .init(x: 0.25, y: 0.2), startRadius: 0, endRadius: 700)
            RadialGradient(colors: [wallpaper.colors[0].opacity(0.45), .clear], center: .init(x: 0.85, y: 0.85), startRadius: 0, endRadius: 600)
        }
        .ignoresSafeArea()
    }
}

// MARK: - Barre de menus

struct MenuBarView: View {
    @EnvironmentObject private var model: DesktopModel

    var body: some View {
        HStack(spacing: 14) {
            Image(systemName: "square.grid.2x2.fill")
                .font(.system(size: 14, weight: .semibold))
                .padding(.horizontal, 10)
                .frame(height: DesktopModel.menuBarHeight)
                .contentShape(Rectangle())
                .onDeskClick("menubar-launcher", layer: Layer.chrome) { model.toggleLauncher() }

            Text(model.frontWindow?.title ?? "Bureau")
                .font(.system(size: 13, weight: .semibold))

            if let front = model.frontWindow {
                Text("Fermer")
                    .font(.system(size: 13))
                    .foregroundColor(.white.opacity(0.85))
                    .onDeskClick("menubar-close", layer: Layer.chrome) { model.close(front.id) }
                Text("Réduire")
                    .font(.system(size: 13))
                    .foregroundColor(.white.opacity(0.85))
                    .onDeskClick("menubar-min", layer: Layer.chrome) { model.minimize(front.id) }
            }

            Spacer()

            BatteryLabel()
            Image(systemName: "wifi").font(.system(size: 13, weight: .semibold))

            TimelineView(.everyMinute) { ctx in
                Text(ctx.date.formatted(.dateTime.weekday(.abbreviated).day().month(.abbreviated).hour().minute()))
                    .font(.system(size: 13, weight: .medium))
            }
            .padding(.horizontal, 8)
            .frame(height: DesktopModel.menuBarHeight)
            .contentShape(Rectangle())
            .onDeskClick("menubar-clock", layer: Layer.chrome) {
                let open = !model.calendarOpen
                model.closeOverlays()
                model.calendarOpen = open
            }
        }
        .foregroundColor(.white)
        .padding(.horizontal, 6)
        .frame(width: model.desktopSize.width, height: DesktopModel.menuBarHeight)
        .background(.ultraThinMaterial.opacity(0.9))
        .background(Color.black.opacity(0.25))
        .hit("menubar", layer: Layer.chrome - 1)
    }
}

struct BatteryLabel: View {
    @State private var level: Float = UIDevice.current.batteryLevel
    @State private var charging = false

    var body: some View {
        HStack(spacing: 4) {
            if level >= 0 { Text("\(Int(level * 100)) %").font(.system(size: 12, weight: .medium)) }
            Image(systemName: charging ? "battery.100.bolt" : symbol).font(.system(size: 14))
        }
        .onAppear {
            UIDevice.current.isBatteryMonitoringEnabled = true
            refresh()
        }
        .onReceive(NotificationCenter.default.publisher(for: UIDevice.batteryLevelDidChangeNotification)) { _ in refresh() }
        .onReceive(NotificationCenter.default.publisher(for: UIDevice.batteryStateDidChangeNotification)) { _ in refresh() }
    }

    private var symbol: String {
        switch level {
        case ..<0: return "battery.100"
        case ..<0.15: return "battery.0"
        case ..<0.4: return "battery.25"
        case ..<0.65: return "battery.50"
        case ..<0.9: return "battery.75"
        default: return "battery.100"
        }
    }

    private func refresh() {
        level = UIDevice.current.batteryLevel
        charging = UIDevice.current.batteryState == .charging || UIDevice.current.batteryState == .full
    }
}

// MARK: - Dock

struct DockView: View {
    @EnvironmentObject private var model: DesktopModel

    var body: some View {
        HStack(spacing: 10) {
            DockIcon(id: "dock-launcher", symbol: "square.grid.3x3.fill", tint: Color(white: 0.25), label: "Applications", running: false) {
                model.toggleLauncher()
            }
            Divider().frame(height: 44).overlay(Color.white.opacity(0.4))
            ForEach(AppKind.allCases) { app in
                DockIcon(id: "dock-\(app.rawValue)", symbol: app.symbol, tint: app.tint, label: app.name, running: model.isRunning(app)) {
                    model.dockActivate(app)
                }
            }
            Divider().frame(height: 44).overlay(Color.white.opacity(0.4))
            ForEach(WebShortcut.all) { web in
                DockIcon(id: "dock-web-\(web.id)", symbol: web.symbol, tint: web.tint, label: web.name, running: model.isRunning(web)) {
                    model.dockActivate(web)
                }
            }
        }
        .padding(.horizontal, 12)
        .padding(.vertical, 8)
        .background(RoundedRectangle(cornerRadius: 22, style: .continuous).fill(.ultraThinMaterial))
        .overlay(RoundedRectangle(cornerRadius: 22, style: .continuous).stroke(Color.white.opacity(0.35), lineWidth: 1))
        .shadow(color: .black.opacity(0.25), radius: 18, y: 6)
        .hit("dock", layer: Layer.chrome - 1)
        .padding(.bottom, 8)
    }
}

struct DockIcon: View {
    @EnvironmentObject private var model: DesktopModel
    let id: String
    let symbol: String
    let tint: Color
    let label: String
    let running: Bool
    let action: () -> Void

    private var hovered: Bool {
        // le curseur survole-t-il l'icône ? (approximation via le registre : simple effet visuel)
        false
    }

    var body: some View {
        VStack(spacing: 3) {
            AppIconView(symbol: symbol, tint: tint, size: 52)
            Circle()
                .fill(Color.white.opacity(running ? 0.9 : 0))
                .frame(width: 5, height: 5)
        }
        .onDeskClick(id, layer: Layer.chrome, action)
    }
}

struct AppIconView: View {
    let symbol: String
    let tint: Color
    var size: CGFloat = 52

    var body: some View {
        RoundedRectangle(cornerRadius: size * 0.24, style: .continuous)
            .fill(LinearGradient(colors: [tint.opacity(0.85), tint], startPoint: .top, endPoint: .bottom))
            .overlay(
                Image(systemName: symbol)
                    .font(.system(size: size * 0.46, weight: .semibold))
                    .foregroundColor(.white)
            )
            .overlay(RoundedRectangle(cornerRadius: size * 0.24, style: .continuous).stroke(Color.white.opacity(0.25), lineWidth: 1))
            .frame(width: size, height: size)
            .shadow(color: .black.opacity(0.18), radius: 3, y: 2)
    }
}

// MARK: - Lanceur

struct LauncherView: View {
    @EnvironmentObject private var model: DesktopModel

    var body: some View {
        ZStack(alignment: .top) {
            Rectangle()
                .fill(.ultraThinMaterial)
                .overlay(Color.black.opacity(0.25))
                .hit("launcher-bg", layer: Layer.launcher, click: { _ in model.closeOverlays() })

            VStack(spacing: 34) {
                HStack(spacing: 10) {
                    Image(systemName: "magnifyingglass").foregroundColor(.white.opacity(0.8))
                    DeskTextField(id: "launcher-search-field", placeholder: "Rechercher une appli ou sur le web",
                                  text: $model.launcherQuery, font: .system(size: 18), layer: Layer.launcher + 1) {
                        model.launchFirstResult()
                    }
                    .foregroundColor(.white)
                    .disabled(true)
                    if model.focusID == "launcher-search" {
                        Caret()
                    }
                }
                .padding(.horizontal, 16)
                .frame(width: 520, height: 46)
                .background(Capsule().fill(Color.white.opacity(0.18)))
                .overlay(Capsule().stroke(Color.white.opacity(0.3), lineWidth: 1))

                let columns = Array(repeating: GridItem(.fixed(120), spacing: 26), count: 6)
                LazyVGrid(columns: columns, spacing: 30) {
                    ForEach(model.launchItems) { item in
                        VStack(spacing: 8) {
                            AppIconView(symbol: item.symbol, tint: item.tint, size: 72)
                            Text(item.name)
                                .font(.system(size: 13, weight: .medium))
                                .foregroundColor(.white)
                                .lineLimit(1)
                        }
                        .frame(width: 120)
                        .onDeskClick("launch-\(item.id)", layer: Layer.launcher + 1) {
                            model.closeOverlays()
                            item.action()
                        }
                    }
                }
                .frame(maxWidth: 900)
            }
            .padding(.top, 90)
        }
        .frame(width: model.desktopSize.width, height: model.desktopSize.height)
    }
}

// MARK: - Menu contextuel

struct ContextMenuView: View {
    @EnvironmentObject private var model: DesktopModel
    let menu: ContextMenu

    var body: some View {
        VStack(alignment: .leading, spacing: 2) {
            ForEach(menu.items) { item in
                HStack(spacing: 10) {
                    Image(systemName: item.symbol).frame(width: 18)
                    Text(item.title)
                    Spacer()
                }
                .font(.system(size: 13))
                .padding(.horizontal, 10)
                .frame(height: 28)
                .contentShape(Rectangle())
                .background(RoundedRectangle(cornerRadius: 6).fill(hovering(item) ? Color.accentColor.opacity(0.85) : .clear))
                .foregroundColor(hovering(item) ? .white : .primary)
                .onDeskClick("ctx-\(item.id)", layer: Layer.menu + 1) {
                    model.contextMenu = nil
                    item.action()
                }
            }
        }
        .padding(5)
        .frame(width: 250)
        .background(RoundedRectangle(cornerRadius: 10).fill(.regularMaterial))
        .overlay(RoundedRectangle(cornerRadius: 10).stroke(Color.black.opacity(0.1), lineWidth: 1))
        .shadow(color: .black.opacity(0.25), radius: 14, y: 6)
        .hit("ctx-bg", layer: Layer.menu)
        .offset(x: min(menu.origin.x, model.desktopSize.width - 260),
                y: min(menu.origin.y, model.desktopSize.height - CGFloat(menu.items.count) * 30 - 20))
    }

    private func hovering(_ item: ContextMenu.Item) -> Bool {
        let x = min(menu.origin.x, model.desktopSize.width - 260)
        let y = min(menu.origin.y, model.desktopSize.height - CGFloat(menu.items.count) * 30 - 20)
        guard let i = menu.items.firstIndex(where: { $0.id == item.id }) else { return false }
        let row = CGRect(x: x + 5, y: y + 5 + CGFloat(i) * 30, width: 240, height: 28)
        return row.contains(model.cursor)
    }
}

// MARK: - Curseur

struct CursorView: View {
    var body: some View {
        ArrowShape()
            .fill(Color.black)
            .overlay(ArrowShape().stroke(Color.white, lineWidth: 1.6))
            .frame(width: 18, height: 24)
            .shadow(color: .black.opacity(0.35), radius: 2, y: 1)
    }
}

struct ArrowShape: Shape {
    func path(in r: CGRect) -> Path {
        var p = Path()
        let w = r.width, h = r.height
        p.move(to: CGPoint(x: 0, y: 0))
        p.addLine(to: CGPoint(x: 0, y: h * 0.86))
        p.addLine(to: CGPoint(x: w * 0.27, y: h * 0.66))
        p.addLine(to: CGPoint(x: w * 0.45, y: h))
        p.addLine(to: CGPoint(x: w * 0.62, y: h * 0.93))
        p.addLine(to: CGPoint(x: w * 0.45, y: h * 0.6))
        p.addLine(to: CGPoint(x: w * 0.82, y: h * 0.6))
        p.closeSubpath()
        return p
    }
}
