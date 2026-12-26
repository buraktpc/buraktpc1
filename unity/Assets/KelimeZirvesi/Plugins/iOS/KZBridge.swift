// iPhone side of CommercePanel and CloudPanel. Speaks the same small text protocol as
// Commerce.java and CloudSave.java: C# calls a method by name and polls for "kind|value" events.
import Foundation
import GoogleMobileAds
import StoreKit
import UIKit
import UserMessagingPlatform

private final class Events {
    private let lock = NSLock()
    private var items: [String] = []
    func add(_ event: String) { lock.lock(); items.append(event); lock.unlock() }
    func next() -> String? {
        lock.lock(); defer { lock.unlock() }
        return items.isEmpty ? nil : items.removeFirst()
    }
    func clear() { lock.lock(); items.removeAll(); lock.unlock() }
}

private let commerceEvents = Events()
private let cloudEvents = Events()

private func infoValue(_ key: String) -> String { Bundle.main.object(forInfoDictionaryKey: key) as? String ?? "" }

@MainActor
private func topController() -> UIViewController? {
    let windows = UIApplication.shared.connectedScenes.compactMap { $0 as? UIWindowScene }.flatMap { $0.windows }
    var top = (windows.first { $0.isKeyWindow } ?? windows.first)?.rootViewController
    while let next = top?.presentedViewController { top = next }
    return top
}

// MARK: - Shop

@MainActor
private final class Commerce: NSObject, FullScreenContentDelegate {
    static let shared = Commerce()
    private static let ids = ["kz_gems_25", "kz_gems_75", "kz_gems_200"]
    private var products: [String: Product] = [:]
    private var waiting: [String: StoreKit.Transaction] = [:]   // paid, but not yet saved by the game
    private var updates: Task<Void, Never>?
    private var ad: RewardedAd?
    private var showing = false, buying = false, adsStarted = false, consentUpdated = false

    private func status(_ value: String) { commerceEvents.add("status|" + value) }

    func open() {
        commerceEvents.clear()
        waiting.removeAll()                 // the reloaded game asks for unfinished purchases again
        if infoValue("KZTestAds") == "1" { commerceEvents.add("test") }
        if updates == nil {
            updates = Task {
                for await result in StoreKit.Transaction.updates { self.handle(result) }
            }
        }
        refresh()
    }

    func refresh() { Task { await restore(); await query() } }

    private func restore() async {
        for await result in StoreKit.Transaction.unfinished { handle(result) }
    }

    private func query() async {
        guard let list = try? await Product.products(for: Self.ids) else { return }
        products.removeAll()
        commerceEvents.add("reset")
        for product in list {
            products[product.id] = product
            commerceEvents.add("price|\(product.id)|\(product.displayPrice)")
        }
    }

    func buy(_ id: String) {
        guard let product = products[id], !buying, !showing else { return }
        buying = true
        Task {
            defer { buying = false }
            do {
                switch try await product.purchase() {
                case .success(let result): handle(result)
                case .pending: status("pending")
                case .userCancelled: status("cancel")
                @unknown default: status("failed")
                }
            } catch { status("failed") }
        }
    }

    /// Only purchases whose Apple signature checks out reach the game.
    private func handle(_ result: VerificationResult<StoreKit.Transaction>) {
        guard case .verified(let transaction) = result else { status("failed"); return }
        guard Self.ids.contains(transaction.productID) else { return }
        if transaction.revocationDate != nil { Task { await transaction.finish() }; return }
        let receipt = "apple-\(transaction.id)"
        if waiting[receipt] != nil { return }
        waiting[receipt] = transaction
        commerceEvents.add("purchase|\(transaction.productID)|\(receipt)|\(transaction.purchasedQuantity)")
    }

    /// The game has written the diamonds to its save: Apple may now forget the purchase.
    func finish(_ receipt: String, saved: Bool) {
        guard let transaction = waiting.removeValue(forKey: receipt) else { return }
        if saved { Task { await transaction.finish() } } else { status("failed") }
    }

    // MARK: Rewarded video

    func watch() {
        if showing || buying { return }
        guard let controller = topController() else { finishAd("unavailable"); return }
        showing = true
        status("loading")
        if consentUpdated && ConsentInformation.shared.canRequestAds { load(); return }
        ConsentInformation.shared.requestConsentInfoUpdate(with: RequestParameters()) { error in
            Task { @MainActor in
                if error != nil { self.finishAd("unavailable"); return }
                self.consentUpdated = true
                self.privacyState()
                do {
                    try await ConsentForm.loadAndPresentIfRequired(from: controller)
                    self.privacyState()
                    if ConsentInformation.shared.canRequestAds { self.load() } else { self.finishAd("unavailable") }
                } catch { self.finishAd("unavailable") }
            }
        }
    }

    private func privacyState() {
        commerceEvents.add(ConsentInformation.shared.privacyOptionsRequirementStatus == .required ? "privacy|1" : "privacy|0")
    }

    func privacy() {
        guard !showing, !buying, let controller = topController() else { return }
        Task {
            do { try await ConsentForm.presentPrivacyOptionsForm(from: controller) } catch { status("unavailable") }
            privacyState()
        }
    }

    private func finishAd(_ state: String) {
        showing = false
        ad = nil
        commerceEvents.add("closed")
        if !state.isEmpty { status(state) }
    }

