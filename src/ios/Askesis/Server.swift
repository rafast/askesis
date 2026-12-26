import Foundation

/// Addresses of the API and of Pocket ID. The simulator talks to the local
/// services; the iPhone talks to production.
struct Server: Equatable, Sendable {
  var api: URL
  var issuer: URL
  var audience: String

  static let production = Server(
    api: URL(string: "https://askesis-api.rafatelles.dev")!,
    issuer: URL(string: "https://id.rafatelles.dev")!,
    audience: "https://askesis-api.rafatelles.dev"
  )

  #if targetEnvironment(simulator)
    static let local = Server(
      api: URL(string: "http://localhost:5080")!,
      issuer: URL(string: "http://localhost:1411")!,
      audience: "https://api.askesis.test"
    )

    /// The interface test replaces the issuer with `ASKESIS_ISSUER`.
    static var current: Server {
      var server = local
      if let raw = ProcessInfo.processInfo.environment["ASKESIS_ISSUER"],
        let issuer = URL(string: raw),
        !raw.isEmpty
      {
        server.issuer = issuer
      }
      return server
    }
  #else
    static var current: Server { production }
  #endif
}
