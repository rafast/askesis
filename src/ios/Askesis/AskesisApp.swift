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
          Color(.background)
            .ignoresSafeArea()
        case .signedIn:
          SignedInView(session: session)
        case .signedOut, .signingIn:
          SignInView(session: session)
        }
      }
      .preferredColorScheme(testAppearance)
      .environment(\.movementIsOff, movementIsOff)
      .onChange(of: scenePhase, initial: true) { _, phase in
        if phase == .active {
          Task { await session.resume() }
        }
      }
    }
  }

  /// The interface tests ask for dark or light with `ASKESIS_APPEARANCE`.
  /// On the iPhone the app follows the system.
  private var testAppearance: ColorScheme? {
    #if targetEnvironment(simulator)
      switch ProcessInfo.processInfo.environment["ASKESIS_APPEARANCE"] {
      case "dark":
        return .dark
      case "light":
        return .light
      default:
        return nil
      }
    #else
      return nil
    #endif
  }

  /// The interface tests turn the movement off with `ASKESIS_MOVEMENT`.
  /// On the iPhone the rings and the light always move, unless Reduce Motion
  /// is on.
  private var movementIsOff: Bool {
    #if targetEnvironment(simulator)
      ProcessInfo.processInfo.environment["ASKESIS_MOVEMENT"] == "off"
    #else
      false
    #endif
  }
}
