import SwiftUI
import WebKit

/// Une page web pilotée au curseur : les clics, le défilement et la frappe sont transmis à la page en JavaScript.
final class BrowserController: NSObject, ObservableObject, WKNavigationDelegate, WKUIDelegate, TextSink {
    let webView: WKWebView
    @Published var address = ""
    @Published var editingAddress: String?
    @Published var pageTitle = ""
    @Published var canGoBack = false
    @Published var canGoForward = false
    @Published var progress: Double = 0
    @Published var isLoading = false

    private var observers: [NSKeyValueObservation] = []

    /// Les sites reçoivent l'identité de Safari sur Mac et servent donc leur version ordinateur.
    static let desktopUserAgent = "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.1 Safari/605.1.15"

    init(start: String) {
        let config = WKWebViewConfiguration()
        config.allowsInlineMediaPlayback = true
        config.mediaTypesRequiringUserActionForPlayback = []
        config.defaultWebpagePreferences.preferredContentMode = .desktop
        config.websiteDataStore = .default()
        // Les sites (Instagram...) se croient sur un ordinateur : pas d'écran tactile, plateforme Mac.
        let disguise = """
        try {
          Object.defineProperty(Navigator.prototype, 'maxTouchPoints', { get: function() { return 0; } });
          Object.defineProperty(Navigator.prototype, 'platform', { get: function() { return 'MacIntel'; } });
          delete window.ontouchstart; delete Document.prototype.ontouchstart; delete HTMLElement.prototype.ontouchstart;
          window.TouchEvent = undefined;
          var mm = window.matchMedia.bind(window);
          window.matchMedia = function(q) {
            if (/pointer:\\s*coarse|hover:\\s*none/.test(q)) return mm('(max-width: 0px) and (min-width: 1px)');
            if (/pointer:\\s*fine|hover:\\s*hover/.test(q)) return mm('all');
            return mm(q);
          };
        } catch (e) {}
        """
        config.userContentController.addUserScript(WKUserScript(source: disguise, injectionTime: .atDocumentStart, forMainFrameOnly: false))
        webView = WKWebView(frame: CGRect(x: 0, y: 0, width: 1000, height: 700), configuration: config)
        webView.customUserAgent = Self.desktopUserAgent
        webView.allowsBackForwardNavigationGestures = false
        webView.scrollView.contentInsetAdjustmentBehavior = .never
        super.init()
        webView.navigationDelegate = self
        webView.uiDelegate = self
        observers = [
            webView.observe(\.title) { [weak self] wv, _ in self?.pageTitle = wv.title ?? "" },
            webView.observe(\.url) { [weak self] wv, _ in self?.address = wv.url?.absoluteString ?? "" },
            webView.observe(\.canGoBack) { [weak self] wv, _ in self?.canGoBack = wv.canGoBack },
            webView.observe(\.canGoForward) { [weak self] wv, _ in self?.canGoForward = wv.canGoForward },
            webView.observe(\.estimatedProgress) { [weak self] wv, _ in self?.progress = wv.estimatedProgress },
            webView.observe(\.isLoading) { [weak self] wv, _ in self?.isLoading = wv.isLoading },
        ]
        go(start)
    }

    func tearDown() {
        observers.removeAll()
        webView.stopLoading()
        webView.loadHTMLString("", baseURL: nil)
    }

    // MARK: Navigation

    func go(_ input: String) {
        let text = input.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !text.isEmpty else { return }
        let url: URL?
        if text.hasPrefix("http://") || text.hasPrefix("https://") {
            url = URL(string: text)
        } else if text.contains("."), !text.contains(" ") {
            url = URL(string: "https://" + text)
        } else {
            var c = URLComponents(string: "https://www.google.com/search")!
            c.queryItems = [URLQueryItem(name: "q", value: text)]
            url = c.url
        }
        if let url { webView.load(URLRequest(url: url)) }
        editingAddress = nil
    }

    func back() { webView.goBack() }
    func forward() { webView.goForward() }
    func reload() {
        if isLoading { webView.stopLoading() } else { webView.reload() }
    }

    // MARK: Curseur → page

