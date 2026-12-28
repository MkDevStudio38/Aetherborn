using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using Aetherborn.Core;
using Godot;

namespace Aetherborn.Updates;

public enum UpdateState { Off, Checking, Current, Available, Preparing, Downloading, Ready, Failed, Locked, Offline }

/// <summary>
/// Cherche une version plus récente au lancement puis toutes les dix minutes, la prépare en arrière-plan, puis l'installe au redémarrage.
/// Tout le travail se fait sur un fil peu prioritaire, pour ne pas gêner la partie en cours.
/// </summary>
public sealed class Updater : IDisposable
{
    public static readonly string Current = (string)ProjectSettings.GetSetting("application/config/version");
    private static readonly string Platform = OperatingSystem.IsWindows() ? "windows" : "linux";
    private static readonly string Installed = Path.GetDirectoryName(OS.GetExecutablePath())!;
    /// <summary>Lancé depuis l'éditeur, le jeu n'a pas de dossier à remplacer. Sur Android, seul le système installe.</summary>
    private static readonly bool Possible = OS.HasFeature("template") && !Settings.Mobile;

    private readonly CancellationTokenSource _stop = new();
    private readonly ManualResetEventSlim _go = new();
    private readonly AutoResetEvent _again = new(false);
    private Thread? _worker;
    private volatile UpdateState _state;
    private long _done, _total;

    public UpdateState State => _state;
    public Release? Next { get; private set; }
    /// <summary>La version vient d'être installée, à ce lancement.</summary>
    public static bool JustInstalled { get; private set; }
    public float Progress => _total == 0 ? 0 : (float)Interlocked.Read(ref _done) / _total;
    public long Total => _total;

    private static string? Arg(string name) => OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith($"--{name}=", StringComparison.Ordinal))?.Split('=', 2)[1];

    /// <summary>À appeler avant tout le reste. Vrai si le jeu doit se fermer aussitôt, parce qu'une installation prend la suite.</summary>
    public static bool Handover()
    {
        if (!Possible) return false;
        if (Arg("installe") is { } folder) { Install(folder, int.Parse(Arg("attend") ?? "0")); return true; }
        if (OS.GetCmdlineUserArgs().Contains("--maj-faite")) JustInstalled = true;
        try
        {
            if (Workshop.Ready(Installed, Current) is not { } list) return false;
            if (!Workshop.Tried(Installed)) return Launch(list);
            Workshop.MarkFailed(Installed, list.Version);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { GD.PushWarning($"Mise à jour : {e.Message}"); }
        return false;
    }

    /// <summary>Confie l'installation à la nouvelle version. Le jeu doit ensuite se fermer.</summary>
    private static bool Launch(Listing list)
    {
        Workshop.MarkTried(Installed, list.Version);
        string program = Path.Combine(Workshop.Stage(Installed, list.Version), list.Program);
        return OS.CreateProcess(program, ["--headless", "--", $"--installe={Installed}", $"--attend={OS.GetProcessId()}"]) > 0;
    }

    /// <summary>Ici, c'est la nouvelle version qui tourne, sans affichage, depuis le dossier « maj ».</summary>
    private static void Install(string folder, int game)
    {
        Listing? list = Workshop.Ready(folder, "0.0");
        if (list == null || Path.GetFullPath(Workshop.Stage(folder, list.Version)) != Path.GetFullPath(Installed)) return;
        bool done = false;
        try
        {
            if (!Workshop.WaitFor(game)) return;
            Workshop.Install(folder, Installed, list);
            done = true;
        }
        catch (Exception e) { GD.PushError($"Mise à jour : {e}"); }
        // En cas d'échec, l'ancienne version est toujours là : on la relance, et elle saura que l'essai a échoué.
        OS.CreateProcess(Path.Combine(folder, list.Program), done ? ["--", "--maj-faite"] : []);
    }

    /// <summary>Installe tout de suite la version prête. Vrai si le jeu peut se fermer.</summary>
    public bool InstallNow() => State == UpdateState.Ready && Workshop.Ready(Installed, Current) is { } list && Launch(list);

    public void Start(bool automatic)
    {
        if (!Possible || _worker != null) return;
        if (automatic) _go.Set();
        _state = UpdateState.Checking;
        _worker = new Thread(Work) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "Mise à jour" };
        _worker.Start();
    }

    /// <summary>Le joueur demande le téléchargement.</summary>
    public void Fetch() => _go.Set();

    /// <summary>Le joueur ne veut pas attendre la prochaine recherche.</summary>
    public void Search() => _again.Set();

    /// <summary>Une version peut paraître pendant que le jeu tourne : tant que rien n'est trouvé, on cherche de temps en temps.</summary>
    private void Work()
    {
        TimeSpan pause = TimeSpan.FromSeconds(int.Parse(Arg("rythme") ?? "600"));
        while (true)
        {
            Seek();
            if (_state is not (UpdateState.Off or UpdateState.Current or UpdateState.Offline)) return;
            int woken = WaitHandle.WaitAny([_stop.Token.WaitHandle, _again], pause);
            if (woken == 0) return;
            if (woken == 1) _state = UpdateState.Checking;      // sinon, la recherche reste discrète
        }
    }

    private void Seek()
    {
        try
        {
            Workshop.Tidy(Installed, Current);
            using var store = new Store(Arg("depot") ?? Store.Home);
            Next = store.Latest(_stop.Token);
            if (Next == null) { _state = UpdateState.Off; return; }      // rien de publié
            if (!Release.Newer(Next.Version, Current)) { _state = UpdateState.Current; return; }
            if (Workshop.Failed(Installed) == Next.Version) { _state = UpdateState.Failed; return; }
            if (!Writable()) { _state = UpdateState.Locked; return; }
            _state = UpdateState.Available;
            _go.Wait(_stop.Token);
            _state = UpdateState.Preparing;
            // Deux jeux ouverts ensemble ne préparent pas la même version.
            Directory.CreateDirectory(Workshop.Folder(Installed));
            using var alone = new FileStream(Path.Combine(Workshop.Folder(Installed), "verrou"), FileMode.OpenOrCreate, System.IO.FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose);
            Workshop.Clear(Installed, Next.Version);
            Listing list = store.Listing(Next.Version, Platform, _stop.Token);
            if (new DriveInfo(Installed).AvailableFreeSpace < list.Size * 2) throw new IOException("Il manque de la place sur le disque.");
            string stage = Workshop.Stage(Installed, Next.Version);
            Directory.CreateDirectory(stage);
            var preparer = new Preparer(Installed, stage, list);
            preparer.Gather(_stop.Token);
            _total = preparer.Total;
            _state = UpdateState.Downloading;
            preparer.Download(store, Platform, done => Interlocked.Exchange(ref _done, done), _stop.Token);
            _state = UpdateState.Preparing;
            preparer.Verify(_stop.Token);
            Workshop.MarkReady(Installed, list);
            _state = UpdateState.Ready;
        }
        catch (OperationCanceledException) when (_stop.IsCancellationRequested) { }
        catch (Exception e)
        {
            GD.PushWarning($"Mise à jour : {e.Message}");
            _state = Next == null || e is HttpRequestException or OperationCanceledException ? UpdateState.Offline : UpdateState.Failed;
        }
    }

    private static bool Writable()
    {
        try
        {
            string probe = Path.Combine(Installed, ".maj-essai");
            File.WriteAllText(probe, "");
            File.Delete(probe);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }

    public void Dispose()
    {
        _stop.Cancel();
        _worker?.Join(3000);
    }
}
