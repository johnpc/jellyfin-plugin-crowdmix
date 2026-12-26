using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.CrowdMix.LastFm;

namespace Jellyfin.Plugin.CrowdMix.AppleMusic
{
    /// <summary>
    /// The crowd signal from Apple Music's similar artists and top songs. Apple has no equivalent of
    /// Deezer's artist radio, so a seed track maps to its artist's top songs followed by those of the
    /// closest similar artists. Responses are cached in memory for <see cref="CacheTtl"/>.
    /// </summary>
    public sealed class AppleMusicSimilarityClient : ISimilarityClient
    {
        private const int SeedArtistSongs = 10;
        private const int SimilarArtists = 8;
        private const int SongsPerSimilarArtist = 5;
        private const int MaxCachedResponses = 5000;
        private static readonly TimeSpan CacheTtl = TimeSpan.FromHours(12);

        private readonly AppleMusicApi _api;
        private readonly Func<DateTimeOffset> _clock;
        private readonly ConcurrentDictionary<string, (DateTimeOffset Expiry, string Body)> _cache = new(StringComparer.Ordinal);

        /// <summary>Initializes a new instance of the <see cref="AppleMusicSimilarityClient"/> class.</summary>
        /// <param name="api">The Apple Music API.</param>
        /// <param name="clock">Supplies the current time.</param>
        public AppleMusicSimilarityClient(AppleMusicApi api, Func<DateTimeOffset> clock)
        {
            _api = api;
            _clock = clock;
        }

        /// <inheritdoc />
        public async Task<IReadOnlyList<SimilarTrack>> GetSimilarTracksAsync(TrackKey seed, int limit, CancellationToken cancellationToken)
        {
            var id = await FindArtistAsync(seed.Artist, cancellationToken).ConfigureAwait(false);
            if (id == null)
            {
                return Array.Empty<SimilarTrack>();
            }

            var own = await TopSongsAsync(id, SeedArtistSongs, 1d, cancellationToken).ConfigureAwait(false);
            var similar = await SimilarArtistSongsAsync(id, cancellationToken).ConfigureAwait(false);
            return own.Concat(similar).Take(limit).ToList();
        }

        /// <inheritdoc />
        public async Task<IReadOnlyList<SimilarTrack>> GetSimilarArtistTracksAsync(string artist, int limit, CancellationToken cancellationToken)
        {
            var id = await FindArtistAsync(artist, cancellationToken).ConfigureAwait(false);
            if (id == null)
            {
                return Array.Empty<SimilarTrack>();
            }

            var similar = await SimilarArtistSongsAsync(id, cancellationToken).ConfigureAwait(false);
            return similar.Take(limit).ToList();
        }

        private async Task<string?> FindArtistAsync(string artist, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(artist))
            {
                return null;
            }

            var body = await GetAsync($"search?types=artists&limit=5&term={Uri.EscapeDataString(artist)}", cancellationToken).ConfigureAwait(false);
            return body == null ? null : AppleMusicParser.ParseArtistId(body, artist);
        }

        private async Task<List<SimilarTrack>> SimilarArtistSongsAsync(string artistId, CancellationToken cancellationToken)
        {
            var results = new List<SimilarTrack>();
            var body = await GetAsync($"artists/{Uri.EscapeDataString(artistId)}/view/similar-artists?limit={SimilarArtists}", cancellationToken).ConfigureAwait(false);
            if (body == null)
            {
                return results;
            }

            var rank = 0;
            foreach (var similarId in AppleMusicParser.ParseArtistIds(body))
            {
                rank++;
                results.AddRange(await TopSongsAsync(similarId, SongsPerSimilarArtist, 1d / (1d + rank), cancellationToken).ConfigureAwait(false));
            }

            return results;
        }

        private async Task<IReadOnlyList<SimilarTrack>> TopSongsAsync(string artistId, int count, double weight, CancellationToken cancellationToken)
        {
            var body = await GetAsync($"artists/{Uri.EscapeDataString(artistId)}/view/top-songs?limit={count}", cancellationToken).ConfigureAwait(false);
            return body == null ? Array.Empty<SimilarTrack>() : AppleMusicParser.ParseTopSongs(body, weight);
        }

        private async Task<string?> GetAsync(string path, CancellationToken cancellationToken)
        {
            var now = _clock();
            if (_cache.TryGetValue(path, out var hit) && hit.Expiry > now)
            {
                return hit.Body;
            }

            var body = await _api.GetCatalogAsync(path, cancellationToken).ConfigureAwait(false);
            if (body != null)
            {
                if (_cache.Count >= MaxCachedResponses)
                {
                    _cache.Clear();
                }

                _cache[path] = (now + CacheTtl, body);
            }

            return body;
        }
    }
}
