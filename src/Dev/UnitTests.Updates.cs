#if DEBUG
using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using Aetherborn.Updates;

namespace Aetherborn.Dev;

public static partial class UnitTests
{
    /// <summary>Une mise à jour complète, de la publication à l'échange des fichiers, avec un petit serveur local.</summary>
    private static void Updating()
    {
        Check(Release.Newer("0.25.10", "0.25.9") && Release.Newer("1.0.0", "0.99.0") && !Release.Newer("0.25.0", "0.25.0") && !Release.Newer("0.24.0", "0.25.0") && !Release.Newer("n'importe quoi", "0.25.0"), "les versions se comparent nombre par nombre");
        Check(Listing.Safe("data_x/a.dll") && !Listing.Safe("../a") && !Listing.Safe("/etc/a") && !Listing.Safe("a/../../b") && !Listing.Safe("C:/a") && !Listing.Safe("a\\b"), "une mise à jour ne peut rien écrire hors du dossier du jeu");

        string root = Path.Combine(Path.GetTempPath(), $"aetherborn-maj-{System.Environment.ProcessId}");
        string game = Path.Combine(root, "jeu"), fresh = Path.Combine(root, "neuf"), web = Path.Combine(root, "web");
        try
        {
            var dice = new Random(7);
            var assets = new byte[6_000_000];
            dice.NextBytes(assets);
            byte[] grown = [.. assets[..2_000_000], .. "une nouveauté glissée au milieu"u8, .. assets[2_000_000..]];
            Put(game, "jeu.exe", "ancien programme"u8.ToArray()); Put(game, "jeu.pck", assets); Put(game, "data_jeu/reste.dll", [1]); Put(game, "data_jeu/perime.dll", [2]); Put(game, "notes-du-joueur.txt", [3]);
            Put(fresh, "jeu.exe", "nouveau programme"u8.ToArray()); Put(fresh, "jeu.pck", grown); Put(fresh, "data_jeu/reste.dll", [1]); Put(fresh, "data_jeu/arrive/neuf.dll", []);
            Directory.CreateDirectory(web);
            Listing list;
            using (FileStream pack = File.Create(Path.Combine(web, Listing.PackName("essai")))) list = Listing.Build(fresh, "2.0.0", "jeu.exe", pack);
            File.WriteAllBytes(Path.Combine(web, Listing.ListName("essai")), list.Pack());

            using var server = new HttpListener();
            int port = 20000 + System.Environment.ProcessId % 20000;
            server.Prefixes.Add($"http://127.0.0.1:{port}/");
            server.Start();
            bool spoil = true;
            long sent = 0;
            Task.Run(() => { try { while (true) Serve(server.GetContext()); } catch (Exception e) when (e is HttpListenerException or ObjectDisposedException) { } });

            using var store = new Store($"http://127.0.0.1:{port}");
            Check(store.Latest(CancellationToken.None) == null, "aucune version publiée : le jeu continue sans erreur");
            Listing read = store.Listing("2.0.0", "essai", CancellationToken.None);
            string stage = Workshop.Stage(game, "2.0.0");
            Directory.CreateDirectory(stage);
            bool refused = false;
            try { Prepare(); } catch (InvalidDataException) { refused = true; }
            Check(refused, "un téléchargement abîmé est refusé");
            (spoil, sent) = (false, 0);
            long total = Prepare();
            Check(total > 0 && sent < 700_000, $"seuls les morceaux changés se téléchargent ({sent / 1000} Ko sur {list.Size / 1000})");
            Check(list.Files.All(f => Chunks.HashFile(Path.Combine(stage, f.Path)) == f.Sha256), "la version préparée est identique à la version publiée");
            Check(Prepare() == 0, "une préparation interrompue reprend sans rien retélécharger");
            Check(Workshop.Ready(game, "1.0.0") == null, "une version incomplète ne s'installe pas");
            Workshop.MarkReady(game, read);
            Check(Workshop.Ready(game, "1.0.0") != null && Workshop.Ready(game, "2.0.0") == null, "une version prête ne s'installe que sur une version plus ancienne");

            // Un dossier occupe la place du programme : l'échange échoue au milieu.
            File.Delete(Path.Combine(game, "jeu.exe"));
            Directory.CreateDirectory(Path.Combine(game, "jeu.exe"));
            bool failed = false;
            try { Workshop.Install(game, stage, read); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { failed = true; }
            Check(failed && File.ReadAllBytes(Path.Combine(game, "jeu.pck")).AsSpan().SequenceEqual(assets) && File.Exists(Path.Combine(game, "data_jeu/perime.dll")) && !Leftovers(), "une installation ratée remet l'ancienne version en place");
            Directory.Delete(Path.Combine(game, "jeu.exe"));

            Workshop.Install(game, stage, read);
            Check(list.Files.All(f => Chunks.HashFile(Path.Combine(game, f.Path)) == f.Sha256) && !Leftovers(), "l'installation remplace tous les fichiers");
            Check(!File.Exists(Path.Combine(game, "data_jeu/perime.dll")) && File.Exists(Path.Combine(game, "notes-du-joueur.txt")), "les bibliothèques périmées partent, les fichiers du joueur restent");
            Workshop.Tidy(game, "2.0.0");
            Check(!Directory.Exists(Workshop.Folder(game)), "le dossier de travail disparaît ensuite");

            long Prepare()
            {
                var preparer = new Preparer(game, stage, read);
                preparer.Gather(CancellationToken.None);
                preparer.Download(store, "essai", _ => { }, CancellationToken.None);
                preparer.Verify(CancellationToken.None);
                return preparer.Total;
            }

            bool Leftovers() => Directory.EnumerateFiles(game, "*.maj-*", SearchOption.AllDirectories).Any();

            void Serve(HttpListenerContext call)
            {
                string path = Path.Combine(web, Path.GetFileName(call.Request.Url!.AbsolutePath));
                if (!File.Exists(path)) { call.Response.StatusCode = 404; call.Response.Close(); return; }
                byte[] body = File.ReadAllBytes(path);
                if (call.Request.Headers["Range"] is { } range)
                {
                    int[] ends = range["bytes=".Length..].Split('-').Select(int.Parse).ToArray();
                    body = body[ends[0]..(ends[1] + 1)];
                    if (spoil) Array.Clear(body);
                    sent += body.Length;
                    call.Response.StatusCode = 206;
                }
                call.Response.Close(body, true);
            }
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }

        static void Put(string folder, string name, byte[] data)
        {
            string path = Path.Combine(folder, name);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, data);
        }
    }
}
#endif
