import SwiftUI

@main
struct AskesisApp: App {
  @State private var session: UserSession = {
    let server = Server.current
    return UserSession(
      server: server,
      store: KeychainTokenStore(account: server.issuer.absoluteString)
    )
  }()
  @Environment(\.scenePhase) private var scenePhase

  var body: some Scene {
    WindowGroup {
      Group {
        switch session.state {
        case .restoring:
          Color.clear
        case .signedIn:
          SignedInView(session: session)
        case .signedOut, .signingIn:
          SignInView(session: session)
        }
      }
      .onChange(of: scenePhase, initial: true) { _, phase in
        if phase == .active {
          Task { await session.resume() }
        }
      }
    }
  }
}
