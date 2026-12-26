import Foundation
import Network

/// A small Pocket ID stand-in for the interface test. The first token exchange
/// is refused; later ones return invented tokens.
final class FakePocketID: @unchecked Sendable {
  private let listener: NWListener
  private let queue = DispatchQueue(label: "FakePocketID")
  private let lock = NSLock()
  private var exchanges = 0
  private var startError: NWError?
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
      throw FakePocketIDError.noPort
    }
    issuer = URL(string: "http://localhost:\(port.rawValue)")!
  }

  func stop() {
    listener.cancel()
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
            #"{"access_token":"access","refresh_token":"refresh","id_token":"id","token_type":"Bearer"}"#
              .utf8)
        )
      }
      return
    }

    send(
      connection,
      status: "404 Not Found",
      headers: ["Content-Type": "text/plain"],
      body: Data("not found".utf8)
    )
  }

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

private enum FakePocketIDError: Error {
  case noPort
}

private struct HTTPRequest {
  var method: String
  var path: String
  var query: [String: String]

  static func parse(_ data: Data) -> HTTPRequest? {
    guard let text = String(data: data, encoding: .utf8),
      let headerEnd = text.range(of: "\r\n\r\n")
    else {
      return nil
    }
    let header = String(text[..<headerEnd.lowerBound])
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

    var contentLength = 0
    for line in lines.dropFirst() {
      let pieces = line.split(separator: ":", maxSplits: 1)
      if pieces.count == 2,
        pieces[0].trimmingCharacters(in: .whitespaces).lowercased() == "content-length"
      {
        contentLength = Int(pieces[1].trimmingCharacters(in: .whitespaces)) ?? 0
      }
    }
    let bodyStart = text.distance(from: text.startIndex, to: headerEnd.upperBound)
    let bodyCount = data.count - bodyStart
    if bodyCount < contentLength {
      return nil
    }
    return HTTPRequest(method: method, path: path, query: query)
  }
}
