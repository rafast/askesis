import Foundation

/// Counts the seconds of the movement and leaves out the time when the app
/// was not in front.
struct MovementClock: Equatable, Sendable {
  private var accumulated: TimeInterval = 0
  private var runningSince: Date?

  /// Starts counting. A second call changes nothing.
  mutating func run(at date: Date) {
    guard runningSince == nil else { return }
    runningSince = date
  }

  /// Stops counting and keeps the seconds so far. A second call changes nothing.
  mutating func pause(at date: Date) {
    guard let runningSince else { return }
    accumulated += date.timeIntervalSince(runningSince)
    self.runningSince = nil
  }

  /// Seconds of movement at `date`. Zero before the first `run`.
  func seconds(at date: Date) -> TimeInterval {
    if let runningSince {
      return accumulated + date.timeIntervalSince(runningSince)
    }
    return accumulated
  }
}
