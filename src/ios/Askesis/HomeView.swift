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
              .mainSentence()
              .padding(.bottom, 8)
              .textCase(nil)
          }
        } else {
          ForEach(HomeArea.allCases) { area in
            areaRow(area)
          }
        }
      }
      .scrollContentBackground(.hidden)
      .screenBackground()
      .navigationTitle("Askesis")
      .navigationBarTitleDisplayMode(.inline)
      .toolbar {
        SignOutButton(session: session)
      }
    }
  }

  private func areaRow(_ area: HomeArea) -> some View {
    VStack(alignment: .leading) {
      Text(area.name)
        .foregroundStyle(Color(.text))
      Text("Coming Soon")
        .font(.subheadline)
        .foregroundStyle(Color(.secondaryText))
    }
    .listRowBackground(Color(.card))
    .accessibilityElement(children: .combine)
  }
}
