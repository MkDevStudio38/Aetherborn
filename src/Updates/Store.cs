using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Threading;

namespace Aetherborn.Updates;

/// <summary>L'endroit où les versions sont publiées. Le jeu n'y envoie rien : il lit seulement des fichiers publics.</summary>
public sealed class Store : IDisposable
{
    public const string Home = "https://github.com/MkDevStudio38/Aetherborn/releases";
    private const int Patience = 30;
    /// <summary>Android ne sait pas envoyer une requête synchrone : tout passe par les méthodes asynchrones, attendues sur le fil de mise à jour.</summary>
    private readonly HttpClient _http = new(new SocketsHttpHandler()) { Timeout = Timeout.InfiniteTimeSpan };
    private readonly string _home;
    /// <summary>GitHub redirige vers une adresse passagère : on la garde pour ne pas la redemander à chaque morceau.</summary>
    private readonly Dictionary<string, Uri> _direct = new();

    public Store(string home)
    {
        _home = home.TrimEnd('/');
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("Aetherborn");
    }

    /// <summary>La dernière version publiée, ou rien s'il n'y en a encore aucune.</summary>
    public Release? Latest(CancellationToken stop)
    {
        using HttpResponseMessage answer = Get($"{_home}/latest/download/{Release.FileName}", null, stop);
        if (answer.StatusCode == HttpStatusCode.NotFound) return null;
        answer.EnsureSuccessStatusCode();
        using Stream body = new MemoryStream(answer.Content.ReadAsByteArrayAsync(stop).GetAwaiter().GetResult());
        return JsonSerializer.Deserialize<Release>(body);
    }

    public Listing Listing(string version, string system, CancellationToken stop)
    {
        using HttpResponseMessage answer = Get(Address(version, Updates.Listing.ListName(system)), null, stop);
        answer.EnsureSuccessStatusCode();
        using Stream body = new MemoryStream(answer.Content.ReadAsByteArrayAsync(stop).GetAwaiter().GetResult());
        Listing list = Updates.Listing.Unpack(body);
        return list.Version == version ? list : throw new InvalidDataException("La liste ne correspond pas à la version.");
    }

    /// <summary>Lit une partie du paquet d'une version.</summary>
    public void Read(string version, string system, long from, byte[] into, CancellationToken stop)
    {
        string address = Address(version, Updates.Listing.PackName(system));
        int length = into.Length;
        HttpResponseMessage answer = Get(address, new RangeHeaderValue(from, from + length - 1), stop);
        if (!answer.IsSuccessStatusCode && _direct.Remove(address))      // adresse passagère expirée
        {
            answer.Dispose();
            answer = Get(address, new RangeHeaderValue(from, from + length - 1), stop);
        }
        using (answer)
        {
            answer.EnsureSuccessStatusCode();
            if (answer.StatusCode != HttpStatusCode.PartialContent) throw new InvalidDataException("Le serveur n'envoie pas de fichier partiel.");
            using Stream body = answer.Content.ReadAsStreamAsync(stop).GetAwaiter().GetResult();
            for (int have = 0; have < length;)
            {
                using var patience = CancellationTokenSource.CreateLinkedTokenSource(stop);
                patience.CancelAfter(TimeSpan.FromSeconds(Patience));
                int read = body.ReadAsync(into, have, length - have, patience.Token).GetAwaiter().GetResult();
                if (read == 0) throw new EndOfStreamException();
                have += read;
            }
        }
    }

    private string Address(string version, string file) => $"{_home}/download/v{version}/{file}";

    private HttpResponseMessage Get(string address, RangeHeaderValue? range, CancellationToken stop)
    {
        using var patience = CancellationTokenSource.CreateLinkedTokenSource(stop);
        patience.CancelAfter(TimeSpan.FromSeconds(Patience));
        using var ask = new HttpRequestMessage(HttpMethod.Get, _direct.GetValueOrDefault(address) ?? new Uri(address));
        ask.Headers.Range = range;
        HttpResponseMessage answer = _http.SendAsync(ask, HttpCompletionOption.ResponseHeadersRead, patience.Token).GetAwaiter().GetResult();
        if (range != null && answer.IsSuccessStatusCode && answer.RequestMessage?.RequestUri is { } direct) _direct[address] = direct;
        return answer;
    }

    public void Dispose() => _http.Dispose();
}
