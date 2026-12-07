using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.CrowdMix.LastFm;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.CrowdMix.Deezer
{
    /// <summary>
    /// The crowd signal from Deezer's public API — no key, no paid tier. A seed track maps to its
    /// artist's <c>radio</c> (the tracks Deezer plays around that artist); a seed artist maps to its
    /// <c>related</c> artists' top tracks. Responses are cached in memory for <see cref="CacheTtl"/>
    /// so the daily mix and repeated Instant Mixes stay well under Deezer's rate limit.
    /// Failures are logged at Warning with the HTTP status, never swallowed silently.
    /// </summary>
    [ExcludeFromCodeCoverage]
    public sealed class DeezerSimilarityClient : ISimilarityClient
    {
        private const string ApiRoot = "https://api.deezer.com";
        private const int RelatedArtists = 8;
        private const int TopPerRelatedArtist = 5;
        private static readonly TimeSpan CacheTtl = TimeSpan.FromHours(12);

        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ILogger<DeezerSimilarityClient> _logger;
        private readonly ConcurrentDictionary<string, (DateTimeOffset Expiry, string Body)> _cache = new(StringComparer.Ordinal);

        /// <summary>Initializes a new instance of the <see cref="DeezerSimilarityClient"/> class.</summary>
        /// <param name="httpClientFactory">The HTTP client factory (named client "CrowdMix").</param>
        /// <param name="logger">The logger.</param>
        public DeezerSimilarityClient(IHttpClientFactory httpClientFactory, ILogger<DeezerSimilarityClient> logger)
        {
            _httpClientFactory = httpClientFactory;
            _logger = logger;
        }

        /// <inheritdoc />
        public async Task<IReadOnlyList<SimilarTrack>> GetSimilarTracksAsync(TrackKey seed, int limit, CancellationToken cancellationToken)
        {
            if (!seed.IsValid)
            {
                return Array.Empty<SimilarTrack>();
            }

            var artist = await ResolveArtistAsync(seed.Artist, cancellationToken).ConfigureAwait(false);
            if (artist == null)
            {
                return Array.Empty<SimilarTrack>();
            }

            var radio = await GetAsync($"{ApiRoot}/artist/{artist.Id}/radio", cancellationToken).ConfigureAwait(false);
            var tracks = radio == null ? Array.Empty<SimilarTrack>() : DeezerResponseParser.ParseTracks(radio);
            return Take(tracks, limit);
        }

        /// <inheritdoc />
        public async Task<IReadOnlyList<SimilarTrack>> GetSimilarArtistTracksAsync(string artist, int limit, CancellationToken cancellationToken)
        {
            var seed = await ResolveArtistAsync(artist, cancellationToken).ConfigureAwait(false);
            if (seed == null)
            {
                return Array.Empty<SimilarTrack>();
            }

            var relatedBody = await GetAsync($"{ApiRoot}/artist/{seed.Id}/related?limit={RelatedArtists}", cancellationToken).ConfigureAwait(false);
            if (relatedBody == null)
            {
                return Array.Empty<SimilarTrack>();
            }

            var results = new List<SimilarTrack>();
            var rank = 0;
            foreach (var related in DeezerResponseParser.ParseArtists(relatedBody))
            {
                cancellationToken.ThrowIfCancellationRequested();
                rank++;
                var top = await GetAsync($"{ApiRoot}/artist/{related.Id}/top?limit={TopPerRelatedArtist}", cancellationToken).ConfigureAwait(false);
                if (top != null)
                {
                    results.AddRange(DeezerResponseParser.ParseTracks(top, 1d / (1d + rank)));
                }
            }

            return Take(results, limit);
        }

        private static IReadOnlyList<SimilarTrack> Take(IReadOnlyList<SimilarTrack> tracks, int limit)
        {
            if (limit <= 0 || tracks.Count <= limit)
            {
                return tracks;
            }

            var result = new List<SimilarTrack>(limit);
            for (var i = 0; i < limit; i++)
            {
                result.Add(tracks[i]);
            }

            return result;
        }

        private async Task<DeezerArtist?> ResolveArtistAsync(string name, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return null;
            }

            var body = await GetAsync($"{ApiRoot}/search/artist?limit=1&q={Uri.EscapeDataString(name)}", cancellationToken).ConfigureAwait(false);
            return body == null ? null : DeezerResponseParser.ParseFirstArtist(body);
        }

        private async Task<string?> GetAsync(string url, CancellationToken cancellationToken)
        {
            var now = DateTimeOffset.UtcNow;
            if (_cache.TryGetValue(url, out var hit) && hit.Expiry > now)
            {
                return hit.Body;
            }

            try
            {
                var client = _httpClientFactory.CreateClient("CrowdMix");
                using var response = await client.GetAsync(new Uri(url), cancellationToken).ConfigureAwait(false);
                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogWarning("CrowdMix: Deezer returned {Status} for {Url}.", (int)response.StatusCode, url);
                    return null;
                }

                var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
                if (body.Contains("\"error\"", StringComparison.Ordinal) && !body.Contains("\"data\"", StringComparison.Ordinal))
                {
                    _logger.LogWarning("CrowdMix: Deezer answered an error for {Url}: {Body}", url, body.Length > 200 ? body[..200] : body);
                    return null;
                }

                _cache[url] = (now + CacheTtl, body);
                if (_cache.Count > 5000)
                {
                    _cache.Clear();
                }

                return body;
            }
            catch (HttpRequestException ex)
            {
                _logger.LogWarning(ex, "CrowdMix: Deezer request failed for {Url}.", url);
                return null;
            }
            catch (TaskCanceledException)
            {
                return null;
            }
        }
    }
}
