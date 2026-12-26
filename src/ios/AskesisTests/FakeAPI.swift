import Foundation
import HTTPTypes
import OpenAPIRuntime
import Synchronization

@testable import Askesis

/// Records API calls and returns the answers the test chose. No network.
final class FakeAPI: ClientTransport, Sendable {
  struct Call: Sendable {
    var authorization: String?
    var operationID: String
  }

  private struct State {
    var calls: [Call] = []
    var answers: [Answer] = []
    var hold: Hold?
  }

  enum Answer: Sendable {
    case json(String)
    case status(Int, contentType: String, body: String)
    case failure
  }

  private let state = Mutex(State())

  var calls: [Call] {
    state.withLock { $0.calls }
  }

  func enqueue(_ answer: Answer) {
    state.withLock { $0.answers.append(answer) }
  }

  func holdNext() -> Hold {
    let hold = Hold()
    state.withLock { $0.hold = hold }
    return hold
  }

  func send(
    _ request: HTTPRequest,
    body: HTTPBody?,
    baseURL: URL,
    operationID: String
  ) async throws -> (HTTPResponse, HTTPBody?) {
    let hold = state.withLock { current -> Hold? in
      current.calls.append(
        Call(
          authorization: request.headerFields[.authorization],
          operationID: operationID
        )
      )
      return current.hold
    }
    if let hold {
      await hold.enterAndWait()
      try Task.checkCancellation()
    }
    let answer = state.withLock { current -> Answer in
      if current.answers.isEmpty {
        return .failure
      }
      return current.answers.removeFirst()
    }
    switch answer {
    case .json(let json):
      var response = HTTPResponse(status: .ok)
      response.headerFields[.contentType] = "application/json"
      return (response, HTTPBody(json))
    case .status(let code, let contentType, let body):
      var response = HTTPResponse(status: .init(code: code))
      response.headerFields[.contentType] = contentType
      return (response, HTTPBody(body))
    case .failure:
      throw URLError(.notConnectedToInternet)
    }
  }
}

func makeClient(_ api: FakeAPI, token: BearerToken? = nil) -> Client {
  Client(
    server: URL(string: "http://localhost")!,
    transport: api,
    middlewares: token.map { [$0] } ?? []
  )
}
