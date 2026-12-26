import Foundation
import HTTPTypes
import OpenAPIRuntime

/// Adds the access token to every API request, and retries one `401`.
struct BearerToken: ClientMiddleware {
  var accessToken: @Sendable (_ refused: String?) async throws -> String

  func intercept(
    _ request: HTTPRequest,
    body: HTTPBody?,
    baseURL: URL,
    operationID: String,
    next: @Sendable (HTTPRequest, HTTPBody?, URL) async throws -> (HTTPResponse, HTTPBody?)
  ) async throws -> (HTTPResponse, HTTPBody?) {
    let token = try await accessToken(nil)
    var authorized = request
    authorized.headerFields[.authorization] = "Bearer \(token)"
    let (response, responseBody) = try await next(authorized, body, baseURL)
    guard response.status == .unauthorized else {
      return (response, responseBody)
    }
    if body?.iterationBehavior == .single {
      return (response, responseBody)
    }
    if let responseBody {
      for try await _ in responseBody {}
    }
    let renewed = try await accessToken(token)
    var retry = request
    retry.headerFields[.authorization] = "Bearer \(renewed)"
    return try await next(retry, body, baseURL)
  }
}
