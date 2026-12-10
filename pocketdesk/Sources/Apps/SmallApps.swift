import SwiftUI
import Photos

// MARK: - Notes

struct Note: Identifiable, Codable, Equatable {
    var id = UUID()
    var text: String
    var date: Date

    var title: String {
        let first = text.split(separator: "\n", omittingEmptySubsequences: true).first.map(String.init) ?? ""
        return first.isEmpty ? "Nouvelle note" : first
    }
}

final class NotesStore: ObservableObject {
    @Published var notes: [Note] = [] { didSet { save() } }
    @Published var selected: UUID?

    private let url = FileManager.default.urls(for: .documentDirectory, in: .userDomainMask)[0].appendingPathComponent("notes.json")

    init() {
        if let data = try? Data(contentsOf: url), let list = try? JSONDecoder().decode([Note].self, from: data) {
            notes = list
        }
        if notes.isEmpty {
            notes = [Note(text: "Bienvenue sur PocketDesk\nClique ici et tape avec le clavier de l'iPhone ou un clavier Bluetooth.", date: Date())]
        }
        selected = notes.first?.id
    }

    func create() {
        let n = Note(text: "", date: Date())
        notes.insert(n, at: 0)
        selected = n.id
    }

    func delete(_ id: UUID) {
        notes.removeAll { $0.id == id }
        selected = notes.first?.id
    }

    func binding(for id: UUID) -> Binding<String> {
        Binding(get: { self.notes.first { $0.id == id }?.text ?? "" },
                set: { value in
                    guard let i = self.notes.firstIndex(where: { $0.id == id }) else { return }
                    self.notes[i].text = value
                    self.notes[i].date = Date()
                })
    }

    private func save() {
        if let data = try? JSONEncoder().encode(notes) { try? data.write(to: url, options: .atomic) }
    }
}

struct NotesView: View {
    @ObservedObject var store: NotesStore

    var body: some View {
        HStack(spacing: 0) {
            VStack(spacing: 0) {
                HStack {
                    Text("Notes").font(.system(size: 15, weight: .bold))
                    Spacer()
                    ToolIcon(id: "new-note", symbol: "square.and.pencil") { store.create() }
                }
                .padding(.horizontal, 12)
                .frame(height: 44)
                DeskScroll(id: "notes-list") {
                    VStack(spacing: 2) {
                        ForEach(store.notes) { note in
                            VStack(alignment: .leading, spacing: 3) {
                                Text(note.title).font(.system(size: 13, weight: .semibold)).lineLimit(1)
                                Text(note.date.formatted(date: .abbreviated, time: .shortened))
                                    .font(.system(size: 11)).foregroundColor(.secondary)
                            }
                            .frame(maxWidth: .infinity, alignment: .leading)
                            .padding(.horizontal, 10)
                            .padding(.vertical, 8)
                            .background(RoundedRectangle(cornerRadius: 8)
                                .fill(store.selected == note.id ? Color(red: 0.98, green: 0.84, blue: 0.35).opacity(0.55) : .clear))
                            .onDeskClick("note-\(note.id)") { store.selected = note.id }
                        }
                    }
                    .padding(.horizontal, 8)
                }
            }
            .frame(width: 220)
            .background(Color(white: 0.96))

            Rectangle().fill(Color.black.opacity(0.08)).frame(width: 1)

            if let id = store.selected, store.notes.contains(where: { $0.id == id }) {
                VStack(alignment: .leading, spacing: 0) {
                    HStack {
                        Spacer()
                        ToolIcon(id: "del-note", symbol: "trash") { store.delete(id) }
                    }
                    .padding(.horizontal, 10)
                    .frame(height: 40)
                    DeskScroll(id: "note-editor-scroll") {
                        DeskTextField(id: "note-\(id)-editor", placeholder: "Écrire…", text: store.binding(for: id),
                                      font: .system(size: 15), multiline: true)
                            .frame(minHeight: 300, alignment: .topLeading)
                            .padding(.horizontal, 22)
                    }
                }
            } else {
                Text("Aucune note").foregroundColor(.secondary).frame(maxWidth: .infinity, maxHeight: .infinity)
            }
        }
    }
}

// MARK: - Calculatrice

