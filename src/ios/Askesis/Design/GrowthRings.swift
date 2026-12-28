import SwiftUI

extension EnvironmentValues {
  /// The interface tests turn the movement off with `ASKESIS_MOVEMENT`.
  @Entry var movementIsOff = false
}

/// The growth rings and the gold light, drawn in one canvas.
struct GrowthRings: View {
  /// Where the glow ends, in parts of the symbol.
  private static let glowEnd = 1.36
  /// Where the light ends, in parts of the symbol.
  private static let lightEnd = 1.2

  @State private var clock = MovementClock()
  @Environment(\.accessibilityReduceMotion) private var reduceMotion
  @Environment(\.movementIsOff) private var movementIsOff
  @Environment(\.scenePhase) private var scenePhase

  var body: some View {
    let movementOff = reduceMotion || movementIsOff
    let paused = movementOff || scenePhase != .active
    // Read the clock here. Inside the TimelineView closure alone, SwiftUI
    // does not see it start, and the symbol never appears.
    let currentClock = clock
    TimelineView(.animation(minimumInterval: 1.0 / 30.0, paused: paused)) { timeline in
      Canvas { context, size in
        draw(
          context: &context,
          size: size,
          time: currentClock.seconds(at: timeline.date),
          movementOff: movementOff
        )
      }
    }
    .aspectRatio(1, contentMode: .fit)
    .accessibilityHidden(true)
    .onChange(of: scenePhase, initial: true) { _, phase in
      // The clock may run while the light is still. If it stayed at 0
      // under Reduce Motion, turning Reduce Motion off would hide the
      // symbol until the rings were drawn again.
      let now = Date()
      if phase == .active {
        clock.run(at: now)
      } else {
        clock.pause(at: now)
      }
    }
  }

  private func draw(
    context: inout GraphicsContext,
    size: CGSize,
    time: TimeInterval,
    movementOff: Bool
  ) {
    let side = min(size.width, size.height)
    let half = (side / 2) / Self.glowEnd
    let center = CGPoint(x: size.width / 2, y: size.height / 2)
    let ringsReady = movementOff || time >= GrowthRing.drawingTime
    if ringsReady {
      let breath = movementOff ? Breath.still : Breath(at: time - GrowthRing.drawingTime)
      drawGlow(context: &context, center: center, half: half, breath: breath)
      drawLight(context: &context, center: center, half: half, breath: breath)
      for ring in GrowthRing.even {
        drawLitRing(
          context: &context, ring: ring, center: center, half: half, breath: breath)
      }
    } else {
      for ring in GrowthRing.even {
        drawGrowingRing(
          context: &context, ring: ring, center: center, half: half, time: time)
      }
    }
  }

  private func drawGlow(
    context: inout GraphicsContext,
    center: CGPoint,
    half: CGFloat,
    breath: Breath
  ) {
    let radius = Self.glowEnd * half
    var stops: [Gradient.Stop] = []
    for index in 0..<13 {
      let p = Double(index) / 12
      let fade = exp(-pow(p / 0.52, 2)) - exp(-pow(1 / 0.52, 2))
      let opacity = breath.glow * fade
      stops.append(
        Gradient.Stop(color: Color(.lightMiddle).opacity(opacity), location: p))
    }
    let rect = CGRect(
      x: center.x - radius, y: center.y - radius, width: radius * 2, height: radius * 2)
    context.fill(
      Path(ellipseIn: rect),
      with: .radialGradient(
        Gradient(stops: stops), center: center, startRadius: 0, endRadius: radius)
    )
  }

  private func drawLight(
    context: inout GraphicsContext,
    center: CGPoint,
    half: CGFloat,
    breath: Breath
  ) {
    let radius = Self.lightEnd * half
    let shift = 1 - 0.8 * breath.air
    let lightCenter = CGPoint(
      x: center.x + CGFloat(-0.064 * Double(half) * shift),
      y: center.y + CGFloat(0.051 * Double(half) * shift)
    )
    var stops: [Gradient.Stop] = []
    for index in 0..<25 {
      let d = Self.lightEnd * Double(index) / 24
      let location = Double(index) / 24
      stops.append(
        Gradient.Stop(
          color: lightColor(at: d).opacity(breath.light(d)), location: location))
    }
    let rect = CGRect(
      x: lightCenter.x - radius, y: lightCenter.y - radius, width: radius * 2,
      height: radius * 2)
    context.fill(
      Path(ellipseIn: rect),
      with: .radialGradient(
        Gradient(stops: stops), center: lightCenter, startRadius: 0, endRadius: radius)
    )
  }

