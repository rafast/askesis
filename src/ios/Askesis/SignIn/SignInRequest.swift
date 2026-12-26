import CryptoKit
import Foundation

/// One authorization-code attempt with PKCE.
struct SignInRequest: Equatable, Sendable {
  static let clientID = "askesis-ios"
  static let redirectURI = "askesis://sign-in"
  static let scope = "openid profile offline_access"

  let server: Server
  let state: String
  let codeVerifier: String

  init(server: Server = .current) {
    self.server = server
    self.state = Self.randomToken()
    self.codeVerifier = Self.randomToken()
  }

  init(server: Server, state: String, codeVerifier: String) {
    self.server = server
    self.state = state
    self.codeVerifier = codeVerifier
  }

  var codeChallenge: String {
    Self.challenge(for: codeVerifier)
  }

  var authorizationURL: URL {
    var components = URLComponents()
    components.scheme = server.issuer.scheme
    components.host = server.issuer.host
    components.port = server.issuer.port
    components.path = "/authorize"
    components.queryItems = [
      URLQueryItem(name: "response_type", value: "code"),
      URLQueryItem(name: "client_id", value: Self.clientID),
      URLQueryItem(name: "redirect_uri", value: Self.redirectURI),
      URLQueryItem(name: "scope", value: Self.scope),
      URLQueryItem(name: "resource", value: server.audience),
      URLQueryItem(name: "state", value: state),
      URLQueryItem(name: "code_challenge", value: codeChallenge),
      URLQueryItem(name: "code_challenge_method", value: "S256"),
    ]
    return components.url!
  }

  /// Reads the callback. The state is checked first, then the code.
  func authorizationCode(from callback: URL) -> String? {
    let items =
      URLComponents(url: callback, resolvingAgainstBaseURL: false)?.queryItems ?? []
    func value(_ name: String) -> String? {
      items.first { $0.name == name }?.value
    }
    guard value("state") == state else {
      return nil
    }
    guard let code = value("code"), !code.isEmpty else {
      return nil
    }
    return code
  }

  func tokenRequest(code: String) -> URLRequest {
    var request = URLRequest(url: tokenURL)
    request.httpMethod = "POST"
    request.setValue(
      "application/x-www-form-urlencoded", forHTTPHeaderField: "Content-Type")
    let fields = [
      ("grant_type", "authorization_code"),
      ("client_id", Self.clientID),
      ("redirect_uri", Self.redirectURI),
      ("code", code),
      ("code_verifier", codeVerifier),
    ]
    let body = fields.map { "\($0.0)=\(Self.formEncode($0.1))" }.joined(separator: "&")
    request.httpBody = Data(body.utf8)
    return request
  }

  private var tokenURL: URL {
    var components = URLComponents()
    components.scheme = server.issuer.scheme
    components.host = server.issuer.host
    components.port = server.issuer.port
    components.path = "/api/oidc/token"
    return components.url!
  }

  static func challenge(for verifier: String) -> String {
    Data(SHA256.hash(data: Data(verifier.utf8))).base64URLEncodedString()
  }

  /// Encodes a form value. `+` becomes `%2B`, because a raw `+` is a space.
  static func formEncode(_ value: String) -> String {
    var allowed = CharacterSet.alphanumerics
    allowed.insert(charactersIn: "-._~")
    return value.addingPercentEncoding(withAllowedCharacters: allowed) ?? ""
  }

  static func randomToken() -> String {
    var bytes = [UInt8](repeating: 0, count: 32)
    for index in bytes.indices {
      bytes[index] = UInt8.random(in: .min ... .max)
    }
    return Data(bytes).base64URLEncodedString()
  }
}

extension Data {
  fileprivate func base64URLEncodedString() -> String {
    base64EncodedString()
      .replacingOccurrences(of: "+", with: "-")
      .replacingOccurrences(of: "/", with: "_")
      .replacingOccurrences(of: "=", with: "")
  }
}
