import Synchronization

@testable import Askesis

/// A `TokenStore` in memory, for tests that must not touch the Keychain.
final class MemoryTokenStore: TokenStore {
  private let tokens = Mutex<Tokens?>(nil)

  func load() -> Tokens? {
    tokens.withLock { $0 }
  }

  func save(_ tokens: Tokens) {
    self.tokens.withLock { $0 = tokens }
  }

  func delete() {
    tokens.withLock { $0 = nil }
  }
}
