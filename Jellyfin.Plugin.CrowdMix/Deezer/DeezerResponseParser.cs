using System.Collections.Generic;
using System.Text.Json;
using Jellyfin.Plugin.CrowdMix.LastFm;

namespace Jellyfin.Plugin.CrowdMix.Deezer
{
    /// <summary>Pure parsing of Deezer's public JSON (every list lives under <c>data</c>).</summary>
    public static class DeezerResponseParser
    {
        /// <summary>The first artist of a <c>/search/artist</c> response, or null.</summary>
        /// <param name="json">The response body.</param>
        /// <returns>The artist, or null when the search found nothing.</returns>
        public static DeezerArtist? ParseFirstArtist(string json)
        {
            foreach (var artist in ParseArtists(json))
            {
                return artist;
            }

            return null;
        }

        /// <summary>Every artist in a <c>/search/artist</c> or <c>/artist/{id}/related</c> response, in order.</summary>
        /// <param name="json">The response body.</param>
        /// <returns>The artists with an id and a name.</returns>
        public static IReadOnlyList<DeezerArtist> ParseArtists(string json)
        {
            var results = new List<DeezerArtist>();
            foreach (var element in DataArray(json))
            {
                var name = ReadString(element, "name");
                if (name.Length > 0 && element.TryGetProperty("id", out var id) && id.TryGetInt64(out var value))
                {
                    results.Add(new DeezerArtist(value, name));
                }
            }

            return results;
        }

        /// <summary>
        /// Tracks of a <c>/artist/{id}/radio</c> or <c>/artist/{id}/top</c> response as similar tracks,
        /// scored by position (1/(1+rank), the same curve the Last.fm parser used) times <paramref name="weight"/>.
        /// The entry's own artist is used, so a radio that drifts to other artists keys them correctly.
        /// </summary>
        /// <param name="json">The response body.</param>
        /// <param name="weight">A 0..1 multiplier (e.g. how closely related the artist is).</param>
        /// <returns>Similar tracks, best first.</returns>
        public static IReadOnlyList<SimilarTrack> ParseTracks(string json, double weight = 1.0)
        {
            var results = new List<SimilarTrack>();
            var rank = 0;
            foreach (var element in DataArray(json))
            {
                var title = ReadString(element, "title_short");
                if (title.Length == 0)
                {
                    title = ReadString(element, "title");
                }

                var artist = element.TryGetProperty("artist", out var artistElement) ? ReadString(artistElement, "name") : string.Empty;
                if (title.Length == 0 || artist.Length == 0)
                {
                    continue;
                }

                rank++;
                results.Add(new SimilarTrack(TrackNormalizer.ToKey(artist, title), weight / (1d + rank)));
            }

            return results;
        }

        private static IEnumerable<JsonElement> DataArray(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                yield break;
            }

            using var document = JsonDocument.Parse(json);
            if (!document.RootElement.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Array)
            {
                yield break;
            }

            foreach (var element in data.EnumerateArray())
            {
                yield return element;
            }
        }

        private static string ReadString(JsonElement element, string property)
        {
            return element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
                ? value.GetString() ?? string.Empty
                : string.Empty;
        }
    }
}
