import Foundation
import Testing

@testable import Askesis

@Test func secondsAreZeroBeforeTheFirstRun() {
  let clock = MovementClock()
  let start = Date(timeIntervalSince1970: 1_000)
  #expect(clock.seconds(at: start) == 0)
  #expect(clock.seconds(at: start.addingTimeInterval(5)) == 0)
}

@Test func timeInTheBackgroundIsNotCounted() {
  var clock = MovementClock()
  let start = Date(timeIntervalSince1970: 1_000)
  clock.run(at: start)
  #expect(clock.seconds(at: start.addingTimeInterval(2)) == 2)
  clock.pause(at: start.addingTimeInterval(2))
  #expect(clock.seconds(at: start.addingTimeInterval(10)) == 2)
  clock.run(at: start.addingTimeInterval(10))
  #expect(clock.seconds(at: start.addingTimeInterval(13)) == 5)
}

@Test func aSecondRunOrPauseChangesNothing() {
  var clock = MovementClock()
  let start = Date(timeIntervalSince1970: 1_000)
  clock.run(at: start)
  clock.run(at: start.addingTimeInterval(4))
  #expect(clock.seconds(at: start.addingTimeInterval(4)) == 4)
  clock.pause(at: start.addingTimeInterval(4))
  clock.pause(at: start.addingTimeInterval(9))
  #expect(clock.seconds(at: start.addingTimeInterval(9)) == 4)
}
