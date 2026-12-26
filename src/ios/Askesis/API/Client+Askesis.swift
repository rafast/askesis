import Foundation
import OpenAPIRuntime
import OpenAPIURLSession

extension URLSessionTransport {
  /// Ephemeral session: answers of the API never land on disk. A request
  /// that gets no answer ends after 15 seconds.
  static let withoutCache: URLSessionTransport = {
    let session = URLSessionConfiguration.ephemeral
    session.timeoutIntervalForRequest = 15
    session.urlCache = nil
    session.requestCachePolicy = .reloadIgnoringLocalCacheData
    return URLSessionTransport(
      configuration: .init(session: URLSession(configuration: session))
    )
  }()
}

extension Client {
  /// Creates a client for the given server. The OpenAPI document only names localhost.
  init(
    server: URL,
    transport: any ClientTransport = URLSessionTransport.withoutCache,
    middlewares: [any ClientMiddleware] = []
  ) {
    self.init(
      serverURL: server,
      configuration: Configuration(dateTranscoder: OptionalISO8601DateTranscoder()),
      transport: transport,
      middlewares: middlewares
    )
  }
}
