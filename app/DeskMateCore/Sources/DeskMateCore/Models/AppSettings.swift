import Foundation

public struct AppSettings: Codable, Equatable, Sendable {
    public var activeCharacterID = "kai"
    // Behaviour
    public var randomActivities = true
    public var cursorInteraction = true
    public var sitOnWindows = true
    public var movementSpeed = 1.0          // 0.5...2
    public var idleDuration = 8.0           // seconds between activities, 2...60
    public var activityFrequency = 1.0      // 0.25...3
    /// How attractive walks, runs and window seats are, compared with staying in place.
    public var movementFrequency = 1.0      // 0...3
    /// How attractive dancing, waving and other activities in one place are.
    public var animationFrequency = 1.0     // 0...3
    /// How easily the cursor gets attention.
    public var interactionSensitivity = 1.0 // 0.25...3
    // Look and sound
    public var alwaysOnTop = true
    public var characterSize = 1.0          // 0.6...2
    public var characterOpacity = 1.0       // 0.3...1
    public var soundEnabled = false
    public var speechBubbles = true
    // Session
    public var paused = false
    public var hidden = false
    // Updates
    public var checkForUpdates = true
    // Character creation. API keys are not stored here, they live in the Keychain.
    public var useClaudeAnalysis = false
    public var claudeModel = "claude-opus-5-6"
    public var usePortraitGeneration = false
    public var portraitBaseURL = "https://api.openai.com/v1"
    public var portraitModel = "gpt-image-2.6-sunburst"

    public init() {}

    /// Missing or damaged values fall back to the default, so old settings files keep working.
    public init(from decoder: Decoder) throws {
        let c = try decoder.container(keyedBy: CodingKeys.self)
        func get<T: Decodable>(_ k: CodingKeys, _ d: T) -> T { (try? c.decodeIfPresent(T.self, forKey: k)) ?? d }
        func num(_ k: CodingKeys, _ d: Double, _ r: ClosedRange<Double>) -> Double { min(max(get(k, d), r.lowerBound), r.upperBound) }
        let d = AppSettings()
        activeCharacterID = get(.activeCharacterID, d.activeCharacterID)
        randomActivities = get(.randomActivities, d.randomActivities)
        cursorInteraction = get(.cursorInteraction, d.cursorInteraction)
        sitOnWindows = get(.sitOnWindows, d.sitOnWindows)
        movementSpeed = num(.movementSpeed, d.movementSpeed, 0.5...2)
        idleDuration = num(.idleDuration, d.idleDuration, 2...60)
        activityFrequency = num(.activityFrequency, d.activityFrequency, 0.25...3)
        movementFrequency = num(.movementFrequency, d.movementFrequency, 0...3)
        animationFrequency = num(.animationFrequency, d.animationFrequency, 0...3)
        interactionSensitivity = num(.interactionSensitivity, d.interactionSensitivity, 0.25...3)
        alwaysOnTop = get(.alwaysOnTop, d.alwaysOnTop)
        characterSize = num(.characterSize, d.characterSize, 0.6...2)
        characterOpacity = num(.characterOpacity, d.characterOpacity, 0.3...1)
        soundEnabled = get(.soundEnabled, d.soundEnabled)
        speechBubbles = get(.speechBubbles, d.speechBubbles)
        paused = get(.paused, d.paused)
        hidden = get(.hidden, d.hidden)
        checkForUpdates = get(.checkForUpdates, d.checkForUpdates)
        useClaudeAnalysis = get(.useClaudeAnalysis, d.useClaudeAnalysis)
        claudeModel = get(.claudeModel, d.claudeModel)
        usePortraitGeneration = get(.usePortraitGeneration, d.usePortraitGeneration)
        portraitBaseURL = get(.portraitBaseURL, d.portraitBaseURL)
        portraitModel = get(.portraitModel, d.portraitModel)
    }
}