struct CalculatorView: View {
    @State private var display = "0"
    @State private var stored: Double?
    @State private var op: String?
    @State private var fresh = true

    private let rows: [[String]] = [["C", "±", "%", "÷"], ["7", "8", "9", "×"], ["4", "5", "6", "−"], ["1", "2", "3", "+"], ["0", ",", "="]]

    var body: some View {
        VStack(spacing: 8) {
            Text(display)
                .font(.system(size: 44, weight: .light, design: .rounded))
                .lineLimit(1)
                .minimumScaleFactor(0.4)
                .frame(maxWidth: .infinity, alignment: .trailing)
                .padding(.horizontal, 8)
                .foregroundColor(.white)
            ForEach(rows, id: \.self) { row in
                HStack(spacing: 8) {
                    ForEach(row, id: \.self) { key in
                        Text(key)
                            .font(.system(size: 22, weight: .medium))
                            .foregroundColor(.white)
                            .frame(maxWidth: key == "0" ? .infinity : nil)
                            .frame(width: key == "0" ? nil : 56, height: 52)
                            .background(Capsule().fill(color(key)))
                            .onDeskClick("calc-\(key)") { press(key) }
                    }
                }
            }
        }
        .padding(12)
        .frame(maxWidth: .infinity, maxHeight: .infinity)
        .background(Color(white: 0.12))
    }

    private func color(_ k: String) -> Color {
        if ["÷", "×", "−", "+", "="].contains(k) { return Color.orange }
        if ["C", "±", "%"].contains(k) { return Color(white: 0.4) }
        return Color(white: 0.24)
    }

    private var value: Double { Double(display.replacingOccurrences(of: ",", with: ".")) ?? 0 }

    private func show(_ v: Double) {
        if v.isNaN || v.isInfinite { display = "Erreur"; return }
        let s = v == v.rounded() && abs(v) < 1e15 ? String(Int64(v)) : String(format: "%.10g", v)
        display = s.replacingOccurrences(of: ".", with: ",")
    }

    private func press(_ k: String) {
        switch k {
        case "0"..."9":
            display = fresh || display == "0" ? k : display + k
            fresh = false
        case ",":
            if fresh { display = "0,"; fresh = false } else if !display.contains(",") { display += "," }
        case "C": display = "0"; stored = nil; op = nil; fresh = true
        case "±": show(-value)
        case "%": show(value / 100)
        case "=": compute(); op = nil; fresh = true
        default:
            if op != nil && !fresh { compute() } else { stored = value }
            op = k; fresh = true
        }
    }

    private func compute() {
        guard let a = stored, let op else { stored = value; return }
        let b = value
        let r: Double
        switch op {
        case "+": r = a + b
        case "−": r = a - b
        case "×": r = a * b
        case "÷": r = a / b
        default: r = b
        }
        show(r)
        stored = r
    }
}

// MARK: - Calendrier

struct MonthGrid: View {
    let month: Date
    private let cal: Calendar = {
        var c = Calendar(identifier: .gregorian)
        c.locale = Locale(identifier: "fr_FR")
        c.firstWeekday = 2
        return c
    }()

    var body: some View {
        let days = makeDays()
        let cols = Array(repeating: GridItem(.flexible(), spacing: 4), count: 7)
        VStack(spacing: 8) {
            LazyVGrid(columns: cols, spacing: 4) {
                ForEach(["L", "M", "M", "J", "V", "S", "D"].indices, id: \.self) { i in
                    Text(["L", "M", "M", "J", "V", "S", "D"][i]).font(.system(size: 11, weight: .semibold)).foregroundColor(.secondary)
                }
                ForEach(days.indices, id: \.self) { i in
                    if let d = days[i] {
                        let today = cal.isDateInToday(d)
                        Text("\(cal.component(.day, from: d))")
                            .font(.system(size: 13, weight: today ? .bold : .regular))
                            .foregroundColor(today ? .white : .primary)
                            .frame(width: 30, height: 30)
                            .background(Circle().fill(today ? Color.red : .clear))
                    } else {
                        Color.clear.frame(height: 30)
                    }
                }
            }
        }
    }