    private func load() {
        if !adsStarted { adsStarted = true; MobileAds.shared.start() }
        Task {
            do {
                let loaded = try await RewardedAd.load(with: infoValue("KZRewardedUnit"), request: Request())
                guard UIApplication.shared.applicationState == .active, let controller = topController() else {
                    finishAd("unavailable"); return
                }
                ad = loaded
                loaded.fullScreenContentDelegate = self
                let receipt = UUID().uuidString
                loaded.present(from: controller) { commerceEvents.add("reward|" + receipt) }
            } catch { finishAd("unavailable") }
        }
    }

    func adDidDismissFullScreenContent(_ ad: FullScreenPresentingAd) { finishAd("") }
    func ad(_ ad: FullScreenPresentingAd, didFailToPresentFullScreenContentWithError error: Error) { finishAd("unavailable") }
}

// MARK: - Cloud save

/// One saved game in the player's own iCloud key-value store (limit 1 MB, the save is a few KB).
@MainActor
private final class CloudSave {
    static let shared = CloudSave()
    private static let key = "save", firstWait: TimeInterval = 8
    private let store = NSUbiquitousKeyValueStore.default
    private var seen = ""            // cloud content this phone already knows
    private var synced = false       // iCloud has answered, or had long enough to answer
    private var listening = false

    private var signedIn: Bool { FileManager.default.ubiquityIdentityToken != nil }

    func open() {
        cloudEvents.clear()
        seen = ""
        if !listening {
            listening = true
            NotificationCenter.default.addObserver(forName: NSUbiquitousKeyValueStore.didChangeExternallyNotification,
                                                   object: store, queue: .main) { note in
                let reason = note.userInfo?[NSUbiquitousKeyValueStoreChangeReasonKey] as? Int
                MainActor.assumeIsolated { CloudSave.shared.changed(reason) }
            }
        }
        store.synchronize()
        check()
    }

    func check() { cloudEvents.add(signedIn ? "auth|1" : "auth|0") }
    /// iOS has no sign-in window for iCloud; the player turns it on in Settings and tries again.
    func signIn() { cloudEvents.add(signedIn ? "auth|1" : "auth|failed") }

    private func changed(_ reason: Int?) {
        if reason == NSUbiquitousKeyValueStoreQuotaViolationChange { cloudEvents.add("error"); return }
        synced = true
        if reason == NSUbiquitousKeyValueStoreAccountChange { seen = ""; check() }
        let cloud = store.string(forKey: Self.key) ?? ""
        if cloud != seen { report(cloud) }
    }

    private func report(_ cloud: String) {
        seen = cloud
        cloudEvents.add("data|" + cloud)
    }

    /// Right after an install the store is empty until iCloud answers, so an empty first read waits a little.
    func load() {
        store.synchronize()
        let cloud = store.string(forKey: Self.key) ?? ""
        if synced || !cloud.isEmpty { synced = true; report(cloud); return }
        Task {
            try? await Task.sleep(nanoseconds: UInt64(Self.firstWait * 1_000_000_000))
            if synced { return }     // the change notification has reported it already
            synced = true
            report(store.string(forKey: Self.key) ?? "")
        }
    }

    /// Writes only over content this phone has seen; anything newer is reported as "data" instead.
    func save(_ data: String) {
        guard signedIn else { cloudEvents.add("auth|0"); cloudEvents.add("error"); return }
        let cloud = store.string(forKey: Self.key) ?? ""
        if cloud != seen { report(cloud); return }
        store.set(data, forKey: Self.key)
        store.synchronize()
        seen = data
        cloudEvents.add("saved")
    }
}

// MARK: - Called from C# (AppleBridge.cs), always on Unity's main thread

@_cdecl("kz_call")
public func kzCall(_ service: UnsafePointer<CChar>, _ method: UnsafePointer<CChar>, _ a: UnsafePointer<CChar>, _ b: UnsafePointer<CChar>) {
    let name = String(cString: service) + "." + String(cString: method)
    let first = String(cString: a), second = String(cString: b)
    DispatchQueue.main.async {
        MainActor.assumeIsolated {
            switch name {
            case "commerce.open": Commerce.shared.open()
            case "commerce.refresh": Commerce.shared.refresh()
            case "commerce.watch": Commerce.shared.watch()
            case "commerce.privacy": Commerce.shared.privacy()
            case "commerce.buy": Commerce.shared.buy(first)
            case "commerce.finish": Commerce.shared.finish(first, saved: second == "1")
            case "cloud.open": CloudSave.shared.open()
            case "cloud.check": CloudSave.shared.check()
            case "cloud.signIn": CloudSave.shared.signIn()
            case "cloud.load": CloudSave.shared.load()
            case "cloud.save": CloudSave.shared.save(first)
            default: NSLog("KZBridge: unknown call %@", name)
            }
        }
    }
}

/// Next event, or NULL. The copy is freed by the C# marshaller.
@_cdecl("kz_poll")
public func kzPoll(_ service: UnsafePointer<CChar>) -> UnsafeMutablePointer<CChar>? {
    let events = String(cString: service) == "cloud" ? cloudEvents : commerceEvents
    return events.next().flatMap { strdup($0) }
}
