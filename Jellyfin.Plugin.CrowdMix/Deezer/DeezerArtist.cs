namespace Jellyfin.Plugin.CrowdMix.Deezer
{
    /// <summary>A Deezer artist as the API names it.</summary>
    /// <param name="Id">Deezer's artist id.</param>
    /// <param name="Name">The artist name.</param>
    public sealed record DeezerArtist(long Id, string Name);
}