    private func makeDays() -> [Date?] {
        guard let start = cal.date(from: cal.dateComponents([.year, .month], from: month)),
              let range = cal.range(of: .day, in: .month, for: start) else { return [] }
        let weekday = cal.component(.weekday, from: start)
        let lead = (weekday - cal.firstWeekday + 7) % 7
        var days: [Date?] = Array(repeating: nil, count: lead)
        for d in range { days.append(cal.date(byAdding: .day, value: d - 1, to: start)) }
        return days
    }
}

struct CalendarView: View {
    @State private var month = Date()

    var body: some View {
        VStack(spacing: 14) {
            HStack {
                Text(month.formatted(.dateTime.month(.wide).year()).capitalized)
                    .font(.system(size: 18, weight: .bold))
                Spacer()
                ToolIcon(id: "cal-prev", symbol: "chevron.left") { shift(-1) }
                ToolIcon(id: "cal-today", symbol: "circle.fill") { month = Date() }
                ToolIcon(id: "cal-next", symbol: "chevron.right") { shift(1) }
            }
            MonthGrid(month: month)
            Spacer()
        }
        .padding(18)
    }

    private func shift(_ n: Int) {
        month = Calendar.current.date(byAdding: .month, value: n, to: month) ?? month
    }
}

struct CalendarPopover: View {
    @EnvironmentObject private var model: DesktopModel
    var body: some View {
        VStack(alignment: .leading, spacing: 10) {
            Text(Date().formatted(.dateTime.weekday(.wide).day().month(.wide)).capitalized)
                .font(.system(size: 16, weight: .bold))
            MonthGrid(month: Date())
        }
        .padding(16)
        .frame(width: 290)
        .background(RoundedRectangle(cornerRadius: 14).fill(.regularMaterial))
        .shadow(color: .black.opacity(0.25), radius: 16, y: 6)
        .hit("calendar-popover", layer: Layer.popover)
        .offset(x: model.desktopSize.width - 300, y: DesktopModel.menuBarHeight + 6)
    }
}

// MARK: - Photos

final class PhotoLibrary: ObservableObject {
    @Published var status: PHAuthorizationStatus = PHPhotoLibrary.authorizationStatus(for: .readWrite)
    @Published var assets: [PHAsset] = []
    @Published var thumbs: [String: UIImage] = [:]
    @Published var large: UIImage?
    private let manager = PHCachingImageManager()

    func load() {
        if status == .notDetermined {
            PHPhotoLibrary.requestAuthorization(for: .readWrite) { s in
                DispatchQueue.main.async { self.status = s; self.fetch() }
            }
        } else {
            fetch()
        }
    }

    private func fetch() {
        guard status == .authorized || status == .limited else { return }
        let opts = PHFetchOptions()
        opts.sortDescriptors = [NSSortDescriptor(key: "creationDate", ascending: false)]
        opts.fetchLimit = 400
        let result = PHAsset.fetchAssets(with: .image, options: opts)
        var list: [PHAsset] = []
        result.enumerateObjects { a, _, _ in list.append(a) }
        assets = list
    }

    func thumb(_ a: PHAsset) {
        guard thumbs[a.localIdentifier] == nil else { return }
        let o = PHImageRequestOptions()
        o.deliveryMode = .opportunistic
        o.isNetworkAccessAllowed = true
        manager.requestImage(for: a, targetSize: CGSize(width: 300, height: 300), contentMode: .aspectFill, options: o) { img, _ in
            if let img { DispatchQueue.main.async { self.thumbs[a.localIdentifier] = img } }
        }
    }

    func open(_ a: PHAsset) {
        let o = PHImageRequestOptions()
        o.deliveryMode = .highQualityFormat
        o.isNetworkAccessAllowed = true
        manager.requestImage(for: a, targetSize: CGSize(width: 2400, height: 2400), contentMode: .aspectFit, options: o) { img, _ in
            if let img { DispatchQueue.main.async { self.large = img } }
        }
    }
}

struct PhotosView: View {
    @ObservedObject var library: PhotoLibrary

