import SwiftUI

struct WindowView: View {
    @EnvironmentObject private var model: DesktopModel
    let window: DeskWindow

    @State private var dragStart: CGRect?
    @State private var snapPreview: CGRect?

    static let titleHeight: CGFloat = 38

    private var isFront: Bool { model.frontWindow?.id == window.id }

    var body: some View {
        ZStack(alignment: .topLeading) {
            if let snap = snapPreview {
                RoundedRectangle(cornerRadius: 14)
                    .fill(Color.white.opacity(0.18))
                    .overlay(RoundedRectangle(cornerRadius: 14).stroke(Color.white.opacity(0.6), lineWidth: 2))
                    .frame(width: snap.width, height: snap.height)
                    .offset(x: snap.minX - window.frame.minX, y: snap.minY - window.frame.minY)
            }

            VStack(spacing: 0) {
                titleBar
                content
                    .frame(maxWidth: .infinity, maxHeight: .infinity)
                    .background(Color.white)
            }
            .frame(width: window.frame.width, height: window.frame.height)
            .clipShape(RoundedRectangle(cornerRadius: window.maximized ? 0 : 12, style: .continuous))
            .overlay(RoundedRectangle(cornerRadius: window.maximized ? 0 : 12, style: .continuous)
                .stroke(Color.black.opacity(0.12), lineWidth: 1))
            .shadow(color: .black.opacity(isFront ? 0.35 : 0.18), radius: isFront ? 28 : 14, y: isFront ? 12 : 6)
            .hit("window-bg", layer: 0)

            if !window.maximized {
                resizeHandle
                    .offset(x: window.frame.width - 18, y: window.frame.height - 18)
            }
        }
        .offset(x: window.frame.minX, y: window.frame.minY)
        .opacity(window.minimized ? 0 : 1)
        .scaleEffect(window.minimized ? 0.3 : 1, anchor: .bottom)
        .allowsHitTesting(false)
    }

    // MARK: Barre de titre

    private var titleBar: some View {
        HStack(spacing: 8) {
            Image(systemName: window.app.symbol)
                .font(.system(size: 13, weight: .semibold))
                .foregroundColor(window.app.tint)
            Text(window.title)
                .font(.system(size: 13, weight: .semibold))
                .foregroundColor(isFront ? .primary : .secondary)
                .lineLimit(1)
            Spacer()
            ChromeButton(id: "btn-min", symbol: "minus") { model.minimize(window.id) }
            ChromeButton(id: "btn-max", symbol: window.maximized ? "arrow.down.right.and.arrow.up.left" : "arrow.up.left.and.arrow.down.right") {
                model.toggleMaximize(window.id)
            }
            ChromeButton(id: "btn-close", symbol: "xmark", destructive: true) { model.close(window.id) }
        }
        .padding(.leading, 14)
        .padding(.trailing, 6)
        .frame(height: Self.titleHeight)
        .background(Color(white: isFront ? 0.95 : 0.97))
        .overlay(Rectangle().fill(Color.black.opacity(0.08)).frame(height: 1), alignment: .bottom)
        .hit("titlebar", layer: 1,
             doubleClick: { _ in model.toggleMaximize(window.id) },
             drag: { phase, _, tr in moveWindow(phase, tr) })
    }

    private func moveWindow(_ phase: DragPhase, _ tr: CGSize) {
        switch phase {
        case .began:
            var start = window.frame
            if window.maximized, let r = window.restoreFrame {
                // détacher une fenêtre agrandie : elle reprend sa taille sous le curseur
                start = CGRect(x: model.cursor.x - r.width / 2, y: window.frame.minY, width: r.width, height: r.height)
                if let i = model.windows.firstIndex(where: { $0.id == window.id }) {
                    model.windows[i].maximized = false
                }
            }
            dragStart = start
            model.setFrame(window.id, start)
        case .changed:
            guard let s = dragStart else { return }
            model.setFrame(window.id, s.offsetBy(dx: tr.width, dy: tr.height))
            snapPreview = snapTarget()
        case .ended:
            if let snap = snapTarget() {
                if let i = model.windows.firstIndex(where: { $0.id == window.id }), let s = dragStart {
                    model.windows[i].restoreFrame = CGRect(origin: s.origin, size: s.size)
                    model.windows[i].maximized = snap == model.workArea
                }
                model.setFrame(window.id, snap, animated: true)
            } else {
                model.setFrame(window.id, model.fit(window.frame), animated: true)
            }
            dragStart = nil
            snapPreview = nil
        }
    }

    /// Aimantation : bord gauche/droit = demi-écran, haut = plein écran.
    private func snapTarget() -> CGRect? {
        let area = model.workArea
        let c = model.cursor
        if c.y <= area.minY + 4 { return area }
        if c.x <= 4 { return CGRect(x: area.minX, y: area.minY, width: area.width / 2, height: area.height) }
        if c.x >= model.desktopSize.width - 5 { return CGRect(x: area.midX, y: area.minY, width: area.width / 2, height: area.height) }
        return nil
    }

    // MARK: Poignée de redimensionnement

    private var resizeHandle: some View {
        Image(systemName: "arrow.up.left.and.arrow.down.right")
            .font(.system(size: 9, weight: .bold))
            .foregroundColor(.secondary.opacity(0.7))
            .frame(width: 22, height: 22)
            .contentShape(Rectangle())
            .hit("resize", layer: 5, drag: { phase, _, tr in
                switch phase {
                case .began: dragStart = window.frame
                case .changed:
                    guard let s = dragStart else { return }
                    let w = max(280, s.width + tr.width), h = max(200, s.height + tr.height)
                    model.setFrame(window.id, CGRect(x: s.minX, y: s.minY, width: w, height: h))
                case .ended: dragStart = nil
                }
            })
    }

    // MARK: Contenu

    @ViewBuilder private var content: some View {
        switch window.app {
        case .browser:
            if let controller = model.browsers[window.id] {
                BrowserView(controller: controller, windowID: window.id)
            }
        case .notes: NotesView(store: model.notes)
        case .photos: PhotosView(library: model.photos)
        case .calculator: CalculatorView()
        case .calendar: CalendarView()
        case .settings: SettingsView()
        }
    }
}

struct ChromeButton: View {
    let id: String
    let symbol: String
    var destructive = false
    let action: () -> Void

    var body: some View {
        Image(systemName: symbol)
            .font(.system(size: 11, weight: .bold))
            .foregroundColor(.secondary)
            .frame(width: 30, height: 26)
            .background(RoundedRectangle(cornerRadius: 6).fill(Color.black.opacity(0.05)))
            .onDeskClick(id, layer: 3, action)
    }
}
