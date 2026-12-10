import SwiftUI

// MARK: - Fenêtre courante (environnement)

private struct DeskWindowIDKey: EnvironmentKey {
    static let defaultValue: UUID? = nil
}

extension EnvironmentValues {
    /// Identifiant de la fenêtre qui contient la vue (nil pour le dock, la barre de menus...).
    var deskWindowID: UUID? {
        get { self[DeskWindowIDKey.self] }
        set { self[DeskWindowIDKey.self] = newValue }
    }
}

let deskSpace = "desk"

// MARK: - Zone cliquable

/// Rend une vue réactive au curseur du bureau (clic, double-clic, clic droit, glisser, défilement).
struct HitArea: ViewModifier {
    @EnvironmentObject private var model: DesktopModel
    @Environment(\.deskWindowID) private var windowID

    let id: String
    var layer: Int = 0
    var onClick: ((CGPoint) -> Void)?
    var onDoubleClick: ((CGPoint) -> Void)?
    var onRightClick: ((CGPoint) -> Void)?
    var onDrag: ((DragPhase, CGPoint, CGSize) -> Void)?
    var onScroll: ((CGPoint, CGSize) -> Void)?

    private var key: String { "\(windowID?.uuidString ?? "desk")|\(id)" }

    func body(content: Content) -> some View {
        content.background(
            GeometryReader { geo in
                let frame = geo.frame(in: .named(deskSpace))
                Color.clear
                    .onAppear { register(frame) }
                    .onChange(of: frame) { model.updateFrame(key, $0) }
                    .onDisappear { model.unregister(key) }
                    .onReceive(model.$windows) { _ in register(geo.frame(in: .named(deskSpace))) }
            }
        )
    }

    private func register(_ frame: CGRect) {
        model.register(key, HitTarget(frame: frame, layer: layer, windowID: windowID,
                                      onClick: onClick, onDoubleClick: onDoubleClick,
                                      onRightClick: onRightClick, onDrag: onDrag, onScroll: onScroll))
    }
}

extension View {
    func hit(_ id: String, layer: Int = 0,
             click: ((CGPoint) -> Void)? = nil,
             doubleClick: ((CGPoint) -> Void)? = nil,
             rightClick: ((CGPoint) -> Void)? = nil,
             drag: ((DragPhase, CGPoint, CGSize) -> Void)? = nil,
             scroll: ((CGPoint, CGSize) -> Void)? = nil) -> some View {
        modifier(HitArea(id: id, layer: layer, onClick: click, onDoubleClick: doubleClick,
                         onRightClick: rightClick, onDrag: drag, onScroll: scroll))
    }

    /// Raccourci : un simple bouton.
    func onDeskClick(_ id: String, layer: Int = 0, _ action: @escaping () -> Void) -> some View {
        hit(id, layer: layer, click: { _ in action() })
    }
}

// MARK: - Champ de texte

/// Champ de texte qui reçoit les frappes du clavier de l'iPhone ou d'un clavier Bluetooth.
struct DeskTextField: View {
    @EnvironmentObject private var model: DesktopModel
    @Environment(\.deskWindowID) private var windowID
    let id: String
    let placeholder: String
    @Binding var text: String
    var font: Font = .system(size: 14)
    var multiline = false
    var layer = 0
    var onSubmit: () -> Void = {}

    private var focusKey: String { "\(windowID?.uuidString ?? "desk")|\(id)" }
    private var focused: Bool { model.focusID == focusKey }

    var body: some View {
        HStack(alignment: multiline ? .top : .center, spacing: 0) {
            if text.isEmpty && !focused {
                Text(placeholder).foregroundColor(.secondary).lineLimit(1)
            } else {
                (Text(text) + Text(focused ? "" : ""))
                    .lineLimit(multiline ? nil : 1)
                    .truncationMode(.head)
                    .fixedSize(horizontal: false, vertical: multiline)
                if focused { Caret() }
            }
            Spacer(minLength: 0)
        }
        .font(font)
        .contentShape(Rectangle())
        .hit(id, layer: layer, click: { _ in focus() })
        .onAppear { if model.focusID == focusKey { focus() } }
    }

    func focus() {
        let binding = $text
        let submit = onSubmit
        let multi = multiline
        model.focus(focusKey, sink: ClosureSink(
            insert: { binding.wrappedValue += $0 },
            backspace: { if !binding.wrappedValue.isEmpty { binding.wrappedValue.removeLast() } },
            enter: { if multi { binding.wrappedValue += "\n" } else { submit() } }))
    }
}

/// Curseur de texte clignotant.
struct Caret: View {
    @State private var on = true
    var body: some View {
        Rectangle()
            .fill(Color.accentColor)
            .frame(width: 2, height: 17)
            .opacity(on ? 1 : 0)
            .onAppear {
                withAnimation(.easeInOut(duration: 0.5).repeatForever()) { on.toggle() }
            }
    }
}

// MARK: - Défilement

/// Zone qui défile avec deux doigts sur le pavé tactile, la molette ou les flèches.
struct DeskScroll<Content: View>: View {
    let id: String
    @ViewBuilder var content: () -> Content
    @State private var offset: CGFloat = 0
    @State private var contentHeight: CGFloat = 0

    var body: some View {
        GeometryReader { geo in
            content()
                .frame(width: geo.size.width, alignment: .topLeading)
                .background(GeometryReader { inner in
                    Color.clear
                        .onAppear { contentHeight = inner.size.height }
                        .onChange(of: inner.size.height) { contentHeight = $0 }
                })
                .offset(y: -offset)
                .frame(width: geo.size.width, height: geo.size.height, alignment: .topLeading)
                .clipped()
                .contentShape(Rectangle())
                .hit(id, layer: -1, scroll: { _, d in
                    let maxOffset = max(0, contentHeight - geo.size.height)
                    offset = min(max(0, offset + d.height), maxOffset)
                })
                .overlay(alignment: .trailing) {
                    if contentHeight > geo.size.height {
                        let ratio = geo.size.height / contentHeight
                        let barH = max(30, geo.size.height * ratio)
                        let maxOffset = max(1, contentHeight - geo.size.height)
                        Capsule()
                            .fill(Color.primary.opacity(0.25))
                            .frame(width: 5, height: barH)
                            .offset(y: (geo.size.height - barH) * (offset / maxOffset) - (geo.size.height - barH) / 2)
                            .padding(.trailing, 3)
                    }
                }
        }
    }
}

// MARK: - Bouton

struct DeskButton: View {
    let id: String
    let title: String
    var symbol: String?
    var prominent = false
    let action: () -> Void

    var body: some View {
        HStack(spacing: 6) {
            if let symbol { Image(systemName: symbol) }
            Text(title)
        }
        .font(.system(size: 13, weight: .medium))
        .padding(.horizontal, 12)
        .padding(.vertical, 6)
        .background(RoundedRectangle(cornerRadius: 7).fill(prominent ? Color.accentColor : Color.primary.opacity(0.08)))
        .foregroundColor(prominent ? .white : .primary)
        .onDeskClick(id, action)
    }
}
