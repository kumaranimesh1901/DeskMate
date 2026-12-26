import Foundation

/// The six characters that ship with DeskMate. Clip geometry comes from each character's clips.json.
public enum BuiltInCast {
    public static let all: [DeskCharacter] = [kai, mika, ren, luna, bolt, nyx]
    static let human = Locomotion(walk: 47, run: 142)

    public static let kai = DeskCharacter(
        id: "kai", name: "Kai", tagline: "Hoodie up, headphones on", kind: .builtIn, accentHex: "FF7A45",
        personality: Personality(
            summary: "Relaxed. Would rather be gaming.",
            likes: [.stroll: 1.6, .lookAround: 1, .sit: 1.8, .perch: 1.8, .game: 2.6, .sleep: 1.5, .dance: 1.2, .eat: 0.8, .work: 0.4, .wave: 0.3, .jump: 0.2],
            patience: 1.3, talkativeness: 0.8, pace: 0.9,
            lines: [
                .greeting: ["Yo.", "Hey. What are we doing?"],
                .chat: ["Hey! What are you working on?", "That tab has been open a while.", "No rush.", "This desktop is comfy.", "Let's take a break!"],
                .sleepy: ["I'm getting sleepy...", "Five minutes. Maybe fifty."],
                .dance: ["Okay, this one's good.", "Don't film this."],
                .work: ["Fine. One bug."], .eat: ["Snack break."],
                .poked: ["Hm?", "I'm right here.", "Yeah?"],
                .dragged: ["Whoa, okay.", "Where are we going?"],
                .fell: ["Ow. My seat.", "I was sitting there."], .dropped: ["Ow. Gentle.", "Smooth landing. Not."],
                .annoyed: ["Warn me next time.", "Rude."],
                .cursor: ["Nice cursor.", "I see you."],
                .favourite: ["Last round. Promise.", "Boss fight. Shh."],
            ]),
        locomotion: human)

    public static let mika = DeskCharacter(
        id: "mika", name: "Mika", tagline: "Always happy to see you", kind: .builtIn, accentHex: "FF6F9F",
        personality: Personality(
            summary: "Cheerful. Waves at everything.",
            likes: [.stroll: 2.6, .lookAround: 1.2, .dance: 2.4, .wave: 2, .sit: 0.9, .perch: 1, .sing: 0.8, .jump: 0.8, .eat: 0.8, .sleep: 0.6, .work: 0.5, .run: 0.4],
            patience: 0.8, talkativeness: 1.4, pace: 1.05,
            lines: [
                .greeting: ["Hello!", "Hi hi! You're back!"],
                .chat: ["Hey! What are you working on?", "You're doing great!", "Drink some water, okay?", "That looks interesting!", "Let's take a break!"],
                .sleepy: ["Just a tiny nap...", "Wake me if it's fun."],
                .dance: ["Time to dance!", "Dance with me!"],
                .work: ["Teamwork!"], .eat: ["Mmm! Want some?"],
                .poked: ["Hee!", "That tickles!", "Hi!"],
                .dragged: ["Wheee!", "Higher!"],
                .fell: ["Ouch! Who took my window?"], .dropped: ["Oof! I'm okay!", "Hey! Put me down softly!"],
                .annoyed: ["Hey! I was sitting there!", "Hmph."],
                .cursor: ["Ooh, what's that?", "Come closer!"],
                .favourite: ["La la la!"],
            ]),
        locomotion: human)

    public static let ren = DeskCharacter(
        id: "ren", name: "Ren", tagline: "Quiet, sharp, mostly reading", kind: .builtIn, accentHex: "6F86C9",
        personality: Personality(
            summary: "Calm. Enjoys a good book and a tidy desktop.",
            likes: [.stroll: 1.3, .lookAround: 1.2, .read: 3, .work: 2.2, .sit: 1.6, .perch: 1.6, .sleep: 0.7, .eat: 0.5, .dance: 0.15, .wave: 0.2],
            patience: 1.5, talkativeness: 0.6, pace: 0.88,
            lines: [
                .greeting: ["Good to see you.", "Hello."],
                .chat: ["Take your time.", "That looks interesting!", "One thing at a time.", "You have a lot of windows open."],
                .sleepy: ["I'll rest my eyes."], .dance: ["...This stays between us."],
                .work: ["Let's focus.", "Quiet, please."], .eat: ["A short break."],
                .poked: ["Yes?", "Can I help?"],
                .dragged: ["This is undignified.", "Please put me down."],
                .fell: ["...I see.", "That was a good window."], .dropped: ["I asked politely.", "Ow."],
                .annoyed: ["A warning would be polite.", "Noted."],
                .cursor: ["I'm watching."],
                .favourite: ["Just one more chapter.", "This part is good."],
            ]),
        locomotion: human)

