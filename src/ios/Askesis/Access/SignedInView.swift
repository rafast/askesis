import SwiftUI

/// Screens of a signed-in user. The access check lives here, so the answer
/// about one account never appears to another.
struct SignedInView: View {
  var session: UserSession
  @State private var check: AccessCheck
  @Environment(\.scenePhase) private var scenePhase

  init(session: UserSession) {
    self.session = session
    _check = State(
      initialValue: AccessCheck(
        client: session.client,
        userName: { await session.userName() }
      )
    )
  }

  var body: some View {
    Group {
      switch check.state {
      case .checking:
        ProgressView("Checking your access")
          .foregroundStyle(Color(.secondaryText))
          .screenBackground()
      case .allowed(let name):
        HomeView(session: session, name: name)
      case .notAllowed:
        ContentUnavailableView {
          Text("No access")
            .mainSentence()
        } description: {
          Text("This account cannot use Askesis. Sign out to use another one.")
            .foregroundStyle(Color(.secondaryText))
        } actions: {
          SignOutButton(session: session, prominent: true)
        }
        .screenBackground()
      case .unavailable:
        NavigationStack {
          ContentUnavailableView {
            Text("Askesis did not answer")
              .mainSentence()
          } description: {
            Text("Check your connection and try again.")
              .foregroundStyle(Color(.secondaryText))
          } actions: {
            Button("Try again") {
              Task { await check.run() }
            }
            .filledButton()
          }
          .screenBackground()
          .toolbar {
            SignOutButton(session: session)
          }
        }
      }
    }
    .onChange(of: scenePhase, initial: true) { _, phase in
      if phase == .active {
        Task { await check.run() }
      }
    }
  }
}
