@testable import Askesis

/// A `TokenStore` in memory, for tests that must not touch the Keychain.
final class MemoryTokenStore: TokenStore, @unchecked Sendable {
  private var tokens: Tokens?

  func load() -> Tokens? {
    tokens
  }

  func save(_ tokens: Tokens) {
    self.tokens = tokens
  }

  func delete() {
    tokens = nil
  }
}
