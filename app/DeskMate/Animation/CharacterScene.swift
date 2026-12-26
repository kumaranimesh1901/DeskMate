import AppKit
import SpriteKit
import DeskMateCore

/// Draws the current sprite, its soft shadow, the speech bubble and the sleep letters.
final class CharacterScene: SKScene {
    var sheets: SpriteSheetCache?
    var onUpdate: (TimeInterval) -> Void = { _ in }
    /// Where the feet are, from the bottom left of the window.
    private(set) var feet = CGPoint(x: 100, y: 30)

    private let sprite = SKSpriteNode()
    private let shadow = SKShapeNode(ellipseOf: CGSize(width: 60, height: 9))
    private let bubble = SpeechBubbleNode(maxTextWidth: 200)
    private var pixelsToPoints: CGFloat = 0.5
    private var bodyHeight: CGFloat = 118
    private var shown: Frame?
    private var nextLetter: TimeInterval = 0
    private var clock: TimeInterval = 0

    override init(size: CGSize) {
        super.init(size: size)
        backgroundColor = .clear
        scaleMode = .resizeFill
        shadow.fillColor = NSColor.black.withAlphaComponent(0.22); shadow.strokeColor = .clear; shadow.zPosition = 0
        sprite.zPosition = 1; bubble.zPosition = 3
        for n in [shadow, sprite, bubble] as [SKNode] { addChild(n) }
    }
    @available(*, unavailable) required init?(coder: NSCoder) { fatalError("not used") }

    func configure(character: DeskCharacter, size k: Double) {
        let k = CGFloat(k)
        pixelsToPoints = 0.5 * k
        bodyHeight = CGFloat(character.height) * k
        feet = CGPoint(x: max(130, 92 * k), y: 34 * k)
        size = CGSize(width: feet.x * 2, height: (feet.y + 160 * k + 74).rounded())
        shadow.setScale(k)
        shown = nil
    }

    override func update(_ currentTime: TimeInterval) {
        clock = currentTime
        onUpdate(currentTime)
    }

    func show(_ o: Companion.Output, origin: CGPoint, screen: CGRect?, asleep: Bool) {
        if o.frame != shown, let sheet = sheets?.sheet(o.frame.clip) {
            shown = o.frame
            let i = sheet.info
            sprite.texture = sheet.frame(o.frame.index)
            sprite.xScale = 1                        // size and scale affect each other
            sprite.size = CGSize(width: CGFloat(i.width) * pixelsToPoints, height: CGFloat(i.height) * pixelsToPoints)
            sprite.anchorPoint = CGPoint(x: i.anchorX / Double(i.width), y: i.anchorY / Double(i.height))
            sprite.xScale = o.frame.mirrored ? -1 : 1
        }
        sprite.position = CGPoint(x: feet.x, y: feet.y + o.hop)
        sprite.color = NSColor(srgbRed: 1, green: 0.48, blue: 0.16, alpha: 1)
        sprite.colorBlendFactor = o.flush * 0.45
        shadow.position = CGPoint(x: feet.x, y: feet.y + 1)
        shadow.isHidden = !o.isGrounded || o.state == .perch
        shadow.alpha = 1 - min(o.hop / 60, 0.7)

        // The bubble leans inwards near a screen edge, its tail stays above the head.
        var shift: CGFloat = 0
        if let s = screen {
            let half = bubble.width / 2 + 4, x = o.position.x
            shift = max(s.minX + half - x, 0) + min(s.maxX - half - x, 0)
        }
        let seated: CGFloat = [.sit, .work, .eat, .game, .read, .perch].contains(o.state) ? 0.80 : o.state == .sleep ? 0.62 : 1
        bubble.update(o.bubble, at: CGPoint(x: feet.x, y: feet.y + bodyHeight * seated + o.hop + 4), shift: shift)

        if asleep, clock > nextLetter { nextLetter = clock + 1.6; floatLetter(left: o.frame.mirrored) }
    }

