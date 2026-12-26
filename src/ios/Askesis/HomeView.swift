import SwiftUI

struct HomeView: View {
  var session: UserSession

  var body: some View {
    NavigationStack {
      List(HomeArea.allCases) { area in
        VStack(alignment: .leading) {
          Text(area.name)
          Text("Coming Soon")
            .font(.subheadline)
        }
        .accessibilityElement(children: .combine)
      }
      .navigationTitle("Askesis")
      .toolbar {
        Button("Sign out", systemImage: "rectangle.portrait.and.arrow.right") {
          Task { await session.signOut() }
        }
      }
    }
  }
}
