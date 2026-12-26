import Foundation
import Security
import Testing

@testable import Askesis

@Test func savedTokensAreReadBackReplacedAndDeleted() {
  let store = makeStore()
  defer { store.delete() }

  let first = sampleTokens(accessToken: "one")
  store.save(first)
  #expect(store.load() == first)

  let second = sampleTokens(accessToken: "two")
  store.save(second)
  #expect(store.load() == second)

  store.delete()
  #expect(store.load() == nil)
}

@Test func anotherIssuerWithTheSameServiceDoesNotSeeTheTokens() {
  let service = UUID().uuidString
  let first = KeychainTokenStore(service: service, account: "http://issuer-a.test")
  let second = KeychainTokenStore(service: service, account: "http://issuer-b.test")
  defer {
    first.delete()
    second.delete()
  }

  first.save(sampleTokens())

  #expect(first.load() == sampleTokens())
  #expect(second.load() == nil)
}

@Test func savedItemHasWhenUnlockedThisDeviceOnlyAccessibility() {
  let service = UUID().uuidString
  let account = "http://issuer.test"
  let store = KeychainTokenStore(service: service, account: account)
  defer { store.delete() }

  store.save(sampleTokens())

  let query: [String: Any] = [
    kSecClass as String: kSecClassGenericPassword,
    kSecAttrService as String: service,
    kSecAttrAccount as String: account,
    kSecReturnAttributes as String: true,
    kSecMatchLimit as String: kSecMatchLimitOne,
  ]
  var item: CFTypeRef?
  let status = SecItemCopyMatching(query as CFDictionary, &item)
  #expect(status == errSecSuccess)
  let attributes = item as? [String: Any]
  #expect(
    attributes?[kSecAttrAccessible as String] as? String
      == (kSecAttrAccessibleWhenUnlockedThisDeviceOnly as String))
}

@Test func saveCorrectsTheAccessibilityOfAnItemThatExists() {
  let service = UUID().uuidString
  let account = "http://issuer.test"
  let store = KeychainTokenStore(service: service, account: account)
  defer { store.delete() }
  let item: [String: Any] = [
    kSecClass as String: kSecClassGenericPassword,
    kSecAttrService as String: service,
    kSecAttrAccount as String: account,
  ]
  let old = item.merging([
    kSecValueData as String: Data(),
    kSecAttrAccessible as String: kSecAttrAccessibleAfterFirstUnlock,
  ]) { $1 }
  #expect(SecItemAdd(old as CFDictionary, nil) == errSecSuccess)

  store.save(sampleTokens())

  let query = item.merging([kSecReturnAttributes as String: true]) { $1 }
  var result: CFTypeRef?
  #expect(SecItemCopyMatching(query as CFDictionary, &result) == errSecSuccess)
  let attributes = result as? [String: Any]
  #expect(
    attributes?[kSecAttrAccessible as String] as? String
      == (kSecAttrAccessibleWhenUnlockedThisDeviceOnly as String))
}

private func makeStore() -> KeychainTokenStore {
  KeychainTokenStore(service: UUID().uuidString, account: "http://issuer.test")
}

private func sampleTokens(accessToken: String = "access") -> Tokens {
  Tokens(
    accessToken: accessToken,
    refreshToken: "refresh",
    idToken: "id",
    expiresAt: Date(timeIntervalSince1970: 1_800_003_600)
  )
}
