import SwiftUI
import UIKit

@main
final class AppDelegate: UIResponder, UIApplicationDelegate {
    func application(_ application: UIApplication,
                     didFinishLaunchingWithOptions launchOptions: [UIApplication.LaunchOptionsKey: Any]? = nil) -> Bool {
        HardwareMouse.shared.start()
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
