using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Jellyfin.Plugin.CrowdMix.LastFm
{
    /// <summary>
    /// The crowd signal: which tracks listeners of a seed track (or artist) also play. Implemented
    /// over Apple Music (<see cref="AppleMusic.AppleMusicSimilarityClient"/>) and Deezer's public API
    /// (<see cref="Deezer.DeezerSimilarityClient"/>); Last.fm, the original
    /// source, put every method behind a paid "Pro" tier in late 2026.
    /// </summary>
    public interface ISimilarityClient
    {
        /// <summary>Tracks the crowd plays alongside the seed track, best first.</summary>
        /// <param name="seed">The seed track.</param>
        /// <param name="limit">How many to ask for.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>Similar tracks with a 0..1 score.</returns>
        Task<IReadOnlyList<SimilarTrack>> GetSimilarTracksAsync(TrackKey seed, int limit, CancellationToken cancellationToken);

        /// <summary>Top tracks of artists the crowd plays alongside the seed artist, best first.</summary>
        /// <param name="artist">The seed artist.</param>
        /// <param name="limit">How many to ask for.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>Similar tracks with a 0..1 score.</returns>
        Task<IReadOnlyList<SimilarTrack>> GetSimilarArtistTracksAsync(string artist, int limit, CancellationToken cancellationToken);
    }
}
