import Foundation
import OpenAPIRuntime
import OpenAPIURLSession

extension Client {
  /// Creates a client for the given server. The OpenAPI document only names localhost.
  init(server: URL, transport: any ClientTransport = URLSessionTransport()) {
    self.init(
      serverURL: server,
      configuration: Configuration(dateTranscoder: OptionalISO8601DateTranscoder()),
      transport: transport
    )
  }
}
