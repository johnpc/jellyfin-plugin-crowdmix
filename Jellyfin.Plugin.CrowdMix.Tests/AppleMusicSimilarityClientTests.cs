using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Jellyfin.Plugin.CrowdMix.AppleMusic;
using Jellyfin.Plugin.CrowdMix.LastFm;
using NSubstitute;
using Xunit;

namespace Jellyfin.Plugin.CrowdMix.Tests
{
    public class AppleMusicSimilarityClientTests
    {
        private static AppleMusicFixture Catalog()
        {
            var apple = new AppleMusicFixture();
            apple.Bodies["/v1/catalog/us/search?types=artists&limit=5&term=queen"] =
                @"{""results"":{""artists"":{""data"":[{""id"":""1"",""attributes"":{""name"":""Queen""}}]}}}";
            apple.Bodies["/v1/catalog/us/artists/1/view/top-songs?limit=10"] = Song("Queen", "Bohemian Rhapsody");
            apple.Bodies["/v1/catalog/us/artists/1/view/similar-artists?limit=8"] =
                @"{""data"":[{""id"":""2""},{""id"":""404""},{""id"":""3""}]}";
            apple.Bodies["/v1/catalog/us/artists/2/view/top-songs?limit=5"] = Song("Bowie", "Heroes");
            apple.Bodies["/v1/catalog/us/artists/3/view/top-songs?limit=5"] = Song("Elton John", "Rocket Man");
            return apple;
        }

        private static string Song(string artist, string title) =>
            $@"{{""data"":[{{""id"":""s"",""attributes"":{{""name"":""{title}"",""artistName"":""{artist}""}}}},{{""id"":""untitled""}}]}}";

        private static AppleMusicSimilarityClient Client(AppleMusicFixture apple) => new(apple.Api(), () => apple.Now);

        [Fact]
        public async Task SimilarTracks_AreTheSeedArtistsSongsThenSimilarArtists_WeightedByCloseness()
        {
            var tracks = await Client(Catalog()).GetSimilarTracksAsync(TrackNormalizer.ToKey("Queen", "Somebody to Love"), 40, CancellationToken.None);

            tracks.Select(t => t.Key).Should().Equal(
                TrackNormalizer.ToKey("Queen", "Bohemian Rhapsody"),
                TrackNormalizer.ToKey("Bowie", "Heroes"),
                TrackNormalizer.ToKey("Elton John", "Rocket Man"));
            tracks.Select(t => t.Score).Should().BeInDescendingOrder();
        }

        [Fact]
        public async Task SimilarArtistTracks_LeaveOutTheSeedArtist_AndHonorTheLimit()
        {
            var tracks = await Client(Catalog()).GetSimilarArtistTracksAsync("queen", 1, CancellationToken.None);

            tracks.Should().ContainSingle().Which.Key.Should().Be(TrackNormalizer.ToKey("Bowie", "Heroes"));
        }

        [Fact]
        public void AJointCredit_IsAlsoListedUnderItsLeadArtist()
        {
            AppleMusicParser.ParseTopSongs(Song("Future, Metro Boomin & Kendrick Lamar", "Like That"), 1d)
                .Select(t => (t.Key, t.Score)).Should().Equal(
                    (TrackNormalizer.ToKey("Future, Metro Boomin & Kendrick Lamar", "Like That"), 0.5),
                    (TrackNormalizer.ToKey("Future", "Like That"), 0.5));
        }

        [Fact]
        public async Task Responses_AreCachedForTwelveHours()
        {
            var apple = Catalog();
            apple.Bodies["/v1/catalog/us/artists/404/view/top-songs?limit=5"] = Song("Kiss", "Beth");
            var client = Client(apple);

            await client.GetSimilarArtistTracksAsync("queen", 40, CancellationToken.None);
            var first = apple.Requests.Count;
            await client.GetSimilarArtistTracksAsync("queen", 40, CancellationToken.None);
            apple.Requests.Should().HaveCount(first);

            apple.Now = apple.Now.AddHours(13);
            await client.GetSimilarArtistTracksAsync("queen", 40, CancellationToken.None);
            apple.Requests.Should().HaveCount(first * 2);
        }

        [Fact]
        public async Task UnknownOrBlankArtists_YieldNothing()
        {
            var client = Client(new AppleMusicFixture());

            (await client.GetSimilarTracksAsync(TrackNormalizer.ToKey("Nobody", "Nothing"), 40, CancellationToken.None)).Should().BeEmpty();
            (await client.GetSimilarArtistTracksAsync(" ", 40, CancellationToken.None)).Should().BeEmpty();
        }

        [Fact]
        public async Task ConfiguredClient_SwitchesToAppleMusicOnceCredentialsAreSet()
        {
            var configured = false;
            var apple = Substitute.For<ISimilarityClient>();
            var deezer = Substitute.For<ISimilarityClient>();
            var client = new ConfiguredSimilarityClient(() => configured, apple, deezer);
            var seed = TrackNormalizer.ToKey("Queen", "Heroes");

            await client.GetSimilarTracksAsync(seed, 5, CancellationToken.None);
            await deezer.Received(1).GetSimilarTracksAsync(seed, 5, CancellationToken.None);

            configured = true;
            await client.GetSimilarArtistTracksAsync("Queen", 5, CancellationToken.None);
            await apple.Received(1).GetSimilarArtistTracksAsync("Queen", 5, CancellationToken.None);
            await deezer.DidNotReceiveWithAnyArgs().GetSimilarArtistTracksAsync(default!, default, default);
        }
    }
}
