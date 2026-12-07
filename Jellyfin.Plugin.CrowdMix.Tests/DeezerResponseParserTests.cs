using FluentAssertions;
using Jellyfin.Plugin.CrowdMix.Deezer;
using Jellyfin.Plugin.CrowdMix.LastFm;
using Xunit;

namespace Jellyfin.Plugin.CrowdMix.Tests
{
    public class DeezerResponseParserTests
    {
        private const string ArtistsJson = @"{""data"":[{""id"":415,""name"":""Nirvana"",""nb_fan"":10128990},{""id"":1,""name"":""""},{""name"":""No Id""},{""id"":11,""name"":""The Rolling Stones""}],""total"":4}";

        private const string TracksJson = @"{""data"":[
            {""id"":1,""title"":""Sledgehammer (2012 Remaster)"",""title_short"":""Sledgehammer"",""artist"":{""id"":9,""name"":""Peter Gabriel""}},
            {""id"":2,""title"":""Heartbreaker"",""artist"":{""id"":8,""name"":""Pat Benatar""}},
            {""id"":3,""title"":""Orphan"",""artist"":{}},
            {""id"":4,""title"":"""",""artist"":{""name"":""Nobody""}}
        ]}";

        [Fact]
        public void ParseArtists_KeepsEntriesWithIdAndName_InOrder()
        {
            var artists = DeezerResponseParser.ParseArtists(ArtistsJson);

            artists.Should().Equal(new DeezerArtist(415, "Nirvana"), new DeezerArtist(11, "The Rolling Stones"));
            DeezerResponseParser.ParseFirstArtist(ArtistsJson).Should().Be(new DeezerArtist(415, "Nirvana"));
        }

        [Fact]
        public void ParseTracks_UsesShortTitleAndEachEntrysOwnArtist_ScoredByRank()
        {
            var tracks = DeezerResponseParser.ParseTracks(TracksJson);

            tracks.Should().HaveCount(2, "entries without an artist name or a title are skipped");
            tracks[0].Key.Should().Be(new TrackKey("peter gabriel", "sledgehammer"));
            tracks[0].Score.Should().BeApproximately(0.5, 1e-9);
            tracks[1].Key.Should().Be(new TrackKey("pat benatar", "heartbreaker"));
            tracks[1].Score.Should().BeApproximately(1d / 3d, 1e-9);
        }

        [Fact]
        public void ParseTracks_ScalesByWeight()
        {
            DeezerResponseParser.ParseTracks(TracksJson, 0.5)[0].Score.Should().BeApproximately(0.25, 1e-9);
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("{}")]
        [InlineData(@"{""error"":{""type"":""DataException"",""message"":""no data"",""code"":800}}")]
        [InlineData(@"{""data"":""nope""}")]
        public void Parsers_ReturnEmptyForMissingOrMalformedData(string json)
        {
            DeezerResponseParser.ParseArtists(json).Should().BeEmpty();
            DeezerResponseParser.ParseTracks(json).Should().BeEmpty();
            DeezerResponseParser.ParseFirstArtist(json).Should().BeNull();
        }
    }
}
