import Testing

@testable import Askesis

@Test func homeAreasAreTheFiveInOrder() {
  #expect(
    HomeArea.allCases.map(\.name) == [
      "Conversation",
      "Training and recovery",
      "Goals",
      "Nutrition",
      "Wellbeing",
    ])
}
