import SwiftUI
import UIKit

@main
final class AppDelegate: UIResponder, UIApplicationDelegate {
    func application(_ application: UIApplication,
                     didFinishLaunchingWithOptions launchOptions: [UIApplication.LaunchOptionsKey: Any]? = nil) -> Bool {
        HardwareMouse.shared.start()
        if ProcessInfo.processInfo.arguments.contains("--demo") { DemoScript.run() }
        return true
    }

    /// L'écran de l'iPhone et l'écran externe ont chacun leur scène.
    func application(_ application: UIApplication, configurationForConnecting session: UISceneSession,
                     options: UIScene.ConnectionOptions) -> UISceneConfiguration {
        if session.role == .windowApplication {
            let c = UISceneConfiguration(name: "Phone", sessionRole: session.role)
            c.delegateClass = PhoneSceneDelegate.self
            return c
        }
        let c = UISceneConfiguration(name: "External", sessionRole: session.role)
        c.delegateClass = ExternalSceneDelegate.self
        return c
    }
}

/// Écran de l'iPhone : pavé tactile quand un écran est branché, sinon bureau de démonstration.
final class PhoneSceneDelegate: UIResponder, UIWindowSceneDelegate {
    var window: UIWindow?

    func scene(_ scene: UIScene, willConnectTo session: UISceneSession, options connectionOptions: UIScene.ConnectionOptions) {
        guard let ws = scene as? UIWindowScene else { return }
        let w = UIWindow(windowScene: ws)
        w.rootViewController = UIHostingController(rootView: PhoneRootView().environmentObject(DesktopModel.shared))
        w.makeKeyAndVisible()
        window = w
    }
}

/// Écran externe (câble USB-C / HDMI ou AirPlay) : le bureau.
final class ExternalSceneDelegate: UIResponder, UIWindowSceneDelegate {
    var window: UIWindow?

    func scene(_ scene: UIScene, willConnectTo session: UISceneSession, options connectionOptions: UIScene.ConnectionOptions) {
        guard let ws = scene as? UIWindowScene else { return }
        let w = UIWindow(windowScene: ws)
        let model = DesktopModel.shared
        model.screenConnected(size: ws.coordinateSpace.bounds.size)
        let host = UIHostingController(rootView: DesktopView().environmentObject(model).ignoresSafeArea())
        host.view.backgroundColor = .black
        w.rootViewController = host
        w.isHidden = false
        window = w
    }

    func windowScene(_ windowScene: UIWindowScene, didUpdate previousCoordinateSpace: UICoordinateSpace,
                     interfaceOrientation previousInterfaceOrientation: UIInterfaceOrientation,
                     traitCollection previousTraitCollection: UITraitCollection) {
        DesktopModel.shared.screenConnected(size: windowScene.coordinateSpace.bounds.size)
    }

    func sceneDidDisconnect(_ scene: UIScene) {
        DesktopModel.shared.screenDisconnected()
        window = nil
    }
}

/// Scénario de démonstration (captures d'écran automatiques).
enum DemoScript {
    static func run() {
        let m = DesktopModel.shared
        if ProcessInfo.processInfo.arguments.contains("--clicktest") { clickTest(); return }
        DispatchQueue.main.asyncAfter(deadline: .now() + 1) {
            let web = m.open(.browser, url: "https://www.youtube.com", title: "YouTube")
            m.setFrame(web, CGRect(x: 40, y: 50, width: 760, height: 520))
            let notes = m.open(.notes)
            m.setFrame(notes, CGRect(x: 640, y: 130, width: 560, height: 380))
            m.open(.calculator)
            m.setCursor(CGPoint(x: 900, y: 300))
        }
        if ProcessInfo.processInfo.arguments.contains("--launcher") {
            DispatchQueue.main.asyncAfter(deadline: .now() + 2) { m.toggleLauncher() }
        }
    }

    /// Simule le curseur : clics sur le dock, sur les touches de la calculatrice, puis glisser une fenêtre.
    static func clickTest() {
        let m = DesktopModel.shared
        var steps: [() -> Void] = []
        func clickOn(_ key: String) {
            steps.append {
                guard let p = m.targetCenter(key) else { print("TEST introuvable: \(key)"); return }
                m.setCursor(p); m.click()
            }
        }
        clickOn("|dock-web-instagram")
        clickOn("|dock-calculator")
        for k in ["calc-7", "calc-+", "calc-8", "calc-="] { clickOn("|" + k) }
        steps.append {
            guard let w = m.windows.first(where: { $0.app == .calculator }) else { return }
            m.setCursor(CGPoint(x: w.frame.midX, y: w.frame.minY + 15))
            m.mouseDown()
        }
        for i in 1...10 { steps.append { m.moveCursor(dx: -40, dy: i % 2 == 0 ? 10 : 8) } }
        steps.append { m.mouseUp() }
        for (i, step) in steps.enumerated() {
            DispatchQueue.main.asyncAfter(deadline: .now() + 6 + Double(i) * 0.6, execute: step)
        }
    }
}