    public static let luna = DeskCharacter(
        id: "luna", name: "Luna", tagline: "Small idol, big energy", kind: .builtIn, accentHex: "B79CF2",
        personality: Personality(
            summary: "Energetic, until she suddenly is not.",
            likes: [.stroll: 1.8, .run: 1.2, .sing: 2.8, .jump: 2.2, .dance: 1.6, .sleep: 1.4, .wave: 0.9, .lookAround: 0.8, .perch: 0.9, .sit: 0.6, .eat: 0.9, .work: 0.15],
            patience: 0.6, talkativeness: 1.3, pace: 1.18,
            lines: [
                .greeting: ["Luna is here!", "Hello! Did you miss me?"],
                .chat: ["Let's do something fun!", "Bored! Bored!", "Pick a song, any song!", "That looks interesting!"],
                .sleepy: ["Battery... low...", "I'm getting sleepy..."],
                .dance: ["Time to dance!", "And spin!"],
                .work: ["Typing very fast!"], .eat: ["Snaaack!"],
                .poked: ["Boop!", "Again! Again!"],
                .dragged: ["I'm flying!", "Faster!"],
                .fell: ["Waaah!", "Owie!"], .dropped: ["You dropped me!", "Owie! Again!"],
                .annoyed: ["That was my stage!", "Not funny!"],
                .cursor: ["Catch it!", "Come here, arrow!"],
                .favourite: ["This one's for you!", "Encore!"],
            ]),
        locomotion: human)

    public static let bolt = DeskCharacter(
        id: "bolt", name: "Bolt", tagline: "Good dog. Best dog.", kind: .builtIn, accentHex: "C9803F",
        personality: Personality(
            summary: "Playful. Chases cursors and naps.",
            likes: [.run: 2.6, .stroll: 2, .play: 2.6, .sleep: 1.8, .lookAround: 1, .sit: 1, .jump: 0.9, .eat: 1, .game: 1, .perch: 0.8, .dance: 0.4, .wave: 0.4, .work: 0.1],
            patience: 0.7, talkativeness: 0.7, pace: 1.1,
            lines: [
                .greeting: ["Woof!", "You're home!"], .chat: ["Woof?", "Walk? Walk!", "*tail wag*"],
                .sleepy: ["*yawn*", "zzz... squirrel..."], .dance: ["Look! Two legs!"], .work: ["I am helping."], .eat: ["Om nom nom."],
                .poked: ["Arf!", "*happy wiggle*"], .dragged: ["Awoo?"], .fell: ["Yelp!"], .dropped: ["Yelp!"], .annoyed: ["Grrr. Bad window."],
                .cursor: ["Get the arrow!", "*stares*"], .favourite: ["Ball! Ball! Ball!"],
            ]),
        locomotion: Locomotion(walk: 36, run: 98), postures: [.eat: .standing, .game: .lying], height: 78)

    public static let nyx = DeskCharacter(
        id: "nyx", name: "Nyx", tagline: "Friendly little hover-bot", kind: .builtIn, accentHex: "3D8BFF",
        personality: Personality(
            summary: "Curious. Very interested in your cursor.",
            likes: [.stroll: 2, .float: 2.8, .dance: 1.8, .lookAround: 2.4, .wave: 0.8, .work: 1, .game: 0.6, .sit: 0.5, .perch: 0.9, .sleep: 0.7, .eat: 0.6, .run: 0.6, .jump: 0.4],
            patience: 0.9, talkativeness: 0.9, pace: 1,
            lines: [
                .greeting: ["Hello, human!", "Nyx online."],
                .chat: ["Hey! What are you working on?", "All systems cosy.", "I counted your icons.", "That looks interesting!"],
                .sleepy: ["Entering sleep mode...", "Low power."], .dance: ["Time to dance!", "Dance.exe"],
                .work: ["Beep boop. Working."], .eat: ["Charging. Delicious."],
                .poked: ["Boop received.", "Input detected!"], .dragged: ["Altitude rising!"],
                .fell: ["Gravity error!"], .dropped: ["Altitude lost!"], .annoyed: ["Window not found.", "Filing a bug report."],
                .cursor: ["Tracking...", "Hello, cursor!"], .favourite: ["Wheee!"],
            ]),
        locomotion: Locomotion(walk: 58, run: 135), height: 98)

    /// Lines for photo characters, which start with a balanced personality.
    public static let customPersonality = Personality(
        summary: "Balanced. A bit of everything.",
        likes: [.stroll: 2, .lookAround: 1.2, .sit: 1.2, .perch: 1.2, .dance: 1.2, .work: 1, .eat: 0.8, .sleep: 0.9, .wave: 0.8, .jump: 0.5, .run: 0.3],
        lines: [
            .greeting: ["Hello!", "It's me!"], .chat: ["Hey! What are you working on?", "Let's take a break!", "That looks interesting!"],
            .sleepy: ["I'm getting sleepy..."], .dance: ["Time to dance!"], .work: ["Let's get this done."], .eat: ["Snack time."],
            .poked: ["Hey!", "Hi there."], .dragged: ["Whoa!"], .fell: ["Ouch!"], .dropped: ["Ouch! Careful!"], .annoyed: ["I was sitting there!"], .cursor: ["I see you."],
        ])
}
