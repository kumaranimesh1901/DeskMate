namespace DeskMate.Core;

public enum GenerationProblem { UnreadableImage, FileTooLarge, NoFace, MissingKey, InsecureEndpoint, Service, Declined, BadResponse, MissingAsset, CannotWrite }

/// <summary>A failure while making a character. The message is written for the person using the app.</summary>
public sealed class GenerationException(GenerationProblem problem, string message) : Exception(message)
{
    public GenerationProblem Problem { get; } = problem;

    public static GenerationException Unreadable() => new(GenerationProblem.UnreadableImage, "DeskMate could not read this image. Try a JPG, PNG or WEBP file.");
    public static GenerationException TooLarge() => new(GenerationProblem.FileTooLarge, "This image is too large. Use one under 40 MB and 100 megapixels.");
    public static GenerationException NoFace() => new(GenerationProblem.NoFace, "No face was found. Try a photo where the face is clearly visible.");
    public static GenerationException MissingKey(string s) => new(GenerationProblem.MissingKey, $"Add an API key for {s} in Settings first.");
    public static GenerationException Insecure() => new(GenerationProblem.InsecureEndpoint, "The image service address must start with https, or point to this PC.");
    public static GenerationException Service(string s, int status, string m) => new(GenerationProblem.Service, $"{s} answered with an error ({status}): {m}");
    public static GenerationException Declined(string s) => new(GenerationProblem.Declined, $"{s} declined this photo. You can continue with the reading on this PC.");
    public static GenerationException BadResponse(string s) => new(GenerationProblem.BadResponse, $"{s} sent an answer DeskMate could not use.");
    public static GenerationException MissingAsset(string s) => new(GenerationProblem.MissingAsset, $"A wardrobe file is missing from the app: {s}");
    public static GenerationException CannotWrite(string s) => new(GenerationProblem.CannotWrite, $"The character could not be saved: {s}");
}