    func click(at p: CGPoint, double: Bool = false) {
        let js = """
        (function(x, y, dbl) {
          var e = document.elementFromPoint(x, y);
          if (!e) return;
          var o = {bubbles: true, cancelable: true, view: window, clientX: x, clientY: y, button: 0};
          ['pointerdown','mousedown','pointerup','mouseup'].forEach(function(t) {
            var ev = t.indexOf('pointer') === 0 ? new PointerEvent(t, Object.assign({pointerType: 'mouse', isPrimary: true}, o)) : new MouseEvent(t, o);
            e.dispatchEvent(ev);
          });
          var f = e.closest('input,textarea,select,[contenteditable=""],[contenteditable="true"]');
          if (f && f.focus) f.focus();
          e.click();
          if (dbl) e.dispatchEvent(new MouseEvent('dblclick', o));
        })(\(p.x), \(p.y), \(double));
        """
        webView.evaluateJavaScript(js)
    }

    func scroll(at p: CGPoint, by d: CGSize) {
        let js = """
        (function(x, y, dx, dy) {
          var e = document.elementFromPoint(x, y);
          while (e && e !== document.body && e !== document.documentElement) {
            var s = getComputedStyle(e);
            if ((/(auto|scroll|overlay)/.test(s.overflowY) && e.scrollHeight > e.clientHeight + 1) ||
                (/(auto|scroll|overlay)/.test(s.overflowX) && e.scrollWidth > e.clientWidth + 1)) {
              var beforeY = e.scrollTop, beforeX = e.scrollLeft;
              e.scrollBy(dx, dy);
              if (e.scrollTop !== beforeY || e.scrollLeft !== beforeX) return;
            }
            e = e.parentElement;
          }
          window.scrollBy(dx, dy);
        })(\(p.x), \(p.y), \(d.width), \(d.height));
        """
        webView.evaluateJavaScript(js)
    }

    // MARK: Clavier → page

    func insert(_ text: String) {
        guard let data = try? JSONEncoder().encode(text), let json = String(data: data, encoding: .utf8) else { return }
        webView.evaluateJavaScript("document.execCommand('insertText', false, \(json));")
    }

    func backspace() {
        webView.evaluateJavaScript("document.execCommand('delete', false);")
    }

    func enter() {
        let js = """
        (function() {
          var e = document.activeElement || document.body;
          var o = {key: 'Enter', code: 'Enter', keyCode: 13, which: 13, bubbles: true, cancelable: true};
          var ok = e.dispatchEvent(new KeyboardEvent('keydown', o));
          e.dispatchEvent(new KeyboardEvent('keypress', o));
          e.dispatchEvent(new KeyboardEvent('keyup', o));
          if (!ok) return;
          if (e.tagName === 'TEXTAREA' || e.isContentEditable) { document.execCommand('insertLineBreak'); return; }
          if (e.form) { e.form.requestSubmit ? e.form.requestSubmit() : e.form.submit(); }
        })();
        """
        webView.evaluateJavaScript(js)
    }

    // MARK: Délégués

    /// Les liens qui ouvrent un nouvel onglet s'ouvrent dans la même fenêtre.
    func webView(_ webView: WKWebView, createWebViewWith configuration: WKWebViewConfiguration,
                 for navigationAction: WKNavigationAction, windowFeatures: WKWindowFeatures) -> WKWebView? {
        if navigationAction.targetFrame == nil { webView.load(navigationAction.request) }
        return nil
    }
}

/// Affiche la vue web (elle n'existe qu'une fois et passe d'un écran à l'autre).
struct WebViewHost: UIViewRepresentable {
    let webView: WKWebView
    func makeUIView(context: Context) -> UIView {
        let container = UIView()
        container.backgroundColor = .white
        attach(to: container)
        return container
    }
    func updateUIView(_ container: UIView, context: Context) {
        if webView.superview !== container { attach(to: container) }
    }
    private func attach(to container: UIView) {
        webView.removeFromSuperview()
        webView.frame = container.bounds
        webView.autoresizingMask = [.flexibleWidth, .flexibleHeight]
        container.addSubview(webView)
    }
}

struct BrowserView: View {
    @EnvironmentObject private var model: DesktopModel
    @ObservedObject var controller: BrowserController
    let windowID: UUID

