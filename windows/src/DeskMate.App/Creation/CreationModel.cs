using System.IO;
using System.Net.Http;
using DeskMate.App.Services;
using DeskMate.Core;
using DeskMate.Rendering;

namespace DeskMate.App.Creation;

internal abstract record CreationStage
{
    public sealed record Empty : CreationStage;
    public sealed record Reading : CreationStage;
    public sealed record Editing : CreationStage;
    public sealed record Generating(string Step, double Progress) : CreationStage;
    public sealed record Review(CharacterDraft Draft) : CreationStage;
}

/// <summary>The steps of making a character from a photo.</summary>
internal sealed class CreationModel(AppModel model)
{
    private readonly AnimationAssetService assets = new(new BundledWardrobe(AppPaths.Wardrobe), new WebpSheetWriter());
    /// <summary>Servers the person has allowed to receive the current photo.</summary>
    private readonly HashSet<string> allowed = [];
    private CancellationTokenSource job = new(), previewJob = new();
    private Appearance look = Appearance.Placeholder;

    public CreationStage Stage { get; private set; } = new CreationStage.Empty();
    public PreparedPhoto? Photo { get; private set; }
    public ReadingSource Source { get; private set; }
    public IReadOnlyList<string> Notes { get; private set; } = [];
    public string? Error { get; private set; }
    public string Name { get; set; } = "";
    /// <summary>The idle animation in the current look, before the full build.</summary>
    public SpriteSheet? Preview { get; private set; }
    /// <summary>Asks the person whether the photo may be sent to a server. Without an answer nothing is sent.</summary>
    public Func<string, bool> AskToUpload { get; set; } = _ => false;
    public Func<IHttpSender> Network { get; init; } = () => new HttpSender();
    public event Action StageChanged = () => { }, PreviewChanged = () => { }, Progressed = () => { };

    public Appearance Look { get => look; set { if (value != look) { look = value; _ = RefreshPreview(); } } }

    private void Go(CreationStage s, string? error = null) { Stage = s; Error = error; StageChanged(); }

    public async Task Load(string file)
    {
        Reset();
        try { Photo = await Task.Run(() => PreparedPhoto.Load(file)); }
        catch (GenerationException e) { Go(new CreationStage.Empty(), e.Message); return; }
        await Read();
    }

    /// <summary>Analyses the photo again, for example after switching Claude on.</summary>
    public async Task Read()
    {
        if (Photo is not { } photo) return;
        var stop = Restart();
        Go(new CreationStage.Reading());
        try
        {
            var service = Service();
            var r = await Task.Run(() => service.Read(photo.Jpeg, photo.ReadOnThisPc, stop), stop);
            stop.ThrowIfCancellationRequested();
            (Notes, Source, look) = (r.Notes, r.Source, r.Appearance);
            Go(new CreationStage.Editing());
            _ = RefreshPreview();
        }
        catch (OperationCanceledException) { }
        catch (Exception e) when (e is GenerationException or HttpRequestException) { Go(new CreationStage.Empty(), e.Message); }
    }

    public async Task Generate()
    {
        var stop = Restart();
        Go(new CreationStage.Generating("Preparing", 0));
        try
        {
            var service = Service();
            var (wanted, jpeg) = (look, Photo?.Jpeg);
            IProgress<(string Step, double X)> report = new Progress<(string Step, double X)>(p =>
            {
                if (stop.IsCancellationRequested || Stage is not CreationStage.Generating) return;
                Stage = new CreationStage.Generating(p.Step, p.X); Progressed();
            });
            var d = await Task.Run(() => service.Generate(wanted, jpeg, AppPaths.Drafts, (s, x) => report.Report((s, x)), stop), stop);
            if (stop.IsCancellationRequested) { Remove(d); return; }
            Go(new CreationStage.Review(d));
        }
        catch (OperationCanceledException) { }
        catch (Exception e) when (e is GenerationException or HttpRequestException) { Go(new CreationStage.Editing(), e.Message); }
    }

    public void Cancel() { Restart(); Go(Photo is null ? new CreationStage.Empty() : new CreationStage.Editing()); }
    public void Edit() { Restart(); Go(new CreationStage.Editing()); }

    public bool Save()
    {
        if (Stage is not CreationStage.Review(var d)) return false;
        try { model.Save(d, Name); } catch (GenerationException e) { Go(Stage, e.Message); return false; }
        Stage = new CreationStage.Empty();          // the files now belong to the library
        Reset();
        return true;
    }

    public void Reset()
    {
        Restart(); previewJob.Cancel();
        Photo?.Image.Dispose(); Photo = null;
        Preview?.Dispose(); Preview = null;
        allowed.Clear(); Notes = []; Name = "";
        Go(new CreationStage.Empty());
    }

    /// <summary>Stops the running step, throws an unsaved draft away and returns the token for the next step.</summary>
    private CancellationToken Restart()
    {
        job.Cancel(); job = new();
        if (Stage is CreationStage.Review(var d)) Remove(d);
        return job.Token;
    }

    private static void Remove(CharacterDraft d)
    {
        try { if (Directory.Exists(d.Folder)) Directory.Delete(d.Folder, recursive: true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    private CharacterGenerationService Service()
    {
        var s = model.Settings;
        string Key(string? name) => name is null ? "" : model.Secrets.Get(name) ?? "";
        var ui = System.Windows.Threading.Dispatcher.CurrentDispatcher;
        var stop = job.Token;
        return new(assets,
            s.UseClaudeAnalysis ? new(Network(), Key(SecretStore.Claude), s.ClaudeModel) : null,
            s.UsePortraitGeneration ? new(Network(), Key(SecretStore.Portrait(s.PortraitBaseURL)), s.PortraitModel, s.PortraitBaseURL) : null,
            async host => await ui.InvokeAsync(() =>
            {
                // Asked once for each photo and server.
                if (allowed.Contains(host)) return true;
                if (stop.IsCancellationRequested || !AskToUpload(host)) return false;
                allowed.Add(host);
                return true;
            }),
            ImageFiles.CleanPortrait);
    }

    private async Task RefreshPreview()
    {
        previewJob.Cancel(); previewJob = new();
        if (Photo is null) return;
        var (stop, wanted) = (previewJob.Token, look);
        try
        {
            await Task.Delay(120, stop);
            var sheet = await Task.Run(() => { var (info, image) = assets.ComposeClip("idle", wanted); return SpriteSheet.Create(image, info); }, stop);
            if (stop.IsCancellationRequested) { sheet?.Dispose(); return; }
            Preview?.Dispose(); Preview = sheet;
            PreviewChanged();
        }
        catch (OperationCanceledException) { }
        catch (GenerationException e) { Error = e.Message; StageChanged(); }
    }
}
