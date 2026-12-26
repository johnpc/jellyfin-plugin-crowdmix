using System;
using System.Collections.Generic;
using System.Text.Json;
using Jellyfin.Plugin.CrowdMix.LastFm;

namespace Jellyfin.Plugin.CrowdMix.AppleMusic
{
    /// <summary>Pure parsing of Apple Music catalog JSON (resources live under <c>data</c>).</summary>
    public static class AppleMusicParser
    {
        private static readonly string[] CreditSeparators = { ", ", " & " };

        /// <summary>
        /// The id of the artist a search was for: the first result whose name matches, else the top result.
        /// </summary>
        /// <param name="json">The body of a catalog search for artists.</param>
        /// <param name="artist">The artist name searched for.</param>
        /// <returns>The Apple Music artist id, or null when nothing was found.</returns>
        public static string? ParseArtistId(string json, string artist)
        {
            using var document = JsonDocument.Parse(json);
            if (!document.RootElement.TryGetProperty("results", out var results)
                || !results.TryGetProperty("artists", out var artists))
            {
                return null;
            }

            var wanted = NameKey(artist);
            string? first = null;
            foreach (var (id, attributes) in Resources(artists))
            {
                if (string.Equals(NameKey(ReadString(attributes, "name")), wanted, StringComparison.Ordinal))
                {
                    return id;
                }

                first ??= id;
            }

            return first;
        }

        /// <summary>The artist ids of a <c>similar-artists</c> view, most similar first.</summary>
        /// <param name="json">The response body.</param>
        /// <returns>The Apple Music artist ids.</returns>
        public static IReadOnlyList<string> ParseArtistIds(string json)
        {
            using var document = JsonDocument.Parse(json);
            var results = new List<string>();
            foreach (var (id, _) in Resources(document.RootElement))
            {
                results.Add(id);
            }

            return results;
        }

        /// <summary>
        /// The songs of a <c>top-songs</c> view, scored by position (1/(1+rank)) times <paramref name="weight"/>.
        /// Apple joins every performer into one credit ("Future, Metro Boomin &amp; Kendrick Lamar") where a
        /// library usually has the lead, so a joint credit is listed under both the whole and its first name.
        /// </summary>
        /// <param name="json">The response body.</param>
        /// <param name="weight">A 0..1 multiplier: how closely related the artist is to the seed.</param>
        /// <returns>Similar tracks, best first.</returns>
        public static IReadOnlyList<SimilarTrack> ParseTopSongs(string json, double weight)
        {
            using var document = JsonDocument.Parse(json);
            var results = new List<SimilarTrack>();
            var rank = 0;
            foreach (var (_, attributes) in Resources(document.RootElement))
            {
                var title = ReadString(attributes, "name");
                var artist = ReadString(attributes, "artistName");
                if (title.Length > 0 && artist.Length > 0)
                {
                    rank++;
                    var score = weight / (1d + rank);
                    results.Add(new SimilarTrack(TrackNormalizer.ToKey(artist, title), score));
                    var lead = artist.Split(CreditSeparators, 2, StringSplitOptions.TrimEntries)[0];
                    if (lead.Length > 0 && lead.Length < artist.Length)
                    {
                        results.Add(new SimilarTrack(TrackNormalizer.ToKey(lead, title), score));
                    }
                }
            }

            return results;
        }

        // Apple also lists empty duplicates such as "Goo Goo Dolls" below the real "The Goo Goo Dolls",
        // so a leading "The" must not decide which one matches.
        private static string NameKey(string name)
        {
            const string Article = "the ";
            var key = TrackNormalizer.NormalizeArtist(name);
            return key.StartsWith(Article, StringComparison.Ordinal) ? key[Article.Length..] : key;
        }

        private static IEnumerable<(string Id, JsonElement Attributes)> Resources(JsonElement container)
        {
            if (!container.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Array)
            {
                yield break;
            }

            foreach (var element in data.EnumerateArray())
            {
                var id = ReadString(element, "id");
                if (id.Length > 0)
                {
                    yield return (id, element.TryGetProperty("attributes", out var attributes) ? attributes : default);
                }
            }
        }

        private static string ReadString(JsonElement element, string property)
        {
            return element.ValueKind == JsonValueKind.Object
                && element.TryGetProperty(property, out var value)
                && value.ValueKind == JsonValueKind.String
                ? value.GetString() ?? string.Empty
                : string.Empty;
        }
    }
}