    var body: some View {
        VStack(spacing: 0) {
            toolbar
            ZStack(alignment: .top) {
                WebViewHost(webView: controller.webView)
                    .hit("web", layer: 0,
                         click: { p in
                             controller.click(at: p)
                             model.focus("\(windowID.uuidString)|web", sink: controller)
                         },
                         doubleClick: { p in controller.click(at: p, double: true) },
                         rightClick: { _ in
                             model.contextMenu = ContextMenu(origin: model.cursor, items: [
                                 .init(title: "Précédent", symbol: "chevron.left") { controller.back() },
                                 .init(title: "Recharger", symbol: "arrow.clockwise") { controller.reload() },
                                 .init(title: "Nouvelle fenêtre", symbol: "plus.square.on.square") { model.open(.browser) },
                             ])
                         },
                         scroll: { p, d in controller.scroll(at: p, by: d) })
                if controller.isLoading {
                    GeometryReader { g in
                        Rectangle().fill(Color.accentColor)
                            .frame(width: g.size.width * controller.progress, height: 2)
                    }
                    .frame(height: 2)
                }
            }
        }
        .onChange(of: controller.pageTitle) { title in
            guard !title.isEmpty, let i = model.windows.firstIndex(where: { $0.id == windowID }) else { return }
            // les raccourcis du dock gardent leur nom
            if !WebShortcut.all.contains(where: { $0.name == model.windows[i].title }) {
                model.windows[i].title = title
            }
        }
    }

    private var addressBinding: Binding<String> {
        Binding(get: { controller.editingAddress ?? "" },
                set: { controller.editingAddress = $0 })
    }

    private var toolbar: some View {
        HStack(spacing: 8) {
            ToolIcon(id: "back", symbol: "chevron.left", enabled: controller.canGoBack) { controller.back() }
            ToolIcon(id: "fwd", symbol: "chevron.right", enabled: controller.canGoForward) { controller.forward() }
            ToolIcon(id: "reload", symbol: controller.isLoading ? "xmark" : "arrow.clockwise") { controller.reload() }

            HStack(spacing: 6) {
                Image(systemName: controller.address.hasPrefix("https") ? "lock.fill" : "globe")
                    .font(.system(size: 11))
                    .foregroundColor(.secondary)
                if controller.editingAddress != nil {
                    DeskTextField(id: "address", placeholder: "Rechercher ou saisir une adresse", text: addressBinding,
                                  font: .system(size: 13), layer: 2) {
                        controller.go(controller.editingAddress ?? "")
                        model.unfocusText()
                    }
                } else {
                    Text(displayAddress)
                        .font(.system(size: 13))
                        .foregroundColor(.primary.opacity(0.8))
                        .lineLimit(1)
                    Spacer(minLength: 0)
                }
            }
            .padding(.horizontal, 10)
            .frame(height: 30)
            .background(RoundedRectangle(cornerRadius: 8).fill(Color.black.opacity(0.06)))
            .contentShape(Rectangle())
            .hit("address-box", layer: 1, click: { _ in
                controller.editingAddress = ""
                model.focus("\(windowID.uuidString)|address", sink: ClosureSink(
                    insert: { controller.editingAddress = (controller.editingAddress ?? "") + $0 },
                    backspace: { if controller.editingAddress?.isEmpty == false { controller.editingAddress?.removeLast() } },
                    enter: {
                        controller.go(controller.editingAddress ?? "")
                        model.unfocusText()
                    }))
            })

            ToolIcon(id: "home", symbol: "house") { controller.go("https://www.google.com") }
        }
        .padding(.horizontal, 10)
        .frame(height: 44)
        .background(Color(white: 0.97))
        .overlay(Rectangle().fill(Color.black.opacity(0.07)).frame(height: 1), alignment: .bottom)
        .onChange(of: model.focusID) { id in
            if id != "\(windowID.uuidString)|address" { controller.editingAddress = nil }
        }
    }

    private var displayAddress: String {
        guard let url = URL(string: controller.address), let host = url.host else { return controller.address }
        return host.hasPrefix("www.") ? String(host.dropFirst(4)) : host
    }
}

struct ToolIcon: View {
    let id: String
    let symbol: String
    var enabled = true
    let action: () -> Void

    var body: some View {
        Image(systemName: symbol)
            .font(.system(size: 14, weight: .medium))
            .foregroundColor(enabled ? .primary.opacity(0.75) : .secondary.opacity(0.4))
            .frame(width: 30, height: 30)
            .contentShape(Rectangle())
            .onDeskClick(id, layer: 1) { if enabled { action() } }
    }
}
