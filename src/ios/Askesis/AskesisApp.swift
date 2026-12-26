import SwiftUI

@main
struct AskesisApp: App {
  @State private var session = UserSession()

  var body: some Scene {
    WindowGroup {
      if case .signedIn = session.state {
        HomeView()
      } else {
        SignInView(session: session)
      }
    }
  }
}
