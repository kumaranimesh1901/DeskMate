using System.Text.Json;

namespace DeskMate.Core;

public sealed record AppSettings
{
    public string ActiveCharacterID { get; init; } = "kai";
    // Behaviour
    public bool RandomActivities { get; init; } = true;
    public bool CursorInteraction { get; init; } = true;
    public bool SitOnWindows { get; init; } = true;
    public double MovementSpeed { get; init; } = 1;            // 0.5 to 2
    public double IdleDuration { get; init; } = 8;             // seconds between activities, 2 to 60
    public double ActivityFrequency { get; init; } = 1;        // 0.25 to 3
    /// <summary>How attractive walks, runs and window seats are, compared with staying in place. 0 to 3.</summary>
    public double MovementFrequency { get; init; } = 1;
    /// <summary>How attractive dancing, waving and other activities in one place are. 0 to 3.</summary>
    public double AnimationFrequency { get; init; } = 1;
    /// <summary>How easily the cursor gets attention. 0.25 to 3.</summary>
    public double InteractionSensitivity { get; init; } = 1;
    // Look and sound
    public bool AlwaysOnTop { get; init; } = true;
    public bool HideInFullScreen { get; init; } = true;
    public double CharacterSize { get; init; } = 1;            // 0.6 to 2
    public double CharacterOpacity { get; init; } = 1;         // 0.3 to 1
    public bool SoundEnabled { get; init; }
    public bool SpeechBubbles { get; init; } = true;
    // Session
    public bool Paused { get; init; }
    public bool Hidden { get; init; }
    // Updates
    public bool CheckForUpdates { get; init; } = true;
    public string SkippedVersion { get; init; } = "";
    // Character creation. API keys are not stored here, they live in Windows Credential Manager.
    public bool UseClaudeAnalysis { get; init; }
    public string ClaudeModel { get; init; } = "claude-opus-5-6";
    public bool UsePortraitGeneration { get; init; }
    public string PortraitBaseURL { get; init; } = "https://api.openai.com/v1";
    public string PortraitModel { get; init; } = "gpt-image-2.6-sunburst";

    /// <summary>Missing or damaged values fall back to the default, so files from other versions keep working.</summary>
    public static AppSettings Read(byte[] json)
    {
        var d = new AppSettings();
        try
        {
            using var doc = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 8 });
            var o = doc.RootElement;
            if (o.ValueKind != JsonValueKind.Object) return d;
            JsonElement? Get(string k) => o.TryGetProperty(k, out var v) ? v : null;
            bool Flag(string k, bool x) => Get(k) is { ValueKind: JsonValueKind.True or JsonValueKind.False } v ? v.GetBoolean() : x;
            string Text(string k, string x) => Get(k) is { ValueKind: JsonValueKind.String } v && v.GetString() is { Length: <= 300 } s ? s : x;
            double Number(string k, double x, double lo, double hi) => Get(k) is { ValueKind: JsonValueKind.Number } v && v.TryGetDouble(out var n) && double.IsFinite(n) ? Math.Clamp(n, lo, hi) : x;
            return new AppSettings
            {
                ActiveCharacterID = Text("activeCharacterID", d.ActiveCharacterID),
                RandomActivities = Flag("randomActivities", d.RandomActivities),
                CursorInteraction = Flag("cursorInteraction", d.CursorInteraction),
                SitOnWindows = Flag("sitOnWindows", d.SitOnWindows),
                MovementSpeed = Number("movementSpeed", d.MovementSpeed, 0.5, 2),
                IdleDuration = Number("idleDuration", d.IdleDuration, 2, 60),
                ActivityFrequency = Number("activityFrequency", d.ActivityFrequency, 0.25, 3),
                MovementFrequency = Number("movementFrequency", d.MovementFrequency, 0, 3),
                AnimationFrequency = Number("animationFrequency", d.AnimationFrequency, 0, 3),
                InteractionSensitivity = Number("interactionSensitivity", d.InteractionSensitivity, 0.25, 3),
                AlwaysOnTop = Flag("alwaysOnTop", d.AlwaysOnTop),
                HideInFullScreen = Flag("hideInFullScreen", d.HideInFullScreen),
                CharacterSize = Number("characterSize", d.CharacterSize, 0.6, 2),
                CharacterOpacity = Number("characterOpacity", d.CharacterOpacity, 0.3, 1),
                SoundEnabled = Flag("soundEnabled", d.SoundEnabled),
                SpeechBubbles = Flag("speechBubbles", d.SpeechBubbles),
                Paused = Flag("paused", d.Paused),
                Hidden = Flag("hidden", d.Hidden),
                CheckForUpdates = Flag("checkForUpdates", d.CheckForUpdates),
                SkippedVersion = Text("skippedVersion", d.SkippedVersion),
                UseClaudeAnalysis = Flag("useClaudeAnalysis", d.UseClaudeAnalysis),
                ClaudeModel = Text("claudeModel", d.ClaudeModel),
                UsePortraitGeneration = Flag("usePortraitGeneration", d.UsePortraitGeneration),
                PortraitBaseURL = Text("portraitBaseURL", d.PortraitBaseURL),
                PortraitModel = Text("portraitModel", d.PortraitModel),
            };
        }
        catch (JsonException) { return d; }
    }
}
