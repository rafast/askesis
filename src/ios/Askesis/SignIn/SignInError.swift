/// Why a sign-in attempt stopped. The cases carry no code, state, token or
/// answer from the server.
enum SignInError: Error, Equatable, Sendable {
  case unreachable
  case rejected

  var message: String {
    switch self {
    case .unreachable:
      "Could not reach the sign-in server. Check your connection and try again."
    case .rejected:
      "Sign-in failed. Try again."
    }
  }
}
