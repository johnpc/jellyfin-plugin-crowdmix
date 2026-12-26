using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Jellyfin.Plugin.CrowdMix.LastFm
{
    /// <summary>Reads Apple Music when the admin has entered credentials for it, and Deezer otherwise.</summary>
    public sealed class ConfiguredSimilarityClient : ISimilarityClient
    {
        private readonly Func<bool> _appleMusicConfigured;
        private readonly ISimilarityClient _appleMusic;
        private readonly ISimilarityClient _deezer;

        /// <summary>Initializes a new instance of the <see cref="ConfiguredSimilarityClient"/> class.</summary>
        /// <param name="appleMusicConfigured">Whether Apple Music credentials are currently set.</param>
        /// <param name="appleMusic">The Apple Music client.</param>
        /// <param name="deezer">The Deezer client.</param>
        public ConfiguredSimilarityClient(Func<bool> appleMusicConfigured, ISimilarityClient appleMusic, ISimilarityClient deezer)
        {
            _appleMusicConfigured = appleMusicConfigured;
            _appleMusic = appleMusic;
            _deezer = deezer;
        }

        private ISimilarityClient Current => _appleMusicConfigured() ? _appleMusic : _deezer;

        /// <inheritdoc />
        public Task<IReadOnlyList<SimilarTrack>> GetSimilarTracksAsync(TrackKey seed, int limit, CancellationToken cancellationToken) =>
            Current.GetSimilarTracksAsync(seed, limit, cancellationToken);

        /// <inheritdoc />
        public Task<IReadOnlyList<SimilarTrack>> GetSimilarArtistTracksAsync(string artist, int limit, CancellationToken cancellationToken) =>
            Current.GetSimilarArtistTracksAsync(artist, limit, cancellationToken);
    }
}