    var body: some View {
        Group {
            if let img = library.large {
                ZStack(alignment: .topLeading) {
                    Color.black
                    Image(uiImage: img).resizable().scaledToFit().frame(maxWidth: .infinity, maxHeight: .infinity)
                    DeskButton(id: "photo-back", title: "Toutes les photos", symbol: "chevron.left") { library.large = nil }
                        .padding(12)
                }
                .hit("photo-large", click: { _ in library.large = nil })
            } else if library.status == .authorized || library.status == .limited {
                DeskScroll(id: "photo-grid") {
                    LazyVGrid(columns: [GridItem(.adaptive(minimum: 130), spacing: 4)], spacing: 4) {
                        ForEach(library.assets, id: \.localIdentifier) { a in
                            Color(white: 0.92)
                                .aspectRatio(1, contentMode: .fit)
                                .overlay(Group {
                                    if let t = library.thumbs[a.localIdentifier] {
                                        Image(uiImage: t).resizable().scaledToFill()
                                    }
                                })
                                .clipped()
                                .onAppear { library.thumb(a) }
                                .onDeskClick("photo-\(a.localIdentifier)") { library.open(a) }
                        }
                    }
                    .padding(4)
                }
            } else {
                VStack(spacing: 12) {
                    Image(systemName: "photo.on.rectangle.angled").font(.system(size: 40)).foregroundColor(.secondary)
                    Text(library.status == .notDetermined
                         ? "Autorise l'accès aux photos sur l'écran de l'iPhone."
                         : "Accès aux photos refusé. Active-le dans Réglages › PocketDesk › Photos.")
                        .foregroundColor(.secondary)
                        .multilineTextAlignment(.center)
                }
                .frame(maxWidth: .infinity, maxHeight: .infinity)
            }
        }
        .onAppear { library.load() }
    }
}

// MARK: - Réglages

struct SettingsView: View {
    @EnvironmentObject private var model: DesktopModel
    private let speeds: [(name: String, value: Double)] = [("Lente", 0.6), ("Normale", 1.0), ("Rapide", 1.5), ("Très rapide", 2.2)]

    var body: some View {
        DeskScroll(id: "settings") {
            VStack(alignment: .leading, spacing: 26) {
                section("Fond d'écran") {
                    HStack(spacing: 12) {
                        ForEach(Wallpaper.allCases) { w in
                            VStack(spacing: 6) {
                                RoundedRectangle(cornerRadius: 10)
                                    .fill(LinearGradient(colors: w.colors, startPoint: .topLeading, endPoint: .bottomTrailing))
                                    .frame(width: 80, height: 52)
                                    .overlay(RoundedRectangle(cornerRadius: 10)
                                        .stroke(model.wallpaper == w ? Color.accentColor : .clear, lineWidth: 3))
                                Text(w.name).font(.system(size: 12))
                            }
                            .onDeskClick("wp-\(w.rawValue)") { withAnimation(.easeInOut(duration: 0.5)) { model.wallpaper = w } }
                        }
                    }
                }
                section("Vitesse du curseur") {
                    HStack(spacing: 8) {
                        ForEach(Array(speeds.enumerated()), id: \.offset) { _, item in
                            DeskButton(id: "speed-\(item.name)", title: item.name, prominent: abs(model.cursorSpeed - item.value) < 0.01) {
                                model.cursorSpeed = item.value
                            }
                        }
                    }
                }
                section("Défilement") {
                    HStack(spacing: 8) {
                        DeskButton(id: "scroll-nat", title: "Naturel", prominent: model.naturalScroll) { model.naturalScroll = true }
                        DeskButton(id: "scroll-cls", title: "Classique", prominent: !model.naturalScroll) { model.naturalScroll = false }
                    }
                }
                section("À propos") {
                    Text("PocketDesk transforme ton iPhone en ordinateur : branche-le à un écran ou une télé (câble USB-C / HDMI ou AirPlay), l'écran de l'iPhone devient pavé tactile et clavier.")
                        .font(.system(size: 13))
                        .foregroundColor(.secondary)
                        .fixedSize(horizontal: false, vertical: true)
                }
            }
            .padding(24)
        }
    }

    private func section<C: View>(_ title: String, @ViewBuilder _ content: () -> C) -> some View {
        VStack(alignment: .leading, spacing: 10) {
            Text(title).font(.system(size: 15, weight: .bold))
            content()
        }
    }
}