    private func floatLetter(left: Bool) {
        let z = SKLabelNode(attributedText: NSAttributedString(string: "z", attributes: [
            .font: NSFont.rounded(15, .heavy), .foregroundColor: NSColor.white, .strokeColor: NSColor(white: 0.25, alpha: 0.7), .strokeWidth: -4]))
        let side: CGFloat = left ? -1 : 1
        z.position = CGPoint(x: feet.x + side * 26, y: feet.y + bodyHeight * 0.62); z.zPosition = 2; z.alpha = 0; z.setScale(0.6)
        addChild(z)
        z.run(.sequence([.group([.moveBy(x: side * 16, y: 34, duration: 2.6), .scale(to: 1.1, duration: 2.6), .sequence([.fadeIn(withDuration: 0.5), .wait(forDuration: 1.2), .fadeOut(withDuration: 0.9)])]), .removeFromParent()]))
    }

    /// Whether a point in the window touches the character.
    func isBody(at p: CGPoint) -> Bool {
        guard let f = shown, let sheet = sheets?.sheet(f.clip) else { return false }
        let i = sheet.info
        let dx = (p.x - sprite.position.x) / pixelsToPoints * (f.mirrored ? -1 : 1), dy = (p.y - sprite.position.y) / pixelsToPoints
        return sheet.isOpaque(frame: f.index, x: Int(dx + i.anchorX), y: Int(CGFloat(i.height) - (dy + i.anchorY)))
    }
}

/// A cream pill with a small tail, like the one in the reference.
final class SpeechBubbleNode: SKNode {
    private let shape = SKShapeNode()
    private let label = SKLabelNode()
    private var text: String?
    private(set) var width: CGFloat = 0
    private var height: CGFloat = 0, shift: CGFloat = 0

    init(maxTextWidth: CGFloat) {
        super.init()
        shape.fillColor = NSColor(srgbRed: 1, green: 0.965, blue: 0.90, alpha: 1)
        shape.strokeColor = NSColor(srgbRed: 0.45, green: 0.30, blue: 0.22, alpha: 0.28); shape.lineWidth = 1
        label.verticalAlignmentMode = .center; label.horizontalAlignmentMode = .center; label.numberOfLines = 0; label.preferredMaxLayoutWidth = maxTextWidth; label.zPosition = 1
        addChild(shape); addChild(label)
        alpha = 0
    }
    @available(*, unavailable) required init?(coder: NSCoder) { fatalError("not used") }

    func update(_ new: String?, at p: CGPoint, shift s: CGFloat) {
        position = p
        if new != text {
            text = new
            removeAllActions()
            if let new {
                let style = NSMutableParagraphStyle(); style.alignment = .center
                label.attributedText = NSAttributedString(string: new, attributes: [
                    .font: NSFont.rounded(12.5, .bold), .foregroundColor: NSColor(srgbRed: 0.42, green: 0.27, blue: 0.20, alpha: 1), .paragraphStyle: style])
                let f = label.calculateAccumulatedFrame()
                width = max(f.width + 24, 44); height = f.height + 15
                shift = .infinity                    // forces a new outline
                setScale(0.6)
                run(.group([.fadeIn(withDuration: 0.12), .sequence([.scale(to: 1.06, duration: 0.13), .scale(to: 1, duration: 0.08)])]))
            } else { run(.fadeOut(withDuration: 0.2)) }
        }
        guard text != nil, abs(s - shift) > 0.5 else { return }
        shift = s
        let r = CGRect(x: -width / 2 + s, y: 8, width: width, height: height)
        let path = CGMutablePath()
        path.addRoundedRect(in: r, cornerWidth: min(height / 2, 16), cornerHeight: min(height / 2, 16))
        let t = min(max(0, r.minX + 18), r.maxX - 18)
        path.move(to: CGPoint(x: t - 6, y: 9)); path.addLine(to: CGPoint(x: t - 1, y: 0)); path.addLine(to: CGPoint(x: t + 6, y: 9)); path.closeSubpath()
        shape.path = path
        label.position = CGPoint(x: r.midX, y: r.midY)
    }
}

extension NSFont {
    static func rounded(_ size: CGFloat, _ weight: NSFont.Weight) -> NSFont {
        let f = NSFont.systemFont(ofSize: size, weight: weight)
        return f.fontDescriptor.withDesign(.rounded).flatMap { NSFont(descriptor: $0, size: size) } ?? f
    }
}
