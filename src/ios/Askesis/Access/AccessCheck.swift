import Foundation
import HTTPTypes
import OpenAPIRuntime

/// Asks the API whether the signed-in account may enter, and keeps the answer.
@MainActor
@Observable
final class AccessCheck {
  enum State: Equatable {
    case checking
    case allowed(name: String?)
    case notAllowed
    case unavailable
  }

  private(set) var state: State = .checking

  private let client: Client
  private let userName: () async -> String?
  private var running = false

  init(client: Client, userName: @escaping () async -> String?) {
    self.client = client
    self.userName = userName
  }

  /// Asks `GET /api/me`. A later check keeps the home screen until the answer
  /// arrives. A second call while the first is running does nothing.
  func run() async {
    if running {
      return
    }
    running = true
    defer { running = false }

    let stayOnHome: Bool
    if case .allowed = state {
      stayOnHome = true
    } else {
      stayOnHome = false
      state = .checking
    }

    let next = await ask()
    if stayOnHome, next == .unavailable {
      return
    }
    state = next
  }

  private func ask() async -> State {
    do {
      switch try await client.getMe() {
      case .ok:
        return .allowed(name: await userName())
      case .undocumented(let statusCode, let payload):
        if statusCode == 403, isAPIProblem(payload) {
          return .notAllowed
        }
        return .unavailable
      }
    } catch {
      return .unavailable
    }
  }

  /// Only a `403` of the API means this account cannot enter. Cloudflare can
  /// also answer `403`, with a web page.
  private func isAPIProblem(_ payload: UndocumentedPayload) -> Bool {
    guard let contentType = payload.headerFields[.contentType] else {
      return false
    }
    let mediaType =
      contentType.split(separator: ";", maxSplits: 1).first?
      .trimmingCharacters(in: .whitespacesAndNewlines)
      .lowercased() ?? ""
    return mediaType == "application/problem+json"
  }
}