  private func lightColor(at d: Double) -> Color {
    if d <= 0.45 {
      return Color(.lightCore).mix(with: Color(.lightMiddle), by: d / 0.45)
    }
    if d <= 0.95 {
      return Color(.lightMiddle).mix(with: Color(.lightEdge), by: (d - 0.45) / 0.50)
    }
    return Color(.lightEdge)
  }

  private func drawGrowingRing(
    context: inout GraphicsContext,
    ring: GrowthRing,
    center: CGPoint,
    half: CGFloat,
    time: TimeInterval
  ) {
    let fraction = ring.drawnFraction(at: time)
    guard fraction > 0 else { return }
    let path = ringPath(ring: ring, center: center, half: half)
    let drawn = path.trimmedPath(from: 0, to: fraction)
    context.stroke(
      drawn,
      with: .color(Color(.accent)),
      style: StrokeStyle(lineWidth: ring.lineWidth, lineCap: .butt, lineJoin: .round)
    )
  }

  private func drawLitRing(
    context: inout GraphicsContext,
    ring: GrowthRing,
    center: CGPoint,
    half: CGFloat,
    breath: Breath
  ) {
    let mix = min(1, 1.4 * max(breath.edge(ring.radius), 1.3 * breath.light(ring.radius)))
    let color = Color(.accent).mix(with: Color(.lightLine), by: mix)
    let path = bandPath(ring: ring, center: center, half: half, breath: breath)
    context.fill(path, with: .color(color), style: FillStyle(eoFill: true))
  }

  private func ringPath(ring: GrowthRing, center: CGPoint, half: CGFloat) -> Path {
    closedPath(from: canvasPoints(ring: ring, center: center, half: half))
  }

  private func bandPath(
    ring: GrowthRing,
    center: CGPoint,
    half: CGFloat,
    breath: Breath
  ) -> Path {
    let symbolPoints = ring.points
    let canvas = canvasPoints(ring: ring, center: center, half: half)
    var outer: [CGPoint] = []
    var inner: [CGPoint] = []
    for index in 0..<GrowthRing.pointCount {
      let previous = canvas[(index + GrowthRing.pointCount - 1) % GrowthRing.pointCount]
      let next = canvas[(index + 1) % GrowthRing.pointCount]
      let tangentX = next.x - previous.x
      let tangentY = next.y - previous.y
      let length = hypot(tangentX, tangentY)
      let normalX = length == 0 ? 0 : -tangentY / length
      let normalY = length == 0 ? 0 : tangentX / length
      let point = canvas[index]
      let outward =
        normalX * (point.x - center.x) + normalY * (point.y - center.y) >= 0 ? 1.0 : -1.0
      let symbol = symbolPoints[index]
      let distance = hypot(symbol.x, symbol.y)
      let theta = ring.angle(of: index)
      let edgeDistance =
        distance + 0.07 * sin(2 * theta + 1) + 0.05 * sin(3 * theta + 4)
      let width =
        ring.lineWidth + 3.8 * breath.edge(edgeDistance) + 0.5 * breath.light(distance)
      let halfWidth = CGFloat(width / 2)
      outer.append(
        CGPoint(
          x: point.x + CGFloat(outward) * normalX * halfWidth,
          y: point.y + CGFloat(outward) * normalY * halfWidth
        ))
      inner.append(
        CGPoint(
          x: point.x - CGFloat(outward) * normalX * halfWidth,
          y: point.y - CGFloat(outward) * normalY * halfWidth
        ))
    }
    var path = closedPath(from: outer)
    path.addPath(closedPath(from: inner))
    return path
  }

  private func closedPath(from points: [CGPoint]) -> Path {
    var path = Path()
    path.addLines(points)
    path.closeSubpath()
    return path
  }

  private func canvasPoints(ring: GrowthRing, center: CGPoint, half: CGFloat) -> [CGPoint] {
    ring.points.map { point in
      CGPoint(
        x: center.x + CGFloat(point.x) * half,
        y: center.y + CGFloat(point.y) * half
      )
    }
  }
}
