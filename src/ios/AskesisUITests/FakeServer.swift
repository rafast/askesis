import Foundation
import Network

/// Pocket ID and the API, for the interface test. The first token exchange is
/// refused; later ones return invented tokens. `GET /api/me` needs the access
/// token that was given, and answers with the status the test chose.
final class FakeServer: @unchecked Sendable {
  private let listener: NWListener
  private let queue = DispatchQueue(label: "FakeServer")
  private let lock = NSLock()
  private var exchanges = 0
  private var startError: NWError?
  private var meStatusCode = 200
  private var meType = "application/json"
  private var meBody = Data(#"{"timeZone":"America/Sao_Paulo"}"#.utf8)
  private(set) var issuer = URL(string: "http://localhost")!

  init() throws {
    listener = try NWListener(using: .tcp, on: .any)
  }

  func start() throws {
    let ready = DispatchSemaphore(value: 0)
    listener.stateUpdateHandler = { [weak self] state in
      switch state {
      case .ready:
        ready.signal()
      case .failed(let error):
        self?.recordStartError(error)
        ready.signal()
      default:
        break
      }
    }
    listener.newConnectionHandler = { [weak self] connection in
      self?.accept(connection)
    }
    listener.start(queue: queue)
    ready.wait()
    if let error = recordedStartError() {
      throw error
    }
    guard let port = listener.port else {
      throw FakeServerError.noPort
    }
    issuer = URL(string: "http://localhost:\(port.rawValue)")!
  }

  func stop() {
    listener.cancel()
  }

  /// Chooses the next answer of `GET /api/me` when the token is present.
  func answerMe(status: Int, contentType: String, body: String) {
    lock.lock()
    defer { lock.unlock() }
    meStatusCode = status
    meType = contentType
    meBody = Data(body.utf8)
  }

  private func accept(_ connection: NWConnection) {
    connection.start(queue: queue)
    receive(connection, buffer: Data())
  }

  private func receive(_ connection: NWConnection, buffer: Data) {
    connection.receive(minimumIncompleteLength: 1, maximumLength: 64 * 1024) {
      [weak self] data, _, isComplete, error in
      guard let self else {
        connection.cancel()
        return
      }
      var buffer = buffer
      if let data {
        buffer.append(data)
      }
      if let request = HTTPRequest.parse(buffer) {
        self.respond(connection, to: request)
        return
      }
      if isComplete || error != nil {
        connection.cancel()
        return
      }
      self.receive(connection, buffer: buffer)
    }
  }

  private func respond(_ connection: NWConnection, to request: HTTPRequest) {
    if request.method == "GET", request.path == "/authorize" {
      let state = request.query["state"] ?? ""
      var location = URLComponents()
      location.scheme = "askesis"
      location.host = "sign-in"
      location.queryItems = [
        URLQueryItem(name: "code", value: "fake-code"),
        URLQueryItem(name: "state", value: state),
      ]
      send(
        connection,
        status: "302 Found",
        headers: ["Location": location.url?.absoluteString ?? "askesis://sign-in"],
        body: Data()
      )
      return
    }

    if request.method == "POST", request.path == "/api/oidc/token" {
      let attempt = nextExchange()
      if attempt == 1 {
        send(
          connection,
          status: "400 Bad Request",
          headers: ["Content-Type": "application/json"],
          body: Data(#"{"error":"invalid_grant"}"#.utf8)
        )
      } else {
        send(
          connection,
          status: "200 OK",
          headers: ["Content-Type": "application/json"],
          body: Data(
            #"{"access_token":"access","refresh_token":"refresh","id_token":"\#(Self.idToken)","token_type":"Bearer","expires_in":3600}"#
              .utf8)
        )
      }
      return
    }

    if request.method == "GET", request.path == "/api/me" {
      if request.headers["authorization"] != "Bearer access" {
        send(
          connection,
          status: "401 Unauthorized",
          headers: ["Content-Type": "application/problem+json"],
          body: Data(#"{"status":401}"#.utf8)
        )
        return
      }
      let answer = currentMe()
      send(
        connection,
        status: answer.status,
        headers: ["Content-Type": answer.contentType],
        body: answer.body
      )
      return
    }

    send(
      connection,
      status: "404 Not Found",
      headers: ["Content-Type": "text/plain"],
      body: Data("not found".utf8)
    )
  }

  /// `{"given_name":"Test"}` as an unsigned ID token.
  private static let idToken =
    "eyJhbGciOiJub25lIn0.eyJnaXZlbl9uYW1lIjoiVGVzdCJ9.sig"

  private func recordStartError(_ error: NWError) {
    lock.lock()
    defer { lock.unlock() }
    startError = error
  }

  private func recordedStartError() -> NWError? {
    lock.lock()
    defer { lock.unlock() }
    return startError
  }

  private func nextExchange() -> Int {
    lock.lock()
    defer { lock.unlock() }
    exchanges += 1
    return exchanges
  }

  private func currentMe() -> (status: String, contentType: String, body: Data) {
    lock.lock()
    defer { lock.unlock() }
    return (Self.reason(meStatusCode), meType, meBody)
  }

  private static func reason(_ status: Int) -> String {
    switch status {
    case 200: "200 OK"
    case 401: "401 Unauthorized"
    case 403: "403 Forbidden"
    case 500: "500 Internal Server Error"
    case 502: "502 Bad Gateway"
    default: "\(status) Status"
    }
  }

  private func send(
    _ connection: NWConnection,
    status: String,
    headers: [String: String],
    body: Data
  ) {
    var header = "HTTP/1.1 \(status)\r\n"
    for (name, value) in headers {
      header += "\(name): \(value)\r\n"
    }
    header += "Content-Length: \(body.count)\r\nConnection: close\r\n\r\n"
    var payload = Data(header.utf8)
    payload.append(body)
    connection.send(
      content: payload,
      completion: .contentProcessed { _ in
        connection.cancel()
      })
  }
}

private enum FakeServerError: Error {
  case noPort
}

private struct HTTPRequest {
  var method: String
  var path: String
  var query: [String: String]
  var headers: [String: String]

  /// Reads the method, the path, the query and the headers. The body is unused.
  static func parse(_ data: Data) -> HTTPRequest? {
    guard let text = String(data: data, encoding: .utf8),
      let headerEnd = text.range(of: "\r\n\r\n")
    else {
      return nil
    }
    let header = text[..<headerEnd.lowerBound]
    let lines = header.split(separator: "\r\n", omittingEmptySubsequences: false)
    guard let requestLine = lines.first else { return nil }
    let parts = requestLine.split(separator: " ")
    guard parts.count >= 2 else { return nil }
    let method = String(parts[0])
    let target = String(parts[1])
    let url = URL(string: "http://localhost\(target)")
    let path = url?.path ?? target
    var query: [String: String] = [:]
    for item in URLComponents(
      url: url ?? URL(string: "http://localhost")!, resolvingAgainstBaseURL: false)?
      .queryItems ?? []
    {
      if let value = item.value {
        query[item.name] = value
      }
    }
    var headers: [String: String] = [:]
    for line in lines.dropFirst() {
      guard let colon = line.firstIndex(of: ":") else { continue }
      let name = line[..<colon].trimmingCharacters(in: .whitespaces).lowercased()
      let value = line[line.index(after: colon)...].trimmingCharacters(in: .whitespaces)
      headers[name] = value
    }
    return HTTPRequest(method: method, path: path, query: query, headers: headers)
  }
}
