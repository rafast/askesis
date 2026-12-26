import Foundation
import Security

/// Loads, saves and deletes the tokens of one sign-in server.
protocol TokenStore: Sendable {
  func load() -> Tokens?
  func save(_ tokens: Tokens)
  func delete()
}

/// One generic-password Keychain item per issuer. Readable only while this
/// device is unlocked, and left out of backups to another device.
struct KeychainTokenStore: TokenStore {
  static let defaultService = "io.github.rafast.askesis.tokens"

  private let service: String
  private let account: String

  init(service: String = defaultService, account: String) {
    self.service = service
    self.account = account
  }

  func load() -> Tokens? {
    var query = baseQuery
    query[kSecReturnData as String] = true
    query[kSecMatchLimit as String] = kSecMatchLimitOne
    var item: CFTypeRef?
    let status = SecItemCopyMatching(query as CFDictionary, &item)
    guard status == errSecSuccess, let data = item as? Data else {
      return nil
    }
    return try? JSONDecoder().decode(Tokens.self, from: data)
  }

  func save(_ tokens: Tokens) {
    guard let data = try? JSONEncoder().encode(tokens) else {
      return
    }
    let attributes: [String: Any] = [
      kSecValueData as String: data,
      kSecAttrAccessible as String: kSecAttrAccessibleWhenUnlockedThisDeviceOnly,
    ]
    let updated = SecItemUpdate(baseQuery as CFDictionary, attributes as CFDictionary)
    if updated == errSecItemNotFound {
      var item = baseQuery
      item[kSecValueData as String] = data
      item[kSecAttrAccessible as String] = kSecAttrAccessibleWhenUnlockedThisDeviceOnly
      SecItemAdd(item as CFDictionary, nil)
    }
  }

  func delete() {
    SecItemDelete(baseQuery as CFDictionary)
  }

  private var baseQuery: [String: Any] {
    [
      kSecClass as String: kSecClassGenericPassword,
      kSecAttrService as String: service,
      kSecAttrAccount as String: account,
    ]
  }
}
