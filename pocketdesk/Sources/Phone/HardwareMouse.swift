import GameController
import UIKit

/// Souris Bluetooth ou USB : déplace le curseur du bureau, clic gauche / droit et molette.
final class HardwareMouse {
    static let shared = HardwareMouse()
    private var leftDown = false

    func start() {
        NotificationCenter.default.addObserver(forName: .GCMouseDidConnect, object: nil, queue: .main) { [weak self] note in
            if let mouse = note.object as? GCMouse { self?.attach(mouse) }
        }
        GCMouse.mice().forEach(attach)
    }

    private func attach(_ mouse: GCMouse) {
        guard let input = mouse.mouseInput else { return }
        let model = DesktopModel.shared
        input.mouseMovedHandler = { _, dx, dy in
            DispatchQueue.main.async { model.moveCursor(dx: CGFloat(dx) * CGFloat(model.cursorSpeed), dy: CGFloat(-dy) * CGFloat(model.cursorSpeed)) }
        }
        input.leftButton.pressedChangedHandler = { [weak self] _, _, pressed in
            DispatchQueue.main.async {
                guard let self else { return }
                if pressed && !self.leftDown { self.leftDown = true; model.mouseDown() }
                if !pressed && self.leftDown { self.leftDown = false; model.mouseUp() }
            }
        }
        input.rightButton?.pressedChangedHandler = { _, _, pressed in
            if pressed { DispatchQueue.main.async { model.rightClick() } }
        }
        input.scroll.valueChangedHandler = { _, x, y in
            DispatchQueue.main.async { model.scroll(dx: CGFloat(-x) * 12, dy: CGFloat(-y) * 12) }
        }
    }
}
