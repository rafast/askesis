import SwiftUI

struct HomeView: View {
  var session: UserSession
  var name: String?

  var body: some View {
    NavigationStack {
      List {
        if let name, !name.isEmpty {
          Section {
            ForEach(HomeArea.allCases) { area in
              areaRow(area)
            }
          } header: {
            Text("Hello, \(name).")
              .font(.title2)
              .fontDesign(.serif)
              .foregroundStyle(Color.primary)
              .textCase(nil)
          }
        } else {
          ForEach(HomeArea.allCases) { area in
            areaRow(area)
          }
        }
      }
      .navigationTitle("Askesis")
      .toolbar {
        SignOutButton(session: session)
      }
    }
  }

  private func areaRow(_ area: HomeArea) -> some View {
    VStack(alignment: .leading) {
      Text(area.name)
      Text("Coming Soon")
        .font(.subheadline)
    }
    .accessibilityElement(children: .combine)
  }
}
