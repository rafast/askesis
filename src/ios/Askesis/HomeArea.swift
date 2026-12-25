enum HomeArea: String, CaseIterable, Identifiable {
  case conversation = "Conversation"
  case trainingAndRecovery = "Training and recovery"
  case goals = "Goals"
  case nutrition = "Nutrition"
  case wellbeing = "Wellbeing"

  var id: Self { self }

  var name: String { rawValue }
}
