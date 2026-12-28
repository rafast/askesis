import Foundation
import Testing

@testable import Askesis

@Test func airFollowsTheBreath() {
  let expected: [(TimeInterval, Double)] = [
    (0, 0), (2, 0.5), (4, 1), (6, 1), (9, 0.5), (12, 0), (14, 0), (18, 1),
  ]
  for (time, air) in expected {
    #expect(Breath(at: time).air == air)
  }
}

@Test func theLightSwellsInTheTwoHolds() {
  #expect(Breath(at: 2).swell == 0)
  #expect(Breath(at: 5).swell > 0)
  #expect(Breath(at: 9).swell == 0)
  #expect(Breath(at: 13).swell > 0)
  #expect(Breath(at: 5).swell == Breath(at: 13).swell)
}

@Test func theLightAppearsSoftly() {
  #expect(Breath(at: 0).strength == 0)
  #expect(Breath(at: 0.6).strength == 0.5)
  #expect(Breath(at: 1.2).strength == 1)
  #expect(Breath(at: 0).light(0) == 0)
  #expect(Breath(at: 1.2).light(0) > 0)
}

@Test func theLightIsAlwaysStrongestAtTheCenter() {
  var time: TimeInterval = 0
  while time <= 20 {
    let breath = Breath(at: time)
    let center = breath.light(0)
    var distance = 0.05
    while distance <= 1.22 {
      #expect(breath.light(distance) <= center)
      distance += 0.05
    }
    time += 1.0 / 30.0
  }
}

@Test func theLightIsZeroAtOnePointTwoTwo() {
  var time: TimeInterval = 0
  while time <= 20 {
    #expect(Breath(at: time).light(1.22) == 0)
    time += 1.0 / 30.0
  }
}

@Test func theLightNeverJumpsBetweenTwoFrames() {
  var previous = Breath(at: 0)
  var time = 1 / 30.0
  while time <= 20 {
    let current = Breath(at: time)
    #expect(abs(current.air - previous.air) < 0.05)
    #expect(abs(current.swell - previous.swell) < 0.08)
    #expect(abs(current.glow - previous.glow) < 0.05)
    #expect(abs(current.light(0) - previous.light(0)) < 0.08)
    #expect(abs(current.light(0.6) - previous.light(0.6)) < 0.08)
    previous = current
    time += 1.0 / 30.0
  }
}

@Test func stillLightHasTheApprovedValues() {
  #expect(Breath.still.air == 0.6)
  #expect(Breath.still.strength == 1)
  #expect(Breath.still.swell == 0)
}
